using Asistencia.Data;
using Asistencia.Models;
using Asistencia.Models.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using System.Text;
namespace Asistencia.Services
{
    public class ChatAiService
    {
        private readonly ApplicationDbContext _context;
        private readonly Kernel _kernel;
        public ChatAiService(ApplicationDbContext context, IConfiguration configuration)
        {
            _context = context;
            string apiKey = configuration["GeminiOpenAiEndpoint:ApiKey"] ?? string.Empty;
            string modelId = configuration["GeminiOpenAiEndpoint:ModelId"] ?? "gemini-1.5-pro";
            string baseUrl = configuration["GeminiOpenAiEndpoint:BaseUrl"] ?? "http://localhost:11434/v1/";
            var customHttpClient = new HttpClient
            {
                BaseAddress = new Uri(baseUrl),
                Timeout = TimeSpan.FromMinutes(150)
            };
            var builder = Kernel.CreateBuilder();

            builder.AddOpenAIChatCompletion(
                modelId: modelId,
                apiKey: apiKey,
                endpoint: new Uri(baseUrl),
                httpClient: customHttpClient

            );

            _kernel = builder.Build();

        }

        public async Task<ChatsSession?> SaveChatSession(ChatsSession session)
        {
            try
            {
                _context.ChatsSessions.Add(session);
                await _context.SaveChangesAsync();
                return session;
            }catch(Exception error)
            {
                Console.WriteLine(error.ToString());
                return null;
            }

        }
        public async Task UpdateChatSession(ChatsSession session)
        {
            ArgumentNullException.ThrowIfNull(session);
            _context.ChatsSessions.Update(session);

            await _context.SaveChangesAsync();
        }
        public async Task<ChatMessage?> SaveChatMessageAsync(ChatMessage message)
        {
            try
            {
                var session = await _context.ChatsSessions.Where(s => s.id == message.ChatSessionId).FirstOrDefaultAsync();
                if (session == null) return null;
                _context.ChatMessages.Add(message);
                await _context.SaveChangesAsync();
                return message;
            }
            catch(Exception ex)
            {
                Console.WriteLine(ex.ToString());
                return null;
            }
        }

