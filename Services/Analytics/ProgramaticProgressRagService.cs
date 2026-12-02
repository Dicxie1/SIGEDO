using Asistencia.Models;
using Asistencia.Models.DTOs;
using Asistencia.Models.ViewModels;
using DocumentFormat.OpenXml.InkML;
using Microsoft.SemanticKernel.ChatCompletion;
using System.Drawing;
using System.Reflection.Metadata.Ecma335;
using System.Text;

namespace Asistencia.Services.Analytics
{
    public class ProgramaticProgressRagService : SemanticKernelServiceBase
    {
        public ProgramaticProgressRagService(IConfiguration configuration) : base(configuration) { }

        public async IAsyncEnumerable<string> ResponseStreamAsync(ProgrammaticProgressViewModel programmatic, List<SyllabusItem> syllabus, GradebookViewModel gradebook, string userRequest)
        {
            var contextBuilder = new StringBuilder();
            var chatservice = KernelInstance.GetRequiredService<IChatCompletionService>();
            contextBuilder.AppendLine(builContext(programmatic, syllabus));
            contextBuilder.AppendLine();
            contextBuilder.AppendLine(PrepareGradebookContext(gradebook));
            string fullContextData = contextBuilder.ToString();
            string autoUserQuery = $@"
        Actuando como un consultor pedagógico experto, realiza un análisis reflexivo y redacta el informe 
        de Avance Programático correspondiente a este corte parcial. 
         {fullContextData}
        Debes estructurar tu respuesta en los siguientes 4 apartados obligatorios:
        1. **Contenidos Desarrollados:** Cruza las tareas evaluadas con el syllabus para describir de forma narrativa qué temas y unidades se cubrieron con éxito en la práctica.
        2. **Logros Obtenidos:** Resalta los hitos alcanzados basándote en los porcentajes de aprobación generales y el desempeño destacado en las tareas específicas de la matriz de calificaciones.
        3. **Dificultades Encontradas:** Analiza de manera crítica los factores que causaron reprobación, deserción o tareas con promedios bajos. Identifica si hay alguna debilidad en lógica de programación o asimilación de conceptos técnicos.
        4. **Observaciones y Ajustes Metodológicos:** Diseña propuestas y acciones didácticas concretas para el siguiente corte parcial que ayuden a remediar las dificultades detectadas en el grupo.

        Mantén un lenguaje profesional, constructivo y directamente aplicable al contexto de Ingeniería en Sistemas.
    ";
            var history = new ChatHistory();
            history.AddSystemMessage(autoUserQuery);
            history.AddUserMessage(userRequest);
            var streamingResponse = chatservice.GetStreamingChatMessageContentsAsync(history);
            // 4. Consumir el método de streaming que ya corregimos y optimizamos previamente
            await foreach (var chunk in streamingResponse)
            {
                if (chunk != null && !string.IsNullOrEmpty(chunk.Content))
                {
                    yield return chunk.Content;
                }
            }

        }
        private string builContext(ProgrammaticProgressViewModel programmatic, List<SyllabusItem> syllabus)
        {
            var context = new  StringBuilder();

            context.AppendLine($"# Datos de Avance programtico {programmatic.TermName}");
            context.AppendLine($"Carrera : {programmatic.CarrerName}");
            context.AppendLine($"Curso : {programmatic.CourseName}");
            context.AppendLine($"Parcial : {programmatic.TermName}");

            context.AppendLine("## 📊 MATRÍCULA Y ASISTENCIA");
            context.AppendLine("| Métrica de Matrícula | Varones (M) | Mujeres (F) | Total General |");
            context.AppendLine("| :--- | :---: | :---: | :---: |");
            context.AppendLine($"| **Matrícula Inicial** | {programmatic.Initial.Male} | {programmatic.Initial.Female} | {programmatic.Initial.Total} |");
            context.AppendLine($"| **Matrícula Final / Retenidos** | {programmatic.Final.Male} | {programmatic.Final.Female} | {programmatic.Final.Total} |");
            int deserciónM = programmatic.Initial.Male - programmatic.Final.Male;
            int deserciónF = programmatic.Initial.Female - programmatic.Final.Female;
            int deserciónTotal = programmatic.Initial.Total - programmatic.Final.Total;
            context.AppendLine($"| **Deserción (Bajas del corte)** | {deserciónM} | {deserciónF} | {deserciónTotal} |");

            context.AppendLine("### 📈 RENDIMIENTO ACADÉMICO DEL CORTE PARCIAL");
            context.AppendLine("| Estado de Estudiantes | Varones (Cantidad / %) | Mujeres (Cantidad / %) | Total (Cantidad / %) |");
            context.AppendLine("| :--- | :---: | :---: | :---: |");
            context.AppendLine($"| **No Examinados (N/A)** | {programmatic.NotExamined.Male} / -- | {programmatic.NotExamined.Female} / -- | {programmatic.NotExamined.Total} / -- |");

            // Aprobados con sus respectivos porcentajes calculados
            context.AppendLine($"| **Aprobados (Nota >= 60)** | {programmatic.Approved.Male} ({programmatic.ApprovedPct.Male}%) | {programmatic.Approved.Female} ({programmatic.ApprovedPct.Female}%) | {programmatic.Approved.Total} ({programmatic.ApprovedPct.Total}%) |");

            // Reprobados con sus respectivos porcentajes calculados
            context.AppendLine($"| **Reprobados (Nota < 60)** | {programmatic.Failed.Male} ({programmatic.FailedPct.Male}%) | {programmatic.Failed.Female} ({programmatic.FailedPct.Female}%) | {programmatic.Failed.Total} ({programmatic.FailedPct.Total}%) |");
            context.AppendLine();

            if (syllabus == null || !syllabus.Any() )
            {
                return "## 📋 PLANIFICACIÓN CURRICULAR (SYLLABUS)\n- No se han registrado temas ni unidades en el syllabus para este curso aún.\n";
            }
            context.AppendLine("## 📋 PLANIFICACIÓN CURRICULAR DEL CURSO (SYLLABUS)");
            context.AppendLine("A continuación se detallan las unidades cronológicas, objetivos y estrategias planificadas originalmente:");
            context.AppendLine();
            var orderedSyllabus = syllabus.OrderBy(s => s.OrderIndex).ThenBy(s => s.Date).ToList();
            foreach (var item in orderedSyllabus)
            {
                string fechaFormateada = item.Date.ToString("dd/MM/yyyy");

                context.AppendLine($"### 📍 Sesión (Fecha: {fechaFormateada})");
                context.AppendLine($"* **Contenido / Unidad:** {item.Content ?? "No especificado"}");
                context.AppendLine($"* **Objetivos de Aprendizaje:** {item.Objectives ?? "No especificado"}");
                context.AppendLine($"* **Estrategias Didácticas:** {item.Strategies ?? "No especificado"}");
                context.AppendLine($"* **Recursos Didácticos:** {item.Resources ?? "No especificado"}");
                context.AppendLine($"* **Criterios/Actividades de Evaluación:** {item.Evaluations ?? "No especificado"}");

                if (!string.IsNullOrEmpty(item.Bibliography))
                {
                    context.AppendLine($"* **Bibliografía de Apoyo:** {item.Bibliography}");
                }

                context.AppendLine("---"); // Separador visual entre sesiones del syllabus
            }
            return context.ToString();
        }
        public string GetPassingPercentage(ProgrammaticProgressViewModel programmatic)
        {
            StringBuilder sb = new StringBuilder();
            int deserciónM = programmatic.Initial.Male - programmatic.Final.Male;
            int deserciónF = programmatic.Initial.Female - programmatic.Final.Female;
            int deserciónTotal = programmatic.Initial.Total - programmatic.Final.Total;
            sb.AppendLine("## 📈 RENDIMIENTO ACADÉMICO DEL CORTE PARCIAL");
            sb.AppendLine("| Estado de Estudiantes | Varones (Cantidad / %) | Mujeres (Cantidad / %) | Total (Cantidad / %) |");
            sb.AppendLine("| :--- | :---: | :---: | :---: |");
            sb.AppendLine($"| **No Examinados (N/A)** | {programmatic.NotExamined.Male} / -- | {programmatic.NotExamined.Female} / -- | {programmatic.NotExamined.Total} / -- |");
            sb.AppendLine($"| **Aprobados (Nota >= 60)** | {programmatic.Approved.Male} ({programmatic.ApprovedPct.Male}%) | {programmatic.Approved.Female} ({programmatic.ApprovedPct.Female}%) | {programmatic.Approved.Total} ({programmatic.ApprovedPct.Total}%) |");
            return sb.ToString();
        }
        public string BuildAchivamentContext(ProgrammaticProgressViewModel programmatic)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(GetPassingPercentage(programmatic));
            return sb.ToString();
        }
        private string PrepareGradebookContext(GradebookViewModel gradebook)
        {
            if (gradebook == null || gradebook.Terms == null || !gradebook.Terms.Any())
            {
                return "## 📝 DETALLE DE TAREAS Y EVALUACIONES\n- No se han registrado evaluaciones ni tareas asignadas en este parcial.\n";
            }
            var sb = new StringBuilder();
            sb.AppendLine("## 📝 DETALLE DE TAREAS, EXÁMENES Y EVALUACIONES POR ESTUDIANTE");
            sb.AppendLine("A continuación se muestra el desglose de las actividades evaluativas y las notas obtenidas por el grupo:");
            sb.AppendLine();

            // 1. Mapear de forma plana todas las tareas para construir el diccionario de referencia rápido de la IA
            var allAssignments = gradebook.Terms
                .SelectMany(t => t.Assignments ?? new List<AssignmentHeaderDto>())
                .ToList();

            sb.AppendLine("### 🛠️ Estructura de Actividades Evaluadas:");
            foreach (var term in gradebook.Terms)
            {
                sb.AppendLine($"* **Período:** {term.Name}");
                if (term.Assignments != null)
                {
                    foreach (var assign in term.Assignments)
                    {
                        string tipo = assign.IsExam ? "Examen Parcial" : "Tarea/Laboratorio";
                        sb.AppendLine($"  - **{assign.Title}** | Tipo: {tipo} | Puntaje Máx: {assign.MaxPoints} pts");
                    }
                }
            }
            sb.AppendLine();
            sb.AppendLine("### 📊 Matriz de Rendimiento Individual:");
            sb.Append("| Estudiante (Carnet) | ");
            foreach (var assign in allAssignments)
            {
                sb.Append($"{assign.Title} (Máx: {assign.MaxPoints}) | ");
            }
            sb.AppendLine("Nota Final |");
            sb.Append("| :--- | ");
            foreach (var assign in allAssignments)
            {
                sb.Append(" :---: | ");
            }
            sb.AppendLine(" :---: |");
            if (gradebook.Students != null)
            {
                foreach (var student in gradebook.Students)
                {
                    sb.Append($"| {student.StudentFullName} ({student.StudentId}) | ");

                    foreach (var assign in allAssignments)
                    {
                        string notaStr = "N/A";
                        if (student.Grades != null && student.Grades.TryGetValue(assign.AssignmentId, out double nota))
                        {
                            notaStr = nota.ToString("0.#");
                        }
                        sb.Append($"{notaStr} | ");
                    }
                    sb.Append($"{student.FinalGrade.ToString("0.#")} |");
                    sb.AppendLine();
                }
            }
            sb.AppendLine();
            return sb.ToString();
        }
        public async Task GenerateReflectionAsync(
            ProgrammaticProgressViewModel programmatic,
            List<SyllabusItem> syllabusItems,
            GradebookViewModel gradebook,
            TermAverageSummaryDto termAverage,
            TermFailedReportDto termFailed,
            TermUnexaminedReportDto termUnexamined,
            List<LowestAssignmentDto> lowestAssignment,
            TermAnalyticsSummaryDto termAnalytics,
            AcademicTerm term,
            Stream response,
            ReflectionSection? onlySection = null,
            string? additionalPrompt = null)
        {
            var chatservice = KernelInstance.GetRequiredService<IChatCompletionService>();
            ReflectionSection[] sections = onlySection.HasValue
                ? new[] { onlySection.Value }
                : new[]
                {
                    ReflectionSection.DevelopedContents,
                    ReflectionSection.Achievements,
                    ReflectionSection.Weaknesses,
                    ReflectionSection.Recommendations,
                    ReflectionSection.Observations
                };

            foreach (var section in sections)
            {
                await SseWriter.SendAsync(response, "status", $"Generando {GetSectionLabel(section)}...");
                string context = section switch
                {
                    ReflectionSection.DevelopedContents => DevelopedContentsBuildContext(syllabusItems, gradebook, term),
                    ReflectionSection.Achievements => ArchivementBuildContext(termAverage, programmatic),
                    ReflectionSection.Weaknesses => WeaknessBuildContext(termFailed, termUnexamined, lowestAssignment, syllabusItems, term),
                    ReflectionSection.Recommendations => RecomendationBuildContext(lowestAssignment, termAnalytics),
                    ReflectionSection.Observations => ObservationBuildContext(programmatic, termAnalytics, syllabusItems),
                    _ => string.Empty
                };

                string prompt = CreatePrompt(section, context);
                if (!string.IsNullOrWhiteSpace(additionalPrompt))
                {
                    prompt += $@"

INSTRUCCIONES ADICIONALES DEL DOCENTE:
{additionalPrompt.Trim()}

Aplica estas instrucciones al redactar la sección actual. Conserva las reglas anteriores,
mantén el contenido fundamentado en el contexto académico y no inventes datos.";
                }

                var history = new ChatHistory();
                history.AddSystemMessage(prompt);
                await foreach (var chunk in chatservice.GetStreamingChatMessageContentsAsync(history))
                {
                    if (string.IsNullOrEmpty(chunk?.Content))
                        continue;

                    await SseWriter.SendAsync(
                        response,
                        section.ToString().ToLower(),
                        chunk.Content);
                }
            }
            await SseWriter.SendAsync(response, "completed", "done");
        }

        private static string GetSectionLabel(ReflectionSection section) => section switch
        {
            ReflectionSection.DevelopedContents => "Contenidos desarrollados",
            ReflectionSection.Achievements => "Logros",
            ReflectionSection.Weaknesses => "Limitaciones",
            ReflectionSection.Recommendations => "Recomendaciones",
            ReflectionSection.Observations => "Observaciones metodológicas",
            _ => section.ToString()
        };

        public string CreatePrompt(ReflectionSection section, string context)
        {
            return section switch
            {
                ReflectionSection.DevelopedContents => DevelopedContentsPrompt(context),
                ReflectionSection.Achievements => ArchivementPrompt(context),
                ReflectionSection.Weaknesses => WeaknessPrompt(context),
                ReflectionSection.Recommendations => RecomendationPrompt(context),
                ReflectionSection.Observations => ObservationPrompt(context),
                _ => ""
            };
        }

        public string DevelopedContentsPrompt(string context)
        {
            return $@"
Eres un docente universitario elaborando el apartado de Contenidos Desarrollados de un informe de avance programático.
Con base únicamente en las sesiones del Syllabus y las actividades evaluadas del corte académico:
Genera únicamente la sección: CONTENIDOS DESARROLLADOS.

REGLAS DE GENERACIÓN:
1. Resume de forma clara, narrativa y estructurada las unidades, temas y actividades prácticas o evaluativas desarrolladas durante el corte.
2. Basate exclusivamente en los contenidos y fechas proporcionados en el contexto; no inventes temas ajenos al syllabus.
3. NO incluyas introducciones, saludos ni títulos como 'Contenidos Desarrollados:'.
4. Mantén un tono formal y directo en español.

CONTEXTO ACADÉMICO:
{context}";
        }

        public string ArchivementPrompt(string context)
        {
            return $@"               
Eres un docente universitario con amplia experiencia elaborando informes de avance programático para carreras
Tu trabajo consiste únicamente en redactar el apartado solicitado utilizando un lenguaje administrativo, objetivo y profesional.
Nunca actúes como consultor, investigador, analista predictivo ni asesor.
No generes diagnósticos, modelos predictivos, análisis prospectivos, recomendaciones adicionales ni información que no haya sido solicitada.
Genera únicamente la sección: LOGROS ALCANZADOS.
REGLAS DE GENERACIÓN:
1. Resalta las competencias técnicas demostradas y métricas de aprobación sobresalientes en tareas o exámenes.
2. Mantén un tono constructivo y profesional orientado a la educación superior.
3. NO incluyas introducciones, títulos como 'Logros:', ni viñetas vacías.
4. NO redactes limitaciones ni recomendaciones.
CONTEXTO ACADÉMICO:
{context}
            ";
        }
        public string WeaknessPrompt(string context)
        {
            return $@"
Eres un consultor pedagógico universitario.
Analiza críticamente el contexto de notas bajos, problemas de lógica de programación y deserción.
Genera únicamente la sección: LIMITACIONES Y DIFICULTADES.

REGLAS DE GENERACIÓN:
1. Identifica objetivamente si hubo fallas en la asimilación de conceptos técnicos, entregas impuntuales o ausentismo.
2. Sé objetivo, constructivo y libre de culpas directas hacia los estudiantes.
3. NO incluyas introducciones, títulos como 'Limitaciones:', ni saludos.
4. NO redactes logros ni sugerencias.

CONTEXTO ACADÉMICO:
{context}";
        }

        public string RecomendationPrompt(string context)
        {
            return $@"
Eres un consultor pedagógico universitario.
Con base en las limitaciones detectadas en el contexto acadèmico, propone acciones de mejora.
Genera únicamente la sección: RECOMENDACIONES Y SUGERENCIAS METODOLÓGICAS.

REGLAS DE GENERACIÓN:
1. Propón acciones didácticas concretas para el docente (ej. laboratorios guiados, metodologías activas, tutorías grupales).
2. Enfócate en soluciones prácticas aplicables al siguiente corte parcial.
3. NO incluyas introducciones, títulos como 'Sugerencias:', ni resúmenes finales.
4. NO redactes logros ni estadísticas.

CONTEXTO ACADÉMICO:
{context}";
        }
        public string ObservationPrompt(string context)
        {
            return $@"
Eres un consultor pedagógico universitario en Ingeniería en Sistemas.
Analiza la dinámica general del grupo en el contexto recibido.
Genera únicamente la sección: OBSERVACIONES METODOLÓGICAS Y GENERALES.

REGLAS DE GENERACIÓN:
1. Sintetiza la actitud del grupo, la retención de la matrícula por género y el clima general de aprendizaje.
2. Mantén un estilo analítico y formal.
3. NO incluyas introducciones, títulos como 'Observaciones:', ni notas de cierre.

CONTEXTO ACADÉMICO:
{context}";
        }
        public string PreviewContext(TermFailedReportDto termReport, 
            TermUnexaminedReportDto termUnexaminedReport, 
            List<LowestAssignmentDto> lowestAssignment, 
            List<SyllabusItem> syllabus,
            string termName = "Corte Evaluativo"
            )
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine( FailedStudentContext(termReport));
            sb.AppendLine();
            sb.AppendLine(GetUnexaminedStudentCourseByTermContet(termUnexaminedReport));
            sb.AppendLine();
            sb.AppendLine(GetLowesAssignmesByTermAsync(lowestAssignment, termName));
            sb.AppendLine();
            sb.AppendLine(GetSyllabusContent(syllabus));
         
            return sb.ToString();
        }
        public string GetBestAssigmentByTerm(List<BestAssignmentDto> assignments)
        {
            StringBuilder sb = new StringBuilder();
            if(assignments == null || !assignments.Any())
            {
                return sb.AppendLine("### ⚠️ No hay datos suficientes\n*No se encontraron evaluaciones registradas o calificadas para este período.*")
                    .ToString();
            }
            string headerTitle = $"Evaluaciones - {assignments.First().TermName}";
            sb.AppendLine($"## 🏆 {headerTitle}");
            sb.AppendLine($"*Análisis de las **{assignments.Count}** actividades con mejor rendimiento académico en el grupo.*\n");
            var topAssignment = assignments.First();
            sb.AppendLine("> 🌟 **Actividad Estrella:** ");
            sb.AppendLine($"> **{topAssignment.Title}** con un **{topAssignment.AveragePercentage}%** de aprovechamiento promedio y **{topAssignment.ApprovalRate}%** de aprobación.");
            sb.AppendLine();

            // Tabla Comparativa
            sb.AppendLine("### 📊 Tabla Comparativa de Rendimiento");
            sb.AppendLine();
            sb.AppendLine("| # | Actividad | Tipo | Puntos Máx. | Promedio (%) | Nota Prom. | Aprobación (%) | Entregas |");
            sb.AppendLine("|---|---|---|:---:|:---:|:---:|:---:|:---:|");

            for (int i = 0; i < assignments.Count; i++)
            {
                var item = assignments[i];
                string typeBadge = item.IsExam ? "📝 Examen" : "📑 Acumulado";

                sb.AppendLine($"| {i + 1} | **{EscapeMarkdown(item.Title)}** | {typeBadge} | {item.MaxPoints} pts | **{item.AveragePercentage}%** | {item.AverageScore} / {item.MaxPoints} | {item.ApprovalRate}% | {item.TotalSubmissions} |");
            }

            sb.AppendLine();
            return sb.ToString();
        }
        private static string EscapeMarkdown(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return text.Replace("|", "\\|").Replace("\n", " ");
        }
        public string GetTermAverageSummaryContext(TermAverageSummaryDto? termAverage)
        {
            if (termAverage is null)
            {
                return """
            ## 📈 Promedio General: no disponible

            Este parcial no tiene actividades evaluativas registradas,
            por lo que no es posible calcular su promedio. No infieras porcentajes.
            """;
            }
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"## 📈 Promedio General: {termAverage.TermName}");
            sb.AppendLine();
            sb.AppendLine($"* **Rendimiento Global del Parcial:** `{termAverage.OverallTermAveragePercentage}%`");
            sb.AppendLine();
            sb.AppendLine("### Desglose por Componente:");
            sb.AppendLine($"* **Acumulado (Tareas/Labs):** `{termAverage.AccumulatedPerformancePercentage}%` de aprovechamiento.");
            sb.AppendLine($"* **Examen Parcial:** `{termAverage.ExamPerformancePercentage}%` de aprovechamiento.");

