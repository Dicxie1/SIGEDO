using Asistencia.Data;
using Asistencia.Documents.Attendance.Models;
using Asistencia.Documents.FullReport;
using Asistencia.Documents.FullReport.Models;
using Asistencia.Extensions;
using Asistencia.Models;
using Asistencia.Models.DTOs;
using Asistencia.Models.ViewModels;
using Asistencia.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QRCoder.Extensions;
using QuestPDF.Fluent;
using System.Text;
using Asistencia.Documents.Attendance.Pdf;
namespace Asistencia.Controllers;

public class CourseController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly AttendanceService _attendanceService;
    private readonly ReportTermService _progressService;
    private readonly SyllabusService _syllabusService;
    private readonly ChatAiService _chatAiService;
    private readonly EnrollmentService _enrollmentService;
    private readonly IWebHostEnvironment _environment;
    public CourseController(ApplicationDbContext context, 
        AttendanceService attendanceService, 
        ReportTermService progressService, 
        SyllabusService syllabusService,
        ChatAiService chatAiService,
        EnrollmentService enrollmentService,
        IWebHostEnvironment environment
        )
    {
        _context = context;
        _attendanceService = attendanceService;
        _progressService = progressService;
        _syllabusService = syllabusService;
        _chatAiService = chatAiService;
        _enrollmentService = enrollmentService;
        _environment = environment;
    }
    public IActionResult Index()
    {
        return View();
    }

    public async Task<IActionResult> Admin()
    {
        List<Career> careers = await _context.Careers.ToListAsync();
        ViewBag.CourseList = new SelectList(careers, "CareerId", "Name");

        var courses = await _context.Courses
            .Include(c => c.Subject)
            .Include(c => c.Classroom)
            .ToListAsync();
        // ViewModels
        var viewModel = new CourseListViewModel
        {
            Courses = courses,
            ActiveCourses =  courses
                .Where(c => c.isActive == true )
                .ToList(),
            Classrooms =  await _context.Classrooms.ToListAsync()
        };
        var classrooms = await _context.Classrooms
            .OrderBy(c => c.ClassroomName)
            .ToListAsync();
        ViewBag.ClassroomList = new SelectList(classrooms, "ClassroomId", "ClassroomName");
        var academicPeriod = await _context.AcademicPeriods.ToListAsync();
        ViewBag.AcademicPeriod =  new SelectList(academicPeriod, "AcademicPeriodId","Name" );
        return View(viewModel);
    }
    [HttpGet("Course/{courseId}/Details")]
    public async Task<IActionResult> Details(int courseId)
    {
        var _syllabusService = new SyllabusService(_context);
        // Carga todo los datos de curso
        // registrode de asignatura, carrera, aula, matricula, parciales, tareas, estudiantes, calificacion  
        var course = await _context.Courses
            .Include( c => c.Subject)
                .ThenInclude(s => s!.Career)
            .Include(c => c.Classroom)
            .Include(c => c.Enrollments)
                .ThenInclude(st => st.Student)
            .Include(c => c.AcademicTerms)
            .ThenInclude(t => t.Assignments)
            .ThenInclude(w => w.Grades)
                .FirstOrDefaultAsync( m=> m.IdCourse == courseId);
        var subject = await _context.Subjects
            .FindAsync(course!.SubjectId);
        ViewBag.CourseId = courseId;
        if(course == null) {return View("CourseNotFound");}
        //lista de estudiantes matriculado
        var enrolledStudents = _context.Enrollments
            .Include(e => e.Student)
            .Where(e => e.IdCourse == courseId)
            .OrderBy(e => e.Status)
            .ThenBy(e => e.Student!.LastName)
            .Select( e => new EnrolledStudentDto
            {
                EnrollmentId = e.EnrollmentId,
                StudentId = e.StudentId!,
                StudentInitials = Utils.GetInitials(e.Student!.Name ?? "N", e.Student!.LastName ?? "N"),
                FullName = e.Student!.Name + " " + e.Student!.LastName,
                Email = e.Student!.Email!,
                Cellphone = e.Student!.Cellphone!,
                Sexo = e.Student!.Sexo ,
                Ethnic = e.Student!.Ethnic! ,
                Status = e.Status,
                EnrollmentDate = e.EnrollmentDate,
                WithdrawDate = e.WithdrawDate
            });
        //Cantidad de estudiantes del sexo Masculino
        int male = enrolledStudents.Count(m => m.Sexo == Sex.Masculino);
        //Cantidad de estudiantes del sexo Femenino
        int female = enrolledStudents.Count(f => f.Sexo == Sex.Femenino);
        // Etnia de los estudiantes matriculado
        var students = course.Enrollments.Select(e => e.Student).ToList();

        int totalStudents = course.Enrollments.Count;

        var etchnicityGroupRaw = enrolledStudents
            .GroupBy(s => s.Ethnic ).Select( g => new
            {
                Name = g.Key,
                Count = g.Count()
            }).ToList();
        var ethnicityStats = etchnicityGroupRaw
            .Select( item => new EthnicityStatDto
            {
                Name = item.Name.ToString(),
                Count = item.Count,
                Percentage = totalStudents > 0 ? ((decimal)item.Count / totalStudents) * 100 : 0,
                ColorClass = item.Name switch
                {
                    EthnicGroup.Miskito  => "bg-success",   // Verde
                    EthnicGroup.Creole   => "bg-info",      // Azul
                    EthnicGroup.Garifuna => "bg-warning",   // Amarillo
                    EthnicGroup.Mayangna => "bg-danger",    // Rojo
                    EthnicGroup.Mestizo  => "bg-secondary", // Gris
                    EthnicGroup.Rama     => "bg-primary",   // Azul oscuro
                    _ => "bg-light text-dark border"        // Defecto
                }
            }).ToList();
        // datos de asistencias por seccion
        var attendanceHitory = await _context.Attendances
            .Where(a => a.IdCourse == course.IdCourse)
            .OrderByDescending(a => a.Date)
            .Select( a=> new AttendanceHistoryDto
            {
                Id = a.AttendanceId,
                Date = a.Date,
                Topic = a.Topic ?? "Sin especificar",
                TotalStudents = a.AttendanceDetails.Count(),
                PresentCount = a.AttendanceDetails.Count(d => d.Status == "P"),
                AbsentCount = a.AttendanceDetails.Count(d => d.Status == "A"),
                LateCount = a.AttendanceDetails.Count(d => d.Status == "T"),
                JustifiedCount = a.AttendanceDetails.Count(d => d.Status == "J")
            }).ToListAsync();
        // ordena la asistencia de la primara a la ultima
        int totalSession = attendanceHitory.Count;
        for(int i = 0; i < totalSession; i++)
        {
            attendanceHitory[i].AttendancesNumber =  totalSession - i;
        }
        var attendances  = await _context.Attendances
            .Include(a => a.AttendanceDetails)
            .Where(a => a.IdCourse == course.IdCourse)
            .OrderBy(a => a.Date)
            .AsNoTracking()
            .ToListAsync();
        var statAttendance = new AttendaceStatsViewBox();
        foreach( var atted in attendances)
        {
            statAttendance.AttendaceDates.Add(atted.Date.ToString("dd/MM"));
            int presentCout = atted.AttendanceDetails
                .Count(d => d.Status == "P" || d.Status == "T");
            statAttendance.PresentPerSession.Add(presentCout);
            int absentCount = atted.AttendanceDetails
                .Count(d => d.Status == "A" || d.Status == "J" );
            statAttendance.AbsentsPerSession.Add(absentCount);
        }
        var allDetail = attendances.SelectMany(s => s.AttendanceDetails).ToList();

        statAttendance.TotalPresents = allDetail.Count(a => a.Status == "P");
        statAttendance.TotalPresentsMens = allDetail.Count(a => a.Status == "P" && a.Enrollment?.Student?.Sexo == Sex.Femenino);
        statAttendance.TotalAbsents = allDetail.Count(a => a.Status == "A");
        statAttendance.TotalJustified = allDetail.Count(a => a.Status == "J");
        statAttendance.TotalLates = allDetail.Count(a => a.Status == "T");
        //GradeBook
        var terms = await _context.AcademicTerms
            .Include(t=> t.Assignments)
                .ThenInclude(t => t.Grades)
            .Where(t => t.CourseId == course.IdCourse)
            .OrderBy(a => a.TermId)
            .AsNoTracking()
            .ToListAsync();
        
        var enrollmentGrade = await _context.Enrollments
            .Where(e => e.IdCourse == course.IdCourse)
            .Include(e => e.Student)
            .Include(e => e.Grades )
            .OrderBy(e => e.Student!.LastName)
            .Include(e => e.Course)
                .ThenInclude(s =>s!.Subject)
            .ToListAsync();

        var studentRows = enrollmentGrade.Select(e => CalculateStudentRow(e, course.AcademicTerms.ToList())).ToList();
        var gradeBook =new GradebookViewModel
        {
            CourseId = course.IdCourse,
            CourseName = course!.Subject!.SubjetName ?? "S/N", // Asumiendo que Course tiene propiedad Name
            
            // A. Mapear Encabezados (Columnas)
            Terms = terms.Select(t => new TermHeaderDto
            {
                TermId = t.TermId,
                Name = t.Name,
                Weight = t.WeightOnFinalGrade,
                Assignments = t.Assignments.OrderBy(e => e.IsExam ).ThenBy(e => e.DueDate).Select(a => new AssignmentHeaderDto
                {
                    AssignmentId = a.AssignmentId,
                    Title = a.Title,
                    MaxPoints = a.MaxPoints,
                    IsExam = a.IsExam
                }).ToList()
            }).ToList(),
            // B. Mapear Filas (Estudiantes)
            Students = studentRows
        };
        
        var viewModel = new CourseDetailsViewModel
        {
            CourseId = courseId,
            CourseName = subject!.SubjetName!,
            CareerName = subject!.Career!.Name,
            CourseCode = subject!.SubjectId!,
            CreditCourse = subject!.Credits!,
            AcademicYear = subject.AcademiYear,
            CourseTerm = course.AcademicTerms.Where(t => t.CourseId == courseId).Select(s => s.TermId).FirstOrDefault(),
            TeacherName = "Dicxie Danuard Madrigal",
            IsActive = course.isActive,
            ClassroomName = course.Classroom!.ClassroomName,
            TotalEnrolledStudents = enrolledStudents.Count(),
            MaxCapacity = course.Capacity,
            Year = course!.Year,
            EnrolledStudents = await enrolledStudents.ToListAsync(),
            attendanceHistories = attendanceHitory,
            Stats = statAttendance,
            TotalCourseHours = course.TotalHours,
            CompletedHours = attendances.Sum(a => a.TotalHours),
            MaleCount = male,
            FemaleCount = female,
            EthnicityStat = ethnicityStats,
            Gradebook = gradeBook,
            SyllabusItems = await _syllabusService.GetByCourseAsync(courseId),
            Shift = course.Shift,
            AssignmentLists = new AssignmentListViewModel
    {
        CourseId = course.IdCourse,
        CourseName = course?.Subject.SubjetName ?? "",
        Terms = terms.Select((t, index) => new TermItemListDto
        {
            TermId = t.TermId,
            Name = t.Name,
            Weight = t.WeightOnFinalGrade,
            IsActive = index == 0, // El primero estará abierto
            Assignments = t.Assignments.Select(a => new AssignmentItemDto
            {
                AssignmentId = a.AssignmentId,
                Title = a.Title,
                IsExam = a.IsExam,
                MaxPoints = a.MaxPoints,
                DueDate = a.DueDate,
                TotalStudents = totalStudents,
                GradedCount = a.Grades.Count(g => g?.Score != null) // Ajusta según tu lógica de nota
            }).ToList()
        }).ToList()
    }
        };
        return View(viewModel);
    }
    
    [HttpGet("/Course/{courseId}/Attendance")]
    public async Task<IActionResult> Imprint(string courseId)
    {
        if (!int.TryParse(courseId, out int parsedCourseId))
        {
            return BadRequest();
        }

        var course = await _context.Courses
            .Include(c => c.Classroom)
            .Include(c => c.Schedules)
                .ThenInclude(s => s.Teacher)
            .Include(c => c.Subject)
                .ThenInclude(s => s!.Career)
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.IdCourse == parsedCourseId);

        if (course == null || course.Subject == null)
        {
            return NotFound();
        }

        var teacher = course.Schedules
            .Select(s => s.Teacher)
            .FirstOrDefault(t => t != null);

        var header = new CourseAttendance
        {
            Career = course.Subject.Career?.Name ?? "N/D",
            Regimen = "Semestral",
            Modality = "Presencial",
            AcademicYear = course.Subject.AcademiYear,
            Year = course.Year,
            Semester = course.Subject.Semester,
            Shift = string.IsNullOrWhiteSpace(course.Shift) ? "N/D" : course.Shift,
            Section = course.Classroom?.ClassroomName ?? "N/D",
            Grade = "Pregrado",
            Campus = !string.IsNullOrWhiteSpace(course.Classroom?.Location)
                ? course.Classroom.Location
                : "URACCAN",
            TeacherName = teacher != null
                ? $"{teacher.FirstName} {teacher.LastName}".Trim()
                : "Docente asignado",
            CourseCode = course.Subject.SubjectId,
            CourseName = course.Subject.SubjetName
        };

        var body = await _context.Enrollments
            .Include(e => e.Student)
            .Where(e => e.IdCourse == course.IdCourse && e.Status == EnrollmentStatus.Active && e.Student != null)
            .OrderBy(e => e.Student!.LastName)
            .ThenBy(e => e.Student!.Name)
            .AsNoTracking()
            .Select(e => new StudentInfo
            {
                Code = e.StudentId!,
                FullName = $"{e.Student!.LastName}, {e.Student!.Name}".Trim(' ', ','),
                AttendanceStatus = "Presente",
                HoursAttended = 0,
                Note = ""
            }).ToListAsync();

        var logoPath = Path.Combine(_environment.WebRootPath ?? string.Empty, "img", "logo.png");
        var document = new DailyAttendanceSheetDocument(header, body, logoPath);
        byte[] file = document.GeneratePdf();
        return File(file, "application/pdf");
    }

    

    [HttpPost]
    public async Task<JsonResult> RegisterCourse([FromBody] CourseRegistrationDto model)
    {
        if(model == null) return Json(new {success = false, message ="Datos vacios backend"});
        if(!ModelState.IsValid)
        {
            return Json( new{success= false, message = "Modelo inválido"});
        }
        
        if(model.Schedules == null || !model.Schedules.Any())
            return Json( new{success= false, message = "Debe de asignar al menos una horario."});
        if(string.IsNullOrEmpty(model.ClassroomId)) return Json(new {success= false, message="Codigo de aula vacio"});
        Console.WriteLine($"el classroomId {model.ClassroomId}");
        using var transaction = _context.Database.BeginTransaction();
        try
        {
            var subject = await _context.Subjects.FindAsync(model.SubjectId);
            if(subject == null) throw new Exception("Asignatura no encontrada");
            var newCourse = new Course
            {
                SubjectId = model.SubjectId ,
                Semester = model.Semester,
                Year = model.Year,
                Shift = model.Shift,
                Credits = model.Credits,
                TotalHours = model.TotalHours,
                HoursPerWeek = model.HoursPerWeek,
                ClassroomId = model.ClassroomId ,
                Capacity = model.Capacity,
                StartDate = model.StartDate,
                EndDate = model.EndDate,
                isActive = model.IsActive
            };
            _context.Courses.Add(newCourse);
            await _context.SaveChangesAsync(); // Genera el CourseId
            if(model.Schedules != null && model.Schedules.Any())
            {
                // Registra el horarios
            foreach(var item in model.Schedules)
            {
                var schedule = new Schedule
                {
                    IdCourse = newCourse.IdCourse,
                    ClassroomId = model.ClassroomId,
                    DayOfWeek = item.DayOfWeek,
                    StartTime = item.StartTime,
                    EndTime = item.EndTime,
                    AcademicPeriodId = model.AcademicPeriodId,
                };
                _context.Schedules.Add(schedule);
            }
            await _context.SaveChangesAsync();
            }
            transaction.Commit();
            return Json(new {success = true, message = "Curso programado Con éxito"});
        }
        catch(Exception ex)
        {
            // Falla la transacción, deshacemos todo los cambios
            transaction.Rollback();
            return Json(new { success = false, message = "Error: " + ex.Message });
        }
    }
    [HttpPost]
    public async Task<JsonResult> Delete(string? StudentId, int IdCourse, int? EnrollmentId = null)
    {
        if (string.IsNullOrWhiteSpace(StudentId) && !EnrollmentId.HasValue)
            return Json(new { success = false, message = "Código incorrecto o vacío" });

        var studentEnrollment = await _context.Enrollments
            .FirstOrDefaultAsync(s => s.IdCourse == IdCourse &&
                (EnrollmentId.HasValue ? s.EnrollmentId == EnrollmentId.Value : s.StudentId == StudentId));

        if (studentEnrollment == null)
            return Json(new { success = false, message = "La matrícula no existe o ya fue eliminada" });

        try
        {
            _context.Enrollments.Remove(studentEnrollment);
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Se ha eliminado correctamente" });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    [HttpPost("/Course/UpdateEnrollment")]
    public async Task<JsonResult> UpdateEnrollment([FromBody] UpdateEnrollmentDto model)
    {
        if (!ModelState.IsValid)
        {
            return Json(new { success = false, message = "Datos de matrícula inválidos." });
        }

        var result = await _enrollmentService.UpdateEnrollmentAsync(model);
        return Json(new { success = result.Success, message = result.Message });
    }
    [HttpGet("/Course/{idcourse}/ActivityScore")]
    public async Task<IActionResult> ActivityScore(int idcourse)
    {
        if(idcourse == 0) { return View("CourseNotFound"); }    
        var course = await _context.Courses
        .FindAsync(idcourse);
        if(course == null) { return View("CourseNotFound"); }
        var viewModel = new CourseActivityDetailsViewModel
        {
            CourseId = course.IdCourse,
            CourseName = (await _context.Subjects.FindAsync(course.SubjectId))!.SubjetName!,
            ActivityID = idcourse,
            ActivityName = "Parcial 1",
            ActivityType = "Examen",
            ActivityDate = DateTime.Now,
            MaxScore = 100,
            StudentScore = 85.5
        };
        return View("ActivityScore", viewModel);
    }
    [HttpPost]
    public async Task<IActionResult> EnrollStudents([FromBody] EnrollmentBatchDto model)
    {
        if(model.Students ==null  || !model.Students.Any())
        {
            return Json(new { success = false, message = "no se proporcionaron estudiantes para matricular"});
        }
        var nuevos = new List<string>();
        var duplicados = new List<string>();
        foreach(var studentCode in model.Students)
        {
            bool isEnrrolled = await  _context.Enrollments
                .AnyAsync(e => e.IdCourse == model.CourseId && e.StudentId == studentCode);
            if(isEnrrolled)
            {
                duplicados.Add(studentCode);
                continue;
            }
            
            var enrollment = new Enrollment
                {
                    IdCourse = model.CourseId,
                    StudentId = studentCode,
                    EnrollmentDate = model.EnrollmentDate ?? DateTime.Now
                };
                _context.Enrollments.Add(enrollment);
                nuevos.Add(studentCode);
        }
        if(nuevos.Any())
        {
            await _context.SaveChangesAsync();
        }
        if(!nuevos.Any() && duplicados.Any())
        {
            return Json(new { success = false, allDuplicated = true,message = "Todos los estudiantes ya están matriculados", duplicados});
        }
        if(duplicados.Any())
        {
            return Json(new { success = true, 
            message = $"Se matricularon {nuevos.Count} estudiantes. Duplicados: {duplicados.Count}", duplicados});
        }
        
        return Json(new { success = true, message = "Estudiantes matriculados con éxito"});
    }
    [HttpGet]
    public async Task<IActionResult> EnrolledStudentsRows(int courseId)
{
    var course = await _context.Courses
            .Include( c => c.Subject)
            .Include(c => c.Classroom)
            .Include(c => c.Enrollments)
                .ThenInclude(st => st.Student)
                .FirstOrDefaultAsync( m=> m.IdCourse == courseId);
        if(course == null) {return View("CourseNotFound");}
        var subject = await _context.Subjects
            .FindAsync(course.SubjectId);
        ViewBag.CourseId = courseId;

        var enrolledStudents = _context.Enrollments
            .Include(e => e.Student)
            .Where(e => e.IdCourse == courseId)
            .OrderBy(e => e.Status)
            .ThenBy(e => e.Student!.LastName)
            .Select( e => new EnrolledStudentDto
            {
                EnrollmentId = e.EnrollmentId,
                StudentId = e.StudentId!,
                StudentInitials = Utils.GetInitials(e.Student!.Name ?? "N", e.Student!.LastName ?? "N"),
                FullName = e.Student!.Name + " " + e.Student!.LastName,
                Email = e.Student!.Email!,
                Cellphone = e.Student!.Cellphone!,
                Sexo = e.Student!.Sexo,
                Ethnic = e.Student!.Ethnic!,
                Status = e.Status,
                EnrollmentDate = e.EnrollmentDate,
                WithdrawDate = e.WithdrawDate
            });

        var viewModel = new CourseDetailsViewModel
        {
            CourseId = courseId,
            CourseName = subject!.SubjetName!,
            CourseCode = subject!.SubjectId!,
            CreditCourse = subject!.Credits!,
            AcademicYear = subject.AcademiYear,
            TeacherName = "Dicxie Danuard Madrigal",
            ClassroomName = course.Classroom!.ClassroomName,
            TotalEnrolledStudents = enrolledStudents.Count(),
            MaxCapacity = course.Capacity,
            Year = course!.Year,
            EnrolledStudents = await enrolledStudents.ToListAsync(),
            Shift =course.Shift
        };

    return PartialView("_EnrolledStudentRows", viewModel);
}
    [HttpPost]
    public async Task<IActionResult> SaveAttendance([FromBody] AttendanceRegisterDto model)
    {
        if (!ModelState.IsValid)
        {
            var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
            return Json(new { success = false, message = "Datos de asistencia inválidos: " + string.Join(", ", errors) });
        }
        try
        {
            // Validar que el curso exista
            var course = await _context.Courses.FindAsync(model.IdCourse);
            if (course == null)
            {
                return Json(new { success = false, message = "Curso no encontrado" });
            }
            // Validar que haya al menos un estudiante en la asistencia
            if (model.AttendanceDetail == null || !model.AttendanceDetail.Any())
            {
                return Json(new { success = false, message = "No se proporcionaron datos de asistencia de estudiantes" });
            }
            // Validar que las horas sean positivas
            if (model.Hours.TotalHours <= 0)
            {
                return Json(new { success = false, message = "Las horas de la sesión deben ser mayores que cero" });
            }
            // Crear el registro de asistencia
            var attendance = new Attendance
            {
                IdCourse = model.IdCourse,
                Date = model.Date,
                Topic = model.Topic,
                TotalHours = (decimal)model.Hours.TotalHours
            };
            // Agregar los detalles de asistencia de cada estudiante
            foreach (var detail in model.AttendanceDetail)
            {
                // Validar que el estudiante exista y esté matriculado en el curso
                var enrollmentExists = await _context.Enrollments.AnyAsync(s => s.EnrollmentId == detail.EnrollmentId);
                if (!enrollmentExists)
                {
                    return Json(new { success = false, message = $"Estudiante {detail.EnrollmentId} no encontrado" });
                }
                var isEnrolled = await _context.Enrollments.AnyAsync(e => e.IdCourse == model.IdCourse && e.EnrollmentId == detail.EnrollmentId);
                if (!isEnrolled)
                {
                    return Json(new { success = false, message = $"Estudiante {detail.EnrollmentId} no está matriculado en este curso" });}
                // Validar que el estado de asistencia sea válido
                if (!new[] { "P", "A", "T", "J" }.Contains(detail.Status))
                {
                    return Json(new { success = false, message = $"Estado de asistencia inválido: {detail.Status}" });
                }
                // Validar que las horas asistidas no excedan las horas totales de la sesión
                if (detail.HoursAttended > model.Hours.TotalHours)
                {
                    return Json(new { success = false, message = $"Horas asistidas no pueden exceder las horas totales de la sesión" });
                }
                var attendanceDetail = new AttendanceDetail
                {
                    EnrollmentId = detail.EnrollmentId,
                    Status = detail.Status,
                    HoursAttended = (decimal)detail.HoursAttended,
                    Observation = detail.Observation
                };
                attendance.AttendanceDetails.Add(attendanceDetail);
            }
            _context.Attendances.Add(attendance);
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Asistencia guardada correctamente" });
        }
        catch (Exception  ex) when(ex is DbUpdateException || ex is Exception)
        {
             // Verificamos si el mensaje de la excepción interna contiene el índice único
            if (ex.InnerException?.Message.Contains("uq_course_attendance_date") == true)
            {
                return Json(new {
                    success = false,
                    message = "Ya existe asistencia registrada para este curso en esa fecha."
                });
            }
            return Json(new { success = false, message = "Error al guardar la asistencia: " + ex.Message });
        }
    }
    [HttpGet]
    public async Task<JsonResult> CheckSessionExists(int courseId, DateOnly date)
    {
        // Verificamos si ya hay un registro de asistencia para ese curso en esa fecha exacta
        var exists = await _context.Attendances
            .AnyAsync(a => a.IdCourse == courseId && a.Date == date);

    return Json(new { exists });
    }
    /// <summary>
    /// Metodo que calcula el poncentaje de asistencias de la matricula basado en <b>horas asistencias</b> / <b>horas total de curso</b> 
    /// </summary>
    /// <param name="enrollmenId">Matricula</param>
    /// <returns> int: promedio de asistencia </returns>
    public async Task<int> AttendancePercetageAsync(int enrollmenId)
    {
        var enrollment = await _context.Enrollments
            .Include(e => e.Course)
            .FirstOrDefaultAsync( e => e.EnrollmentId == enrollmenId);
            if(enrollment == null) return 0;
            int courseId = enrollment.EnrollmentId;
            decimal totalCourseHours = await _context.Attendances
                .Where(a => a.IdCourse == courseId)
                .SumAsync( a => (decimal) a.TotalHours);
            if(totalCourseHours == 0) return 0;
            decimal attendanHours =  await _context.AttendancesDetails
                .Where( e =>
                    e.EnrollmentId == enrollmenId && (e.Status.Contains("P") || e.Status.Contains("T") ))
                    .SumAsync(d => d.HoursAttended);
            return (int) Math.Round((attendanHours * 100) /totalCourseHours);
    }
    
    // Lógica Central de Cálculo Matemático
    private  StudentRowDto CalculateStudentRow(Enrollment enrollment, List<AcademicTerm> terms)
    {
        var gradesDict = enrollment.Grades.ToDictionary(g => g.AssignmentId, g => g.Score ?? 0);
        double grandTotal = 0;
        int activeTermsCount = terms.Count; // Divisor para promedio simple

        foreach (var term in terms)
        {
            // Sumar tareas de este corte
            double termSum = term.Assignments
                .Where(a => gradesDict.ContainsKey(a.AssignmentId))
                .Sum(a => gradesDict[a.AssignmentId]);
            
            grandTotal += termSum;
        }

        // FÓRMULA: Promedio Simple de Cortes (Sumatoria / Cantidad)
        double finalGrade = activeTermsCount > 0 ? (grandTotal / activeTermsCount) : 0;

        return new  StudentRowDto
        {
            EnrollmentId = enrollment.EnrollmentId,
            StudentFullName = $"{enrollment!.Student!.LastName}, {enrollment.Student.Name}",
            StudentId = enrollment.Student.Id,
            StudentInitials = $"{enrollment?.Student?.Name?.FirstOrDefault()}{enrollment?.Student?.LastName?.FirstOrDefault()}",
            Grades = gradesDict,
            FinalGrade = Math.Round(finalGrade, 2) // Redondeo a 2 decimales
        };
    }
    [HttpGet("/Course/Period")]
    public async Task<IActionResult> AcademicPeriod()
    {
        var periods = await _context.AcademicPeriods.OrderBy(x=> x.StartPeriod).ToListAsync();
        return View("_AcademicPeriod", periods);
    }
    [HttpGet("/Course/Period/Edit/{id}")]
    public async Task<IActionResult>ActivePeriod(int id)
    {
        CourseService courseService = new CourseService(_context);
        await courseService.ActivePeriodAsync(id);
        return RedirectToAction("AcademicPeriod");
    }
    public async Task<IActionResult> ToggleCourseStatus(int idcourse)
    {
        // 1. Validar ID
        if (idcourse <= 0)
        {
            TempData["Error"] = "ID de curso no válido.";
            return RedirectToAction(nameof(Admin)); 
        }
        var course = await _context.Courses.FindAsync(idcourse);

        if (course == null)
        {
            TempData["Error"] = "El curso no fue encontrado.";
            return RedirectToAction(nameof(Admin));
        }
        course.isActive = !course.isActive;
        await _context.SaveChangesAsync();

        TempData["Success"] = course.isActive ? "Curso activado correctamente." : "Curso desactivado correctamente.";
        return RedirectToAction(nameof(Admin));
    }
    [HttpPost]
    public async Task<IActionResult> Create([Bind("Name,StartPeriod,EndPeriod")] AcademicPeriod academic)
    {
        if(ModelState.IsValid)
        {
            _context.AcademicPeriods.Add(academic);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Periodo Académico creado exitosamente";
            return RedirectToAction("AcademicPeriod");
        }
        TempData["Error"] = "Error al crear el periodo académico. Verifique los datos ingresados.";
        return RedirectToAction("AcademicPeriod");
    }
    [HttpGet]
    public async Task<IActionResult> GetAcademicPeriod(int id)
    {
        var period = await _context.AcademicPeriods.FindAsync(id);
        if(period == null)
        {
            return Json(new { success = false, message = "Periodo académico no encontrado" });
        }
        var hasSchedules = await _context.Schedules.AnyAsync(s => s.AcademicPeriodId == id);
        return Json(new { success = true, data = new {
            period.AcademicPeriodId,
            period.Name,
            StartPeriod = period.StartPeriod.ToString("yyyy-MM-dd"),
            EndPeriod = period.EndPeriod.ToString("yyyy-MM-dd"),
            HasSchedules = hasSchedules
        }});
    }
    [HttpPost("/Course/Period/Edit/{id}")]
    public async Task<IActionResult> EditAcademicPeriod([Bind("AcademicPeriodId,Name,StartPeriod,EndPeriod")] AcademicPeriod academic, int id)
    {
        if(ModelState.IsValid)
        {
            var existing = await _context.AcademicPeriods.FindAsync(academic.AcademicPeriodId);
            if(existing == null)
            {
                TempData["Error"] = "Periodo académico no encontrado.";
                return RedirectToAction("AcademicPeriod");
            }
            existing.Name = academic.Name;
            existing.StartPeriod = academic.StartPeriod;
            existing.EndPeriod = academic.EndPeriod;
            await _context.SaveChangesAsync();
            TempData["Success"] = "Periodo académico actualizado exitosamente.";
            return RedirectToAction("AcademicPeriod");
        }
        TempData["Error"] = "Error al actualizar el periodo académico. Verifique los datos ingresados.";
        return RedirectToAction("AcademicPeriod");
    }
    [HttpPost("/Course/Period/Delete/{id}")]
    public async Task<IActionResult> DeleteAcademicPeriod(int id)
    {
        var period = await _context.AcademicPeriods.FindAsync(id);
        if(period == null){
            TempData["Error"] = "Periodo académico no encontrado.";
            return RedirectToAction("AcademicPeriod");
        }
        bool hasSchedules = await _context.Schedules.AnyAsync(s => s.AcademicPeriodId == id);
        if(hasSchedules){
            TempData["Error"] = "No se puede eliminar el periodo académico porque tiene horarios asociados.";
            return RedirectToAction("AcademicPeriod");
        }
        try
        {
            _context.AcademicPeriods.Remove(period);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Periodo académico eliminado exitosamente.";
        }
        catch(Exception ex)
        {
            TempData["Error"] = "Error al eliminar el periodo académico: " + ex.Message;
            return RedirectToAction("AcademicPeriod");
        }
        return RedirectToAction("AcademicPeriod");
    }
    [HttpGet("/Course/Period/Active/{id}") ]
    public async Task<IActionResult> ActiveAcademicPeriod(int id)
    {
        var courseService = new CourseService(_context);
        await courseService.ArchivePeriodAsync(id);
        return RedirectToAction("AcademicPeriod");
    }
    [HttpGet]
    public async Task<IActionResult> GetEstadisticas(int courseId, int attendanceId)
    {
        var asistenciaInfo = await _context.Attendances
            
            .Where(a => a.AttendanceId == attendanceId && a.IdCourse == courseId)
            .Select(a => new {
                Career = a.Course!.Subject!.Career!.Name,
                Course = a.Course!.Subject!.SubjetName,
                Date = a.Date.ToString("dd/MM/yyyy"),
                TotalMen = a.AttendanceDetails.Count(d => d.Enrollment!.Student!.Sexo == Sex.Masculino && d.Status == "P"),
                TotalWomen = a.AttendanceDetails.Count(d => d.Enrollment!.Student!.Sexo == Sex.Femenino && d.Status == "P"),
                TotalAttendance = a.AttendanceDetails.Count(d => d.Status == "P")
            })
            .FirstOrDefaultAsync();

        if (asistenciaInfo == null)
        {
            return NotFound();
        }

        return Json(asistenciaInfo); // Retorna los datos que el fetch leerá de forma automática
    }
    [HttpGet("/Course/{courseid}/StudentProgress/{enrollment}")]
    public async Task<IActionResult> GetStudentProgress(int courseid, int enrollment)
    {
        try
        {
            if (enrollment <= 0 || courseid <= 0)
            {
                return Json(new { success = false, message = "Los parámetros de consulta no son válidos." });
            }

            var studentEnrollment = await _context.Enrollments
                .FirstOrDefaultAsync(e => e.EnrollmentId == enrollment && e.IdCourse == courseid);

            if (studentEnrollment == null)
            {
                return Json(new { success = false, message = "El estudiante no se encuentra matriculado." });
            }

            // 1. CÁLCULO DE ASISTENCIA
            decimal porcentajeAsistencia = 0;
            var detallesAsistencia = await _context.AttendancesDetails
                .Include(ad => ad.Attendance)
                .Where(ad => ad.EnrollmentId == enrollment && ad.Attendance!.IdCourse == courseid)
                .ToListAsync();

            if (detallesAsistencia.Any())
            {
                decimal totalHorasCurso = detallesAsistencia.Select(ad => ad.Attendance).Distinct().Sum(a => (decimal)a!.TotalHours);
                decimal totalHorasAsistidas = detallesAsistencia.Sum(ad => (decimal)ad.HoursAttended);
                if (totalHorasCurso > 0) porcentajeAsistencia = Math.Round((totalHorasAsistidas / totalHorasCurso) * 100, 2);
            }

            // Los rangos de fecha de cada corte permiten agrupar las sesiones de asistencia.
            var cortesAcademicos = await _context.AcademicTerms
                .Where(at => at.CourseId == courseid)
                .Include(at => at.Assignments)
                    .ThenInclude(a => a.Grades.Where(g => g.EnrollmentId == enrollment))
                .OrderBy(at => at.TermId)
                .ToListAsync();

            var attendanceSessions = detallesAsistencia
                .OrderByDescending(detail => detail.Attendance!.Date)
                .Select(detail =>
                {
                    var statusCode = (detail.Status ?? string.Empty).Trim().ToUpperInvariant();
                    var sessionDate = detail.Attendance!.Date;
                    var academicTerm = cortesAcademicos.FirstOrDefault(term =>
                        sessionDate >= DateOnly.FromDateTime(term.StartDate) &&
                        sessionDate <= DateOnly.FromDateTime(term.EndDate));
                    var (statusLabel, statusKey) = statusCode switch
                    {
                        "P" or "PRESENTE" or "PRESENT" => ("Presente", "present"),
                        "A" or "AUSENTE" or "ABSENT" => ("Ausente", "absent"),
                        "J" or "JUSTIFICADO" or "EXCUSED" => ("Justificada", "justified"),
                        "T" or "L" or "TARDANZA" or "LATE" => ("Tardanza", "late"),
                        _ => ("Ausente", "absent")
                    };

                    return new
                    {
                        date = sessionDate.ToString("dd/MM/yyyy"),
                        topic = detail.Attendance.Topic,
                        status = statusLabel,
                        statusKey,
                        termId = academicTerm?.TermId.ToString() ?? "none",
                        termName = academicTerm?.Name ?? "Sin parcial",
                        observation = string.IsNullOrWhiteSpace(detail.Observation) ? "Sin registro" : detail.Observation
                    };
                })
                .ToList();

            var attendanceSummary = new
            {
                totalSessions = attendanceSessions.Count,
                present = attendanceSessions.Count(session => session.statusKey == "present" || session.statusKey == "late"),
                absent = attendanceSessions.Count(session => session.statusKey == "absent"),
                justified = attendanceSessions.Count(session => session.statusKey == "justified"),
                late = attendanceSessions.Count(session => session.statusKey == "late")
            };

            var attendanceByTerm = attendanceSessions
                .GroupBy(session => new { session.termId, session.termName })
                .Select(group => new
                {
                    termId = group.Key.termId,
                    termName = group.Key.termName,
                    totalSessions = group.Count(),
                    present = group.Count(session => session.statusKey == "present" || session.statusKey == "late"),
                    absent = group.Count(session => session.statusKey == "absent"),
                    justified = group.Count(session => session.statusKey == "justified"),
                    percentage = group.Count() == 0 ? 0 : Math.Round((decimal)group.Count(session => session.statusKey == "present" || session.statusKey == "late") / group.Count() * 100, 2)
                })
                .ToList();

            // 2. RECUPERAR TODOS LOS CORTES DINÁMICOS
            // 3. PROCESAR CORTES EN UN CICLO DINÁMICO

            int cantidadCortes = cortesAcademicos.Count;

            var listaCortesProcesados = cortesAcademicos.Select((corte, index) => {

                // Separar tareas acumulativas y exámenes usando tu discriminador IsExam
                var trabajos = corte.Assignments.Where(a => !a.IsExam).Select(a => new {
                    descripcion = a.Title,
                    puntajeMax = a.MaxPoints,
                    notaObtenida = a.Grades.FirstOrDefault()?.Score ?? 0
                }).ToList();

                var examenObj = corte.Assignments.Where(a => a.IsExam).Select(a => new {
                    descripcion = a.Title,
                    puntajeMax = a.MaxPoints,
                    notaObtenida = a.Grades.FirstOrDefault()?.Score ?? 0
                }).FirstOrDefault();

                // Totales directos del corte
                double maxTrabajos = trabajos.Sum(t => t.puntajeMax);
                double notTrabajos = trabajos.Sum(t => t.notaObtenida);
                double maxExamen = examenObj?.puntajeMax ?? 0;
                double notExamen = examenObj?.notaObtenida ?? 0;
                double totalNotaCorte = notTrabajos + notExamen;
                double maxNotaCorte = maxTrabajos + maxExamen;

                return new
                {
                    termId = corte.TermId,
                    nombreCorte = corte.Name, // Ej: "I Corte Evaluativo"
                    pesoSobreNotaFinal = corte.WeightOnFinalGrade,
                    maxTrabajos = maxTrabajos,
                    notTrabajos = notTrabajos,
                    maxExamen = maxExamen,
                    notExamen = notExamen,
                    maxTotalCorte = maxNotaCorte,
                    notTotalCorte = totalNotaCorte,
                    trabajosDetalle = trabajos
                };
            }).ToList();

            var prom = listaCortesProcesados.Sum(a => a.notTotalCorte) / listaCortesProcesados.Count;
            // 4. RESPUESTA MAPEADA EN ARRAYS DINÁMICOS
            double notaFinalGlobal = 0;
            if(cantidadCortes > 0)
            {
                notaFinalGlobal = listaCortesProcesados.Sum(a => a.notTotalCorte) / listaCortesProcesados.Count;
            }
            var responseData = new
            {
                porcentajeAsistencia = porcentajeAsistencia,
                attendanceSummary,
                attendanceSessions,
                attendanceByTerm,
                notaFinal = notaFinalGlobal,
                cortes = listaCortesProcesados // Array dinámico de N cortes
            };

            return Json(new { success = true, data = responseData });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = "Error: " + ex.Message });
        }
    }
    [HttpGet("/Course/{courseid}/DownloadFullReportPDF")]
    public async Task<IActionResult> DownloadFullReportPDF(int courseid)
    {
        var terms = await _context.AcademicTerms
        .Include(t => t.Assignments)
            .ThenInclude(t => t.Grades)
        .Where(t => t.CourseId == courseid)
        .OrderBy(a => a.TermId)
        .AsNoTracking()
        .ToListAsync();
        var enrollmentGrade = await _context.Enrollments
        .Where(e => e.IdCourse == courseid)
        .Include(e => e.Student)
        .Include(e => e.Grades)
        .OrderBy(e => e.Student!.LastName)
        .ToListAsync();
        var studentRows = enrollmentGrade.Select(e => CalculateStudentRow(e, terms)).ToList();
        var gradeBook = new GradebookViewModel
        {
            CourseId = courseid,
            CourseName = _context.Courses.Where(x => x.IdCourse == courseid).Select(x => x.Subject!.SubjetName).FirstOrDefault() ?? "S/N",
            Terms = terms.Select(t => new TermHeaderDto
            {
                TermId = t.TermId,
                Name = t.Name,
                Weight = t.WeightOnFinalGrade,
                Assignments = t.Assignments.OrderBy(e => e.IsExam).ThenBy(e => e.DueDate).Select(a => new AssignmentHeaderDto
                {
                    AssignmentId = a.AssignmentId,
                    Title = a.Title,
                    MaxPoints = a.MaxPoints,
                    IsExam = a.IsExam
                }).ToList()
            }).ToList(),
            Students = studentRows
        };
        var programmaticProgressMap = new Dictionary<int, ProgrammaticProgressViewModel>();
        foreach (var term in terms)
        {
            var progress = await _progressService.GetTermProgressAsync(courseid, term.TermId);
            if (progress != null)
            {
                programmaticProgressMap.Add(term.TermId, progress);
            }
        }
        AttendanceReportModel attendanceReport = await _attendanceService.GetReportDataAsync(courseid);
        if (attendanceReport == null) return BadRequest();
        List<AttentionRecordRowViewModel> atenciones = await _context.AttentionRecords
        .Where(ar => ar.CourseId == courseid)
        .Select(ar => new AttentionRecordRowViewModel
        {
            DateStr = ar.Date.ToString("dd/MM/yyyy"),
            Observation = ar.Observation,
            Category = ar.Category.ToString(), // O mapeo amigable a español
            Priority = ar.Priority.ToString(),
            Status = ar.Status.ToString(),
            StudentNames = ar.Participants.Select(p => $"{p.Enrollment!.Student!.Name} {p.Enrollment.Student.LastName}" ).ToList()
        }).ToListAsync();
        var full = new FullAcademicReportViewModel
        {
            ProgrammaticProgress = programmaticProgressMap!,
            Attendance = attendanceReport,
            AttentionRecord = atenciones,
            GradeBook = gradeBook,
            Syllabus = await _syllabusService.GetByCourseAsync(courseid)
        };
        var document = new  FullAcademicReportDoc(full);
        byte[] pdfBytes = document.GeneratePdf();
        return File(pdfBytes, "application/pdf");
    }
    [HttpPost("Course/{courseid}/DownloadReportPDF")]
    public async Task<IActionResult> DownloadReport(int courseid, [FromBody] FullAcademicReportViewModel model) 
    {
        FullAcademicReportViewModel reportData = await _progressService.GetCourseAnaliticReport(courseid);
        if (reportData == null) return NotFound();
        if (string.IsNullOrEmpty(model.MarkdownContent)) return BadRequest();
        reportData.MarkdownContent = model.MarkdownContent;
        var document = new FullAcademicReportDoc(reportData);
        byte[] pdfBytes = document.GeneratePdf();
        return File(pdfBytes, "application/pdf");
    }
    [HttpPost("/Course/{courseid}/Chat")]
    public async Task AiChatSendMessage(int courseid, [FromBody] ChatRequestDto chatRequest)
    {
        if (chatRequest == null || string.IsNullOrWhiteSpace(chatRequest.Message))
        {
            return;
        }
        Response.Headers.Append("Content-Type", "text/event-stream");
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("Connection", "keep-alive");
        var bufferingFeature = HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpResponseBodyFeature>();
        if (bufferingFeature != null)
        {
            bufferingFeature.DisableBuffering();
        }

        var responseStream = Response.Body;
        try
        {
            // 2. Consumir el flujo asíncrono del servicio (codificado en Base64 para preservar espacios y saltos de línea Markdown)
            await foreach (var chunk in _chatAiService.ResponseStreamAsync(courseid, chatRequest))
            {
                string base64Chunk = Convert.ToBase64String(Encoding.UTF8.GetBytes(chunk));
                var bytes = Encoding.UTF8.GetBytes($"data: {base64Chunk}\n\n");
                await responseStream.WriteAsync(bytes);
                await responseStream.FlushAsync(); // Forzar el envío inmediato al cliente
            }
        }
        catch (Exception ex)
        {
            // Enviar evento de error al cliente en caso de fallo
            string base64Error = Convert.ToBase64String(Encoding.UTF8.GetBytes(ex.Message));
            var errorBytes = Encoding.UTF8.GetBytes($"event: error\ndata: {base64Error}\n\n");
            await responseStream.WriteAsync(errorBytes);
            await responseStream.FlushAsync();
        } 
    }
    [HttpPost("/Course/{courseid}/ClearChat")]
    public async Task<IActionResult> ClearChat(int courseid)
    {
        await _chatAiService.ClearChatSessionAsync(courseid);
        return Ok();
    }
    [HttpGet("/Course/{courseid}/ChatHistory")]
    public async Task<IActionResult> GetChatHistory(int courseid)
    {
        var session = await _chatAiService.GetChatsSessionAsync(courseid);
        if (session == null || session.Messages == null)
        {
            return Json(new List<object>());
        }
        var messages = session.Messages
            .OrderBy(m => m.Timestamp)
            .Select(m => new {
                role = m.Role,
                content = m.Content,
                mode = m.Mode,
                timestamp = m.Timestamp
            })
            .ToList();
        return Json(messages);
    }


}

