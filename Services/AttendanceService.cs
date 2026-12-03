using Asistencia.Data;
using Asistencia.Documents.Attendance.Models;
using Asistencia.Documents.Attendance.Pdf;
using Asistencia.Documents.Attendance.Spreadsheet;
using Asistencia.Extensions;
using Asistencia.Models;
using Asistencia.Models.DTOs;
using Asistencia.Models.Enums;
using Asistencia.Models.ViewModels;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
namespace Asistencia.Services
{
    public class AttendanceService
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _env;
        public AttendanceService(ApplicationDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }
        public async Task<AttendanceReportModel> GetReportDataAsync(int courseId)
        {
            // 1. Obtener información del Curso (Cabecera del Reporte)
            var course = await _context.Courses
                .Include(c => c.Subject)        // Asignatura
                .Include(c => c.AcademicTerms)   // Semestre/Periodo
                .FirstOrDefaultAsync(c => c.IdCourse == courseId);

            if (course == null) throw new Exception("Curso no encontrado");

            // 2. Obtener TODAS las asistencias registradas para ese curso
            var enrollments = await _context.Enrollments
                 .Where(e => e.IdCourse == courseId)
                 .Include(e => e.AttendanceDetails)
                 .Include(e => e.Student) // Traemos al estudiante para obtener el Nombre
                 .Where(e => e.Status == EnrollmentStatus.Active) // Opcional: Solo activos
                 .OrderBy(e => e.Student!.LastName) // Orden Alfabético
                 .ThenBy(e => e.Student!.Name)
                 .ToListAsync();

            // 3. Obtener las fechas ÚNICAS de las clases (Columnas del reporte)
            // Ordenamos cronológicamente
            var sessions = await _context.Attendances
                .Where(a => a.IdCourse == courseId)
                .Include(a => a.AttendanceDetails)
                .ToListAsync();

            // 4. Obtener la lista MAESTRA de estudiantes inscritos
            // (Es mejor consultar 'Enrollments' para no omitir alumnos sin asistencia registrada)
            var distinctDates = sessions
                 .Select(a => a.Date)
                 .Distinct()
                 .OrderBy(d => d)
                 .ToList();


            // 5. Transformar la data (Cruzar Estudiantes vs Fechas)
            var studentRows = new List<StudentAttendance>();
            decimal totalCourseHours = sessions.Sum(a => a.TotalHours);
            foreach (var enrolled in enrollments)
            {
                var row = new StudentAttendance
                {
                    StudentName = $"{enrolled.Student.LastName}, {enrolled.Student.Name}", // Formato: Pérez, Juan
                    StudentId = enrolled.Student.Id, // Carnet
                    AttendanceLog = new Dictionary<DateOnly, string>(),
                    AttendancePercentage = 0
                };
                int totalClasses = distinctDates.Count;
                decimal studentTotalHoursAttended = 0;
                // Para cada fecha que hubo clase, buscamos el estado del alumno
                foreach (var date in distinctDates)
                {
                    // A. Buscar la sesión de esa fecha (Maestro)
                    var session = sessions.FirstOrDefault(s => s.Date == date);

                    if (session != null)
                    {
                        // B. Buscar el detalle de este estudiante específico en esa sesión
                        // Asumimos que AttendanceDetail tiene EnrollmentId o StudentId
                        var detail = session.AttendanceDetails
                            .FirstOrDefault(d => d.EnrollmentId == enrolled.EnrollmentId);

                        if (detail != null)
                        {
                            AttendanceStatus statusEnum = MapToEnum(detail.Status);
                            // --- LÓGICA VISUAL (LETRA) ---
                            // Mostramos la letra, o si prefieres, las horas (ej: "2/3")
                            // Si usas el Enum Status, lo convertimos a letra
                            row.AttendanceLog.Add(date, statusEnum.ToLetter());

                            // --- LÓGICA MATEMÁTICA (ACUMULADOR) ---
                            // Sumamos las horas que el estudiante estuvo presente
                            // OJO: Solo sumamos si el estado cuenta como presente (P o T)
                            if (statusEnum.CountsAsPresent())
                            {
                                studentTotalHoursAttended += detail.HoursAttended;
                            }
                        }
                        else
                        {
                            // Hubo clase (Session existe) pero no hay detalle del alumno = Ausente
                            row.AttendanceLog.Add(date, "-");
                            // No sumamos nada a studentTotalHoursAttended
                        }
                    }
                }

                // Calcular %
                if (totalClasses > 0)
                {
                    decimal percentage = (studentTotalHoursAttended / totalCourseHours) * 100;

                    // Redondeamos y convertimos a double para el ViewModel
                    row.AttendancePercentage = (double)Math.Round(percentage, 0);
                }
                else
                {
                    // Si no se han impartido horas, el porcentaje es 100% o 0% según política
                    row.AttendancePercentage = 100;
                }

                studentRows.Add(row);
            }

            // 6. Construir el Modelo Final
            return new AttendanceReportModel
            {
                UniversityName = "URACCAN",
                Campus = "Sede Central",
                CourseName = course.Subject.SubjetName,
                ProfessorName =  "Dicxie Danuard Madrigal",
                Term =  "Período Actual",
                Dates = distinctDates,
                Students = studentRows
            };
        }
        // -------------------------------------------------------------------
        // MÉTODO AUXILIAR (TRADUCTOR STRING -> ENUM)
        // -------------------------------------------------------------------
        private AttendanceStatus MapToEnum(string statusDbValue)
        {
            if (string.IsNullOrEmpty(statusDbValue)) return AttendanceStatus.Absent;

            // Normalizamos a mayúsculas y quitamos espacios por si acaso
            string normalized = statusDbValue.Trim().ToUpper();

            // Ajusta estos casos según lo que realmente guardes en tu BD
            return normalized switch
            {
                "P" or "PRESENTE" or "PRESENT" => AttendanceStatus.Present,
                "A" or "AUSENTE" or "ABSENT" => AttendanceStatus.Absent,
                "T" or "TARDANZA" or "LATE" or "L" => AttendanceStatus.Late,
                "J" or "JUSTIFICADO" or "EXCUSED" => AttendanceStatus.Excused,
                "R" or "RETIRADO" => AttendanceStatus.Withdrawn,
                _ => AttendanceStatus.Absent // Valor por defecto si no reconoce el string
            };
        }
        public async Task<byte[]> GetAttendanceCoursePdfAsync(int courseId)
        {
            // Obtener datos para el reporte PDF
            var reportData = await GetReportDataAsync(courseId);
            var document = new CourseAttendanceReportDocument(reportData);
            return document.GeneratePdf();
        }