            return sb.ToString();
        }
        public string DevelopedContentsBuildContext(List<SyllabusItem> syllabus, GradebookViewModel gradebook, AcademicTerm term)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"## 📅 Corte Evaluativo: {term.Name} ({term.StartDate:dd/MM/yyyy} - {term.EndDate:dd/MM/yyyy})");
            sb.AppendLine();
            sb.AppendLine(GetSyllabusContent(syllabus));

            var termHeader = gradebook?.Terms?.FirstOrDefault(t => t.TermId == term.TermId);
            if (termHeader?.Assignments != null && termHeader.Assignments.Any())
            {
                sb.AppendLine();
                sb.AppendLine("## 📝 Evaluaciones y Actividades Ejecutadas en el Corte:");
                foreach (var assign in termHeader.Assignments)
                {
                    string tipo = assign.IsExam ? "Examen" : "Acumulado";
                    sb.AppendLine($"- **{assign.Title}** ({tipo}, {assign.MaxPoints} pts)");
                }
            }
            return sb.ToString();
        }

        public string ObservationBuildContext(ProgrammaticProgressViewModel programmatic, TermAnalyticsSummaryDto summary, List<SyllabusItem> syllabus)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(GetEnrollmendOutcomeStat(programmatic));
            sb.AppendLine();
            sb.AppendLine(GetAcademicPeformance(programmatic));
            sb.AppendLine();
            sb.AppendLine(GetTermAnalyticsSummaryAsync(summary));
            sb.AppendLine();
            sb.AppendLine(GetSyllabusContent(syllabus));
            return sb.ToString();
        }

        public string ArchivementBuildContext(TermAverageSummaryDto termSummary, ProgrammaticProgressViewModel programmatic)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(GetEnrollmendOutcomeStat(programmatic));
            sb.AppendLine();
            sb.AppendLine(GetAcademicPeformance(programmatic));
            sb.AppendLine();
            sb.AppendLine(GetTermAverageSummaryContext(termSummary));
            return sb.ToString();
        }
        public string WeaknessBuildContext(TermFailedReportDto termReport, 
            TermUnexaminedReportDto termUnexamined,
            List<LowestAssignmentDto> lowestAssignment,List<SyllabusItem> syllabus,
            AcademicTerm term)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(FailedStudentContext(termReport));
            sb.AppendLine();
            sb.AppendLine(GetUnexaminedStudentCourseByTermContet(termUnexamined));
            sb.AppendLine();
            sb.AppendLine(GetLowesAssignmesByTermAsync(lowestAssignment, term.Name));
            sb.AppendLine();
            sb.AppendLine(GetSyllabusContent(syllabus));
            return sb.ToString();
        }
        public string RecomendationBuildContext(List<LowestAssignmentDto> lowestAssignment, TermAnalyticsSummaryDto summary)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"## 📊 Resumen Estadístico - {summary.TermName}");
            sb.AppendLine($"* **Matrícula Total:** `{summary.TotalEnrolledStudents} estudiantes`\n");

            sb.AppendLine("| Métrica | Cantidad | Porcentaje (%) | Estado / Alerta |");
            sb.AppendLine("|---|:---:|:---:|:---:|");

            sb.AppendLine($"| 🔴 **Estudiantes Reprobados** | **{summary.FailedCount}** | **{summary.FailedPercentage}%** | {(summary.FailedPercentage > 20 ? "⚠️ Alto Rendimiento Crítico" : "🟢 Normal")} |");
            sb.AppendLine($"| 🟡 **No Examinados (Ausentes)** | **{summary.UnexaminedCount}** | **{summary.UnexaminedPercentage}%** | {(summary.UnexaminedCount > 0 ? "⚠️ Requiere Seguimiento" : "✅ Sin Pendientes")} |");
            sb.AppendLine($"| ⬛ **Deserción / Retiros** | **{summary.DropoutCount}** | **{summary.DropoutPercentage}%** | {(summary.DropoutCount > 0 ? "🔴 Alerta Retiro" : "🟢 Sin Retiros")} |");
     
            sb.AppendLine();
            return sb.ToString();
        }
        public string GetAcademicPeformance(ProgrammaticProgressViewModel programmatic)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("### 📈 RENDIMIENTO ACADÉMICO DEL CORTE PARCIAL");
            sb.AppendLine("| Estado de Estudiantes | Varones (Cantidad / %) | Mujeres (Cantidad / %) | Total (Cantidad / %) |");
            sb.AppendLine("| :--- | :---: | :---: | :---: |");
            sb.AppendLine($"| **No Examinados (N/A)** | {programmatic.NotExamined.Male} / -- | {programmatic.NotExamined.Female} / -- | {programmatic.NotExamined.Total} / -- |");

            //sbbados con sus respectivos porcentajes calculados
            sb.AppendLine($"| **Aprobados (Nota >= 60)** | {programmatic.Approved.Male} ({programmatic.ApprovedPct.Male}%) | {programmatic.Approved.Female} ({programmatic.ApprovedPct.Female}%) | {programmatic.Approved.Total} ({programmatic.ApprovedPct.Total}%) |");

            //sbobados con sus respectivos porcentajes calculados
            sb.AppendLine($"| **Reprobados (Nota < 60)** | {programmatic.Failed.Male} ({programmatic.FailedPct.Male}%) | {programmatic.Failed.Female} ({programmatic.FailedPct.Female}%) | {programmatic.Failed.Total} ({programmatic.FailedPct.Total}%) |");
            sb.AppendLine();
            sb.AppendLine();
            return sb.ToString();
        }
        public string GetEnrollmendOutcomeStat(ProgrammaticProgressViewModel programmatic)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("## 📊 MATRÍCULA Y ASISTENCIA");
            sb.AppendLine("| Métrica de Matrícula | Varones (M) | Mujeres (F) | Total General |");
            sb.AppendLine("| :--- | :---: | :---: | :---: |");
            sb.AppendLine($"| **Matrícula Inicial** | {programmatic.Initial.Male} | {programmatic.Initial.Female} | {programmatic.Initial.Total} |");
            sb.AppendLine($"| **Matrícula Final / Retenidos** | {programmatic.Final.Male} | {programmatic.Final.Female} | {programmatic.Final.Total} |");
            return sb.ToString();
        }
        public string FailedStudentContext(TermFailedReportDto report)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"## ⚠️ Estudiantes Reprobados - {report.TermName}");
            sb.AppendLine($"* **Nota Mínima de Aprobación:** `{report.PassingGrade} pts`");
            sb.AppendLine($"* **Estudiantes Reprobados:** **{report.FailedStudents.Count}** de `{report.TotalEvaluated}` evaluados.\n");
            sb.AppendLine("| # | Estudiante | Acumulado | Examen | Nota Final | Pendientes |");
            sb.AppendLine("|---|---|:---:|:---:|:---:|:---:|");
            for (int i = 0; i < report.FailedStudents.Count; i++)
            {
                var st = report.FailedStudents[i];
                sb.AppendLine($"| {i + 1} | **{st.StudentName}** | {st.AccumulatedScore} pts | {st.ExamScore} pts | **{st.FinalTermScore} pts** | {st.MissingAssignmentsCount} act. |");
            }

            sb.AppendLine();
            sb.AppendLine("> 💡 **Nota:** La nota final es calculada en base al peso ponderado del Acumulado y Examen Parcial.");
            return sb.ToString();

        }
        public string GetUnexaminedStudentCourseByTermContet(TermUnexaminedReportDto report)
        {
            if (report == null)
            {
                return "### ⚠️ Datos no disponibles\nNo se pudo obtener el reporte de estudiantes sin examen.";
            }

            switch (report.Status)
            {
                case TermUnexaminedReportStatus.TermNotFound:
                    return "### ⚠️ Corte no encontrado\nNo se encontró el corte académico solicitado.";
                case TermUnexaminedReportStatus.ExamNotConfigured:
                    return $"### ℹ️ Examen no configurado\nNo hay un examen configurado para el corte **{report.TermName}**.";
                case TermUnexaminedReportStatus.DataUnavailable:
                    return $"### ⚠️ Datos no disponibles\nNo se pudieron consultar los datos del examen para el corte **{report.TermName}**. Verifica el informe antes de interpretarlo.";
            }

            if (report.TotalGroupStudents == 0)
            {
                return $"### ℹ️ Sin estudiantes inscritos\nNo hay estudiantes registrados en el grupo del corte **{report.TermName}**.";
            }

            if (!report.UnexaminedStudents.Any())
            {
                return $"### ✅ Evaluación registrada para todo el grupo\nTodos los estudiantes inscritos realizaron la evaluación **{report.ExamTitle}** en el {report.TermName}.";
            }
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"## 📋 Reporte de Estudiantes No Examinados");
            sb.AppendLine($"* **Corte Evaluativo:** {report.TermName}");
            sb.AppendLine($"* **Evaluación:** {report.ExamTitle} ({report.ExamMaxPoints} pts)");
            sb.AppendLine($"* **Ausentes / Pendientes:** **{report.UnexaminedStudents.Count}** de `{report.TotalGroupStudents}` estudiantes en el grupo.\n");

            sb.AppendLine("| # | Carné / Código | Estudiante | Acumulado Previo | Act. Entregadas | Estado |");
            sb.AppendLine("|---|---|---|:---:|:---:|:---:|");
            for (int i = 0; i < report.UnexaminedStudents.Count; i++)
            {
                var st = report.UnexaminedStudents[i];
                sb.AppendLine($"| {i + 1} | `{st.Code}` | **{st.StudentName}** | {st.AccumulatedPointsEarned} pts | {st.CompletedAssignmentsCount} act. | 🔴 Sin Examen |");
            }

            sb.AppendLine();
            sb.AppendLine("> ⚠️ **Nota para el docente:** Estos estudiantes no registran nota en el examen del corte. Se recomienda verificar si cuentan con justificación para examen extraordinario/reprogramado.");

            return sb.ToString();
        }
        public string GetLowesAssignmesByTermAsync(List<LowestAssignmentDto> lowestAssignments, string termName)
        {
            StringBuilder sb = new StringBuilder();
            if (lowestAssignments == null || !lowestAssignments.Any())
            {
                return $"### 📌 Tareas de Menor Rendimiento\n*No hay tareas registradas o calificadas en el {termName}.*";
            }
            sb.AppendLine($"## ⚠️ Tareas con Menor Promedio - {termName}");
            sb.AppendLine($"*Listado de las **{lowestAssignments.Count}** actividades con el rendimiento más bajo del parcial.*\n");

            sb.AppendLine("| # | Actividad | Tipo | Pts Máx | Promedio Obt. | Rendimiento (%) | Tasa Aprobación |");
            sb.AppendLine("|---|---|:---:|:---:|:---:|:---:|:---:|");

            for (int i = 0; i < lowestAssignments.Count; i++)
            {
                var item = lowestAssignments[i];
                string typeLabel = item.IsExam ? "🔴 Examen" : "📘 Tarea/Lab";
                sb.AppendLine($"| {i + 1} | **{item.Title}** | {typeLabel} | {item.MaxPoints} pts | {item.AverageScore} pts | **{item.AveragePercentage}%** | {item.ApprovalRate}% ({item.ApprovedStudents}/{item.TotalSubmissions}) |");
            }

            sb.AppendLine();
            sb.AppendLine("> 💡 **Sugerencia pedagógica:** Estas actividades representan los temas con mayor dificultad para los estudiantes. Se recomienda revisar si requieren un reforzamiento o repaso de conceptos.");
            return sb.ToString();
        }
        public string GetSyllabusContent(List<SyllabusItem> syllabus)
        {
            StringBuilder sb = new StringBuilder();
            if (syllabus == null || !syllabus.Any())
            {
                return "## 📋 PLANIFICACIÓN CURRICULAR (SYLLABUS)\n- No se han registrado temas ni unidades en el syllabus para este curso aún.\n";
            }
            sb.AppendLine("## 📋 PLANIFICACIÓN CURRICULAR DEL CURSO (SYLLABUS)");
            sb.AppendLine("A continuación se detallan las unidades cronológicas, objetivos y estrategias planificadas originalmente:");
            sb.AppendLine();
            var orderedSyllabus = syllabus.OrderBy(s => s.OrderIndex).ThenBy(s => s.Date).ToList();
            foreach (var item in orderedSyllabus)
            {
                string fechaFormateada = item.Date.ToString("dd/MM/yyyy");

                sb.AppendLine($"### 📍 Sesión (Fecha: {fechaFormateada})");
                sb.AppendLine($"* **Contenido / Unidad:** {item.Content ?? "No especificado"}");
                sb.AppendLine($"* **Estrategias Didácticas:** {item.Strategies ?? "No especificado"}");

                sb.AppendLine("---"); // Separador visual entre sesiones del syllabus
            }
            return sb.ToString();
        }
        public string GetTermAnalyticsSummaryAsync(TermAnalyticsSummaryDto summary)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"## 📊 Resumen Estadístico del Parcial - {summary.TermName}");
            sb.AppendLine($"* **Matrícula Inicial del Curso:** `{summary.TotalEnrolledStudents} estudiantes`\n");

            // Tabla 1: Indicadores Principales
            sb.AppendLine("### 📈 Indicadores Académicos");
            sb.AppendLine("| Métrica | Cantidad | Porcentaje (%) |");
            sb.AppendLine("|---|:---:|:---:|");
            sb.AppendLine($"| 🔴 **Estudiantes Reprobados** | **{summary.FailedCount}** | **{summary.FailedPercentage}%** |");
            sb.AppendLine($"| 🟡 **No Examinados (Ausentes)** | **{summary.UnexaminedCount}** | **{summary.UnexaminedPercentage}%** |");
            sb.AppendLine($"| ⬛ **Deserción / Retiros** | **{summary.DropoutCount}** | **{summary.DropoutPercentage}%** |");
            sb.AppendLine();
            sb.AppendLine("### ⚠️ Actividades con Menor Rendimiento");
            if (summary.LowestPerformanceAssignments.Any())
            {
                sb.AppendLine("| Actividad | Promedio (%) |");
                sb.AppendLine("|---|:---:|");

                foreach (var item in summary.LowestPerformanceAssignments)
                {
                    sb.AppendLine($"| {item.Title} | **{item.AveragePercentage}%** |");
                }
            }
            else
            {
                sb.AppendLine("*No hay actividades registradas o evaluadas para este período.*");
            }

            return sb.ToString();
        }

    }
    public enum ReflectionSection
    {
        DevelopedContents,
        Achievements,
        Weaknesses,
        Recommendations,
        Observations
    }
}