        public async Task<List<ChatMessage>?> GetChatMessagesAsync(Guid sessionId)
        {
            return await _context.ChatMessages
                .Where(s => s.ChatSessionId == sessionId ).ToListAsync();
        }
        public async Task<ChatsSession?> GetChatsSessionAsync(int courseId)
        {
            return await _context.ChatsSessions
                .Include(s => s.Messages)
                .Where(s =>s.CourseId == courseId).FirstOrDefaultAsync() ?? null;
        }
        public async IAsyncEnumerable<string> ResponseStreamAsync(int courseid, ChatRequestDto chatRequest)
        {
            var session = await GetChatsSessionAsync(courseid);
            if (session == null)
            {
                session = new ChatsSession { CourseId = courseid };
                await SaveChatSession(session);
            }
            var userMessage = new ChatMessage
            {
                ChatSessionId = session.id,
                Role = "user",
                Content = chatRequest.Message,
                Mode = chatRequest.Mode,
                Timestamp = DateTime.UtcNow
               
            };
            _context.ChatMessages.Add(userMessage);
            await _context.SaveChangesAsync();

            string contextData = chatRequest.Mode == "Analyze"
                ? await GetCoursePerformanceContextAsync(courseid)
                : await GetCourseSyllabusContextAsync(courseid);

            var history = await _context.ChatMessages
                .Where(m => m.ChatSessionId == session.id)
                .OrderByDescending(m => m.Timestamp)
                .Take(10)
                .ToListAsync();
            history.Reverse();
            
            var fullResponseBuilder = new StringBuilder();
            await foreach (var chunk in GenerateResponseStreamAsync(chatRequest.Message, contextData, history))
            {
                fullResponseBuilder.Append(chunk);
                yield return chunk; // Enviamos la palabra/token al controlador inmediatamente
            }

            var assistantMessage = new ChatMessage
            {
                ChatSessionId = session.id,
                Role = "assistant",
                Content = fullResponseBuilder.ToString(),
                Mode = chatRequest.Mode,
                Timestamp = DateTime.UtcNow
            };
            _context.ChatMessages.Add(assistantMessage);
            await _context.SaveChangesAsync();
        }
        private async Task<string> GetCoursePerformanceContextAsync(int courseId)
        {
            // 1. Obtener la información general del curso, sus cortes/evaluaciones y estudiantes matriculados
            var course = await _context.Courses
                .AsNoTracking()
                .Include(c => c.Subject)
                .Include(c => c.AcademicTerms)
                    .ThenInclude(t => t.Assignments)
                .Include(c => c.Enrollments)
                    .ThenInclude(e => e.Student)
                .Include(c => c.Enrollments)
                    .ThenInclude(e => e.Grades)
                .FirstOrDefaultAsync(c => c.IdCourse == courseId);

            if (course == null) return "Curso no encontrado.";

            // 2. Obtener asistencias del curso en una sola consulta agrupada para evitar N+1
            var totalClases = await _context.Attendances
                .Where(a => a.IdCourse == courseId)
                .Select(a => a.Date)
                .Distinct()
                .CountAsync();

            var attendanceCounts = await _context.AttendancesDetails
                .Where(a => a.Attendance!.IdCourse == courseId && a.Status == "P")
                .GroupBy(a => a.EnrollmentId)
                .Select(g => new { EnrollmentId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.EnrollmentId, x => x.Count);

            var terms = course.AcademicTerms.ToList();
            int activeTermsCount = terms.Count;

            var sb = new StringBuilder();
            sb.AppendLine($"# Contexto de Rendimiento del Curso: {course.Subject?.SubjetName ?? "Asignatura sin nombre"}");
            sb.AppendLine($"* Total de Estudiantes Matriculados: {course.Enrollments.Count}");
            sb.AppendLine($"* Clases impartidas a la fecha: {totalClases}");
            sb.AppendLine($"* Cortes Académicos configurados: {activeTermsCount}");
            sb.AppendLine();
            sb.AppendLine("## Listado de Estudiantes, Asistencia y Calificaciones:");

            foreach (var enrollment in course.Enrollments.OrderBy(e => e.Student?.LastName))
            {
                // Calcular porcentaje de asistencia del estudiante
                double asistenciaPorcentaje = 100.0;
                if (totalClases > 0)
                {
                    attendanceCounts.TryGetValue(enrollment.EnrollmentId, out int asistenciasAsistidas);
                    asistenciaPorcentaje = Math.Round((double)asistenciasAsistidas / totalClases * 100, 1);
                }

                // Calcular nota promedio del estudiante (promedio simple entre cortes, igual que en la sábana)
                double promedioNotas = 0.0;
                if (activeTermsCount > 0)
                {
                    var gradesDict = enrollment.Grades
                        .GroupBy(g => g.AssignmentId)
                        .ToDictionary(g => g.Key, g => g.First().Score ?? 0);

                    double grandTotal = 0;
                    foreach (var term in terms)
                    {
                        grandTotal += term.Assignments
                            .Where(a => gradesDict.ContainsKey(a.AssignmentId))
                            .Sum(a => gradesDict[a.AssignmentId]);
                    }
                    promedioNotas = Math.Round(grandTotal / activeTermsCount, 2);
                }

                string studentCode = enrollment.Student?.Id ?? "N/A";
                string studentName = enrollment.Student != null
                    ? $"{enrollment.Student.Name} {enrollment.Student.LastName}".Trim()
                    : "Estudiante";

                sb.AppendLine($"- **{studentName} ({studentCode})**: {asistenciaPorcentaje}% de asistencia | Promedio: {promedioNotas}/100");
            }

            return sb.ToString();
        }
        private async Task<string> GetCourseSyllabusContextAsync(int courseId)
        {
            var course = await _context.Courses
                .AsNoTracking()
                .Include(c => c.Subject)
                .Include(c => c.AcademicTerms)
                    .ThenInclude(s => s.Assignments)
                .FirstOrDefaultAsync(c => c.IdCourse == courseId);

            if (course == null) return "Curso no encontrado.";

            var syllabusItems = await _context.SyllabusItems
                .AsNoTracking()
                .Where(s => s.CourseId == courseId)
                .OrderBy(s => s.OrderIndex)
                .ThenBy(s => s.Date)
                .ToListAsync();

            var sb = new StringBuilder();
            sb.AppendLine($"# Contexto Curricular de la Asignatura: {course.Subject?.SubjetName}");
            sb.AppendLine($"* Horas por semana: {course.HoursPerWeek} horas");
            sb.AppendLine($"* Créditos: {course.Credits}");
            sb.AppendLine();

            if (syllabusItems.Any())
            {
                sb.AppendLine("## Contenidos del Syllabus:");
                foreach (var item in syllabusItems)
                {
                    sb.AppendLine($"- **{item.Date:dd/MM/yyyy} — {item.Content ?? "Sin contenido"}** | Objetivos: {item.Objectives ?? "N/A"} | Estrategias: {item.Strategies ?? "N/A"}");
                }
                sb.AppendLine();
            }

            sb.AppendLine("## Cortes y Evaluaciones del Curso:");

            if (course.AcademicTerms != null && course.AcademicTerms.Any())
            {
                foreach (var term in course.AcademicTerms.OrderBy(t => t.StartDate))
                {
                    string estado = term.EndDate < DateTime.Now ? "Impartido" : "Pendiente/En Desarrollo";
                    sb.AppendLine($"- **{term.Name}** ({estado})");
                    foreach (var assigment in term.Assignments)
                    {
                        sb.AppendLine($@"|**{assigment.Title}** ({assigment.Description}) | {assigment.MaxPoints} pts | {assigment.DueDate:dd/MM/yyyy} |");
                    }
                }
            }
            else if (!syllabusItems.Any())
            {
                sb.AppendLine("- No se han registrado bloques curriculares o temas en el plan de clase aún.");
            }

            return sb.ToString();
        }

        public async IAsyncEnumerable<string> GenerateResponseStreamAsync(
            string userQuery,
            string contextData,
            List<ChatMessage> history 
            )
        {
            var chatService = _kernel.GetRequiredService<IChatCompletionService>();
            // Definir la configuracion de ejecucion del prompt 
            var executionSettings = new OpenAIPromptExecutionSettings
            {
                MaxTokens = 2048,
                Temperature = 0.7F
            };
            var systemInstructions = $@"
                Sos el Co-piloto Académico y Creativo Inteligente de la Universidad URACCAN.
                Tu rol es asistir al docente proporcionando análisis detallados o material didáctico contextualizado para asignaturas de Ingeniería en Sistemas.

                INFORMACIÓN REAL DEL CURSO:
                {contextData}

                🛑 REGLA ESTRICTA DE FORMATO (SIN LATEX):
                - NUNCA utilices sintaxis matemática de LaTeX como '$\rightarrow$' ni símbolos similares.
                - Si necesitas indicar transiciones, pasos o flujos, utiliza flechas de texto estándar (→) o viñetas de Markdown.
                - Para representar fragmentos de código, variables o palabras reservadas (ej. const, let, int, etc.), utiliza exclusivamente comillas invertidas de Markdown (backticks): `const` o `let`.
                - Si ves expresiones como '\text{{texto}}', reemplásalas inmediatamente por **texto** en negritas.

                Presenta las propuestas didácticas de forma muy clara mediante listas, tablas estructuradas en Markdown y viñetas estándar. Responde siempre en español.
                ";
            var chatHistory = new ChatHistory();
            chatHistory.AddSystemMessage(systemInstructions);
            foreach(var message in history)
            {
                if(message.Role.Equals("user",StringComparison.OrdinalIgnoreCase ))
                    {
                    chatHistory.AddUserMessage(message.Content);
                }else if (message.Role.Equals("assistant", StringComparison.OrdinalIgnoreCase))
                {
                    chatHistory.AddAssistantMessage(message.Content);
                }
            }
            chatHistory.AddUserMessage(userQuery);
            var streamingResponse = chatService.GetStreamingChatMessageContentsAsync(chatHistory,executionSettings: executionSettings);
            await foreach (var chunk in streamingResponse)
            {
                if (chunk != null && !string.IsNullOrEmpty(chunk.Content))
                {
                    yield return chunk.Content;
                }
            }
            yield break;
        }

        public async Task ClearChatSessionAsync(int courseId)
        {
            var session = await _context.ChatsSessions
                .Include(s => s.Messages)
                .Where(s => s.CourseId == courseId)
                .FirstOrDefaultAsync();

            if (session != null)
            {
                if (session.Messages != null && session.Messages.Any())
                {
                    _context.ChatMessages.RemoveRange(session.Messages);
                }
                _context.ChatsSessions.Remove(session);
                await _context.SaveChangesAsync();
            }
        }
    }
}