        public async Task<byte[]> GetAttendanceDailyPdfAsync(int attendanceId)
        {
            // Obtener datos para la hoja diaria de asistencia
            var attendance = await _context.Attendances
                .Include(a => a.Course)
                    .ThenInclude(c => c.Subject)
                .Include(a => a.AttendanceDetails)
                    .ThenInclude(ad => ad.Enrollment)
                        .ThenInclude(e => e.Student)
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.AttendanceId == attendanceId);

            if (attendance == null) throw new Exception("Registro de asistencia no encontrado");

            var courseInfo = new CourseAttendance
            {
                Career = "N/A",
                Regimen = "N/A",
                Modality = "N/A",
                AcademicYear = DateTime.Now.Year,
                Year = DateTime.Now.Year,
                Semester = "N/A",
                Shift = "N/A",
                Section = "N/A",
                Grade = "N/A",
                Campus = "URACCAN",
                CourseCode = attendance.Course?.IdCourse.ToString() ?? "N/A",
                CourseName = attendance.Course?.Subject?.SubjetName ?? "Curso no encontrado",
                TeacherName = "Dicxie Danuard Madrigal"
            };

            var students = attendance.AttendanceDetails
                .Select(ad => new StudentInfo
                {
                    Code = ad.Enrollment?.Student?.Id ?? "N/A",
                    FullName = $"{ad.Enrollment?.Student?.LastName}, {ad.Enrollment?.Student?.Name}",
                    AttendanceStatus = ad.Status,
                    HoursAttended = (int)ad.HoursAttended,
                    Note = ad.Observation ?? ""
                })
                .OrderBy(s => s.FullName)
                .ToList();

            var logoPath = Path.Combine(_env.WebRootPath ?? string.Empty, "img", "logo.png");
            var document = new DailyAttendanceSheetDocument(courseInfo, students, logoPath);
            return document.GeneratePdf();
        }

        public async Task<AttendanceViewDto?> GetSessionDetailViewAsync(int courseId, int attendanceId)
        {
            var attendance = await LoadSessionAttendanceAsync(courseId, attendanceId);
            if (attendance == null || attendance.Course == null)
            {
                return null;
            }

            var subject = await ResolveSubjectAsync(attendance.Course);
            var orderedDetails = GetOrderedDetails(attendance);
            var summary = BuildSessionSummary(orderedDetails);

            int percentage = summary.TotalStudents == 0
                ? 0
                : (int)Math.Round(((double)(summary.PresentCount + summary.LateCount) / summary.TotalStudents) * 100);

            return new AttendanceViewDto
            {
                AttendanceId = attendance.AttendanceId,
                CourseId = attendance.IdCourse,
                CourseName = subject?.SubjetName ?? "Asignatura no encontrada",
                Date = attendance.Date,
                Topic = attendance.Topic,
                TotalHours = attendance.TotalHours,
                AttendancePercentage = percentage,
                Summary = new AttendanceSummaryDto
                {
                    TotalStudents = summary.TotalStudents,
                    TotalStudentsWomen = summary.TotalWomen,
                    TotalStudentMen = summary.TotalMen,
                    PresentCount = summary.PresentCount,
                    PresentWomen = summary.PresentWomen,
                    PresentMen = summary.PresentMen,
                    LateCount = summary.LateCount,
                    LateWomen = summary.LateWomen,
                    LateMen = summary.LateMen,
                    AbsentCount = summary.AbsentCount,
                    AbsentCountWomen = summary.AbsentWomen,
                    AbsentCountMen = summary.AbsentMen,
                    JustifiedCount = summary.ExcusedCount,
                    JustifiedCountWomen = summary.ExcusedWomen,
                    JustifiedCountMen = summary.ExcusedMen
                },
                AttendanceDetail = orderedDetails
                    .Select(detail =>
                    {
                        var student = detail.Enrollment!.Student!;
                        return new AttendanceViewDetailDto
                        {
                            EnrollmentCode = detail.EnrollmentId,
                            StudentCode = string.IsNullOrEmpty(student.Id) ? "0" : student.Id,
                            StudentName = $"{student.Name} {student.LastName}".Trim(),
                            StudentInitials = Utils.GetInitials(student.Name ?? string.Empty, student.LastName ?? string.Empty),
                            Status = detail.Status,
                            HoursAttended = detail.HoursAttended,
                            Observation = detail.Observation
                        };
                    })
                    .OrderBy(s => s.StudentName)
                    .ToList()
            };
        }

        public async Task<AttendanceUpdateDto?> GetSessionForEditAsync(int courseId, int attendanceId)
        {
            var attendance = await _context.Attendances
                .Include(a => a.AttendanceDetails)
                    .ThenInclude(d => d.Enrollment)
                        .ThenInclude(e => e!.Student)
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.AttendanceId == attendanceId && a.IdCourse == courseId);

            if (attendance == null)
            {
                return null;
            }

            return new AttendanceUpdateDto
            {
                IdCourse = attendance.IdCourse,
                AttendanceId = attendance.AttendanceId,
                Date = attendance.Date,
                Topic = attendance.Topic,
                Hours = attendance.TotalHours,
                AttendanceDetail = attendance.AttendanceDetails
                    .Where(d => d.Enrollment?.Student != null)
                    .Select(d => new AttendenceUpdateDetailsDto
                    {
                        EnrollmentId = d.Enrollment!.EnrollmentId,
                        StudentFullName = $"{d.Enrollment.Student!.Name} {d.Enrollment.Student.LastName}".Trim(),
                        Status = d.Status,
                        HoursAttended = d.HoursAttended,
                        Observation = d.Observation
                    })
                    .ToList()
            };
        }

        public async Task<(bool Success, bool NotFound, string? Message)> UpdateSessionAttendanceAsync(AttendanceUpdateDto model)
        {
            var session = await _context.Attendances
                .Include(a => a.AttendanceDetails)
                .FirstOrDefaultAsync(a => a.AttendanceId == model.AttendanceId);

            if (session == null)
            {
                return (false, true, $"Sesión {model.AttendanceId} no encontrada");
            }

            session.Date = model.Date;
            session.Topic = model.Topic;
            session.TotalHours = model.Hours;

            foreach (var incomingDetail in model.AttendanceDetail)
            {
                var dbDetail = session.AttendanceDetails
                    .FirstOrDefault(d => d.EnrollmentId == incomingDetail.EnrollmentId);

                if (dbDetail != null)
                {
                    dbDetail.Status = incomingDetail.Status;
                    dbDetail.HoursAttended = incomingDetail.HoursAttended;
                    dbDetail.Observation = incomingDetail.Observation;
                }
            }

            try
            {
                await _context.SaveChangesAsync();
                return (true, false, null);
            }
            catch (Exception ex)
            {
                return (false, false, "Error al actualizar: " + ex.Message);
            }
        }

        public async Task<int> GetAttendancePercentageAsync(int enrollmentId)
        {
            var enrollment = await _context.Enrollments
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.EnrollmentId == enrollmentId);

            if (enrollment == null)
            {
                return 0;
            }

            decimal totalCourseHours = await GetTotalCourseHoursAsync(enrollment.IdCourse);
            if (totalCourseHours <= 0)
            {
                return 0;
            }

            decimal attendanceHours = await GetTotalAttendanceHoursAsync(enrollmentId);
            return (int)Math.Round((attendanceHours * 100) / totalCourseHours);
        }

        public async Task<decimal> GetTotalCourseHoursAsync(int courseId)
        {
            return await _context.Attendances
                .Where(a => a.IdCourse == courseId)
                .SumAsync(a => a.TotalHours);
        }

        public async Task<decimal> GetTotalAttendanceHoursAsync(int enrollmentId)
        {
            return await _context.AttendancesDetails
                .Where(d => d.EnrollmentId == enrollmentId && (d.Status == "P" || d.Status == "T"))
                .SumAsync(a => a.HoursAttended);
        }

        public async Task<SessionAttendanceReportModel?> GetSessionReportDataAsync(int courseId, int attendanceId)
        {
            var attendance = await LoadSessionAttendanceAsync(courseId, attendanceId);
            if (attendance == null || attendance.Course == null)
            {
                return null;
            }

            var subject = await ResolveSubjectAsync(attendance.Course);
            var teacher = attendance.Course.Schedules
                .Select(s => s.Teacher)
                .FirstOrDefault(t => t != null);

            var professorName = teacher != null
                ? $"{teacher.FirstName} {teacher.LastName}".Trim()
                : "Docente asignado";

            var orderedDetails = GetOrderedDetails(attendance);
            var summary = BuildSessionSummary(orderedDetails);

            var studentRows = orderedDetails
                .Select(detail =>
                {
                    var student = detail.Enrollment!.Student!;
                    var statusEnum = MapToEnum(detail.Status);
                    return new SessionStudentAttendanceRow
                    {
                        StudentCode = student.Id,
                        FullName = $"{student.LastName}, {student.Name}".Trim(' ', ','),
                        StatusCode = statusEnum.ToLetter(),
                        StatusLabel = statusEnum.ToFriendlyName(),
                        StatusColorHex = statusEnum.ToColorHex(),
                        HoursAttended = detail.HoursAttended,
                        Observation = detail.Observation ?? string.Empty
                    };
                })
                .ToList();

            double attendancePercentage = summary.TotalStudents == 0
                ? 0
                : Math.Round(((double)(summary.PresentCount + summary.LateCount) / summary.TotalStudents) * 100, 1);

            var campus = !string.IsNullOrWhiteSpace(attendance.Course.Classroom?.Location)
                ? attendance.Course.Classroom.Location
                : "URACCAN";

            return new SessionAttendanceReportModel
            {
                Campus = campus,
                LogoPath = Path.Combine(_env.WebRootPath ?? string.Empty, "img", "logo.png"),
                CourseId = attendance.IdCourse,
                CourseCode = subject?.SubjectId ?? attendance.Course.SubjectId,
                CourseName = subject?.SubjetName ?? "Asignatura no encontrada",
                CareerName = subject?.Career?.Name ?? string.Empty,
                ProfessorName = professorName,
                Term = $"{attendance.Course.Semester} {attendance.Course.Year}".Trim(),
                Shift = attendance.Course.Shift,
                ClassroomName = attendance.Course.Classroom?.ClassroomName ?? "N/D",
                AttendanceId = attendance.AttendanceId,
                SessionDate = attendance.Date,
                Topic = attendance.Topic,
                TotalHours = attendance.TotalHours,
                AttendancePercentage = attendancePercentage,
                Summary = summary,
                Students = studentRows
            };
        }

        private async Task<Models.Attendance?> LoadSessionAttendanceAsync(int courseId, int attendanceId)
        {
            return await _context.Attendances
                .Include(a => a.Course)
                    .ThenInclude(c => c!.Subject)
                        .ThenInclude(s => s!.Career)
                .Include(a => a.Course)
                    .ThenInclude(c => c!.Classroom)
                .Include(a => a.Course)
                    .ThenInclude(c => c!.Schedules)
                        .ThenInclude(s => s.Teacher)
                .Include(a => a.AttendanceDetails)
                    .ThenInclude(ad => ad.Enrollment)
                        .ThenInclude(e => e!.Student)
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.IdCourse == courseId && a.AttendanceId == attendanceId);
        }

        private async Task<Subject?> ResolveSubjectAsync(Course course)
        {
            if (course.Subject != null || string.IsNullOrWhiteSpace(course.SubjectId))
            {
                return course.Subject;
            }

            return await _context.Subjects
                .Include(s => s.Career)
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SubjectId == course.SubjectId);
        }

        private static List<AttendanceDetail> GetOrderedDetails(Models.Attendance attendance)
        {
            return attendance.AttendanceDetails
                .Where(ad => ad.Enrollment?.Student != null)
                .OrderBy(ad => ad.Enrollment!.Student!.LastName)
                .ThenBy(ad => ad.Enrollment!.Student!.Name)
                .ToList();
        }

        private SessionAttendanceSummary BuildSessionSummary(IEnumerable<AttendanceDetail> details)
        {
            var summary = new SessionAttendanceSummary();

            foreach (var detail in details)
            {
                var student = detail.Enrollment!.Student!;
                var statusEnum = MapToEnum(detail.Status);
                bool isWoman = student.Sexo == Sex.Femenino;
                bool isMan = student.Sexo == Sex.Masculino;

                summary.TotalStudents++;
                if (isWoman) summary.TotalWomen++;
                else if (isMan) summary.TotalMen++;

                switch (statusEnum)
                {
                    case AttendanceStatus.Present:
                        summary.PresentCount++;
                        if (isWoman) summary.PresentWomen++;
                        else if (isMan) summary.PresentMen++;
                        break;
                    case AttendanceStatus.Late:
                        summary.LateCount++;
                        if (isWoman) summary.LateWomen++;
                        else if (isMan) summary.LateMen++;
                        break;
                    case AttendanceStatus.Excused:
                        summary.ExcusedCount++;
                        if (isWoman) summary.ExcusedWomen++;
                        else if (isMan) summary.ExcusedMen++;
                        break;
                    case AttendanceStatus.Absent:
                        summary.AbsentCount++;
                        if (isWoman) summary.AbsentWomen++;
                        else if (isMan) summary.AbsentMen++;
                        break;
                }
            }

            return summary;
        }

        public async Task<byte[]?> GetSessionAttendancePdfAsync(int courseId, int attendanceId)
        {
            var reportData = await GetSessionReportDataAsync(courseId, attendanceId);
            if (reportData == null)
            {
                return null;
            }

            var document = new SessionAttendanceReportDocument(reportData);
            return document.GeneratePdf();
        }

        public async Task<byte[]> GetAttendanceExcelAsync(int courseId)
        {
            // 1. Obtener los datos crudos de la base de datos (PostgreSQL)
            var course = await _context.Courses
                .Include(c => c.Subject)
                .Include(c => c.Enrollments)
                    .ThenInclude( c => c.Student)
                .Include(c => c.Attendances.OrderBy(s => s.Date))
                    .ThenInclude(s => s.AttendanceDetails)
                        .ThenInclude(ad => ad.Enrollment)
                .AsNoTracking() // Fundamental para que sea rápido y consuma poca RAM
                .FirstOrDefaultAsync(c => c.IdCourse == courseId);

            if (course == null) throw new Exception("Curso no encontrado");

            // 2. Mapear al DTO neutral
            var sheetData = new AttendanceSheetData
            {
                CourseName = course?.Subject?.SubjetName ?? "N/A",
                CourseHour = course.TotalHours,
                LogoPath = Path.Combine(_env.WebRootPath, "img", "logo.png"),
                SessionDates = course.Attendances.Select(s => s.Date).ToList()
            };

            var studentsSorted = course.Enrollments.OrderBy(s => s.Student.LastName).ToList();

            foreach (var student in studentsSorted)
            {
                var row = new StudentAttendanceRow
                {
                    Carnet = student.Student.Id, // Asegúrate que la propiedad se llame así
                    FullName = $"{student.Student.LastName}, {student.Student.Name}",
                    TotalAbsences = 0
                };

                // Procesar las asistencias de este estudiante
                foreach (var session in course.Attendances)
                {
                    var attendanceRecord = session.AttendanceDetails.FirstOrDefault(a => a.Enrollment.StudentId == student.StudentId);
                    decimal sessionTotalHour = session.TotalHours;
                    decimal absentHourThisSession = 0;
                    if (attendanceRecord != null)
                    {
                        string status = attendanceRecord.Status.Trim() switch
                        {
                            "P" => "P",
                            "J" => "J",
                            "A" => "A",
                            "T" => "T",
                            _ => "-"
                        };
                        row.Attendances.Add(session.Date, status);
                        decimal attended = attendanceRecord.HoursAttended;
                        absentHourThisSession = sessionTotalHour - attended;
                        if (!string.IsNullOrEmpty(attendanceRecord.Status) && attendanceRecord.Status == "A")
                        {
                            row.TotalAbsences++;
                        }
                    }
                    else
                    {
                        row.Attendances.Add(session.Date, "-");
                        absentHourThisSession = sessionTotalHour;
                    }
                    if(absentHourThisSession > 0)
                    {
                        row.TotalAbsences += absentHourThisSession;
                    }
                }
                if(sheetData.CourseHour > 0)
                {
                    row.AbsencePercentage =  (row.TotalAbsences / sheetData.CourseHour) * 100;
                }

                sheetData.Students.Add(row);
            }

            // 3. Delegar la creación del archivo a la clase especialista
            var excelGenerator = new ExcelAttendanceGenerator();
            byte[] excelBytes = excelGenerator.GenerateSheet(sheetData);

            return excelBytes;
        }
    }
    
}
