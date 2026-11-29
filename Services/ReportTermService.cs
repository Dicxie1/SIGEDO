using Asistencia.Data;
using Asistencia.Documents.Attendance.Models;
using Asistencia.Documents.FullReport.Models;
using Asistencia.Models;
using Asistencia.Models.DTOs;
using Asistencia.Models.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Reflection.Metadata.Ecma335;
using System.Text;

namespace Asistencia.Services;

public class ReportTermService
{
    private readonly ApplicationDbContext _context;
    private readonly AttendanceService _attendanceService;
    private readonly ILogger<ReportTermService> _logger;

    public ReportTermService(
        ApplicationDbContext context,
        AttendanceService attendanceService,
        ILogger<ReportTermService> logger)
    {
        _context = context;
        _attendanceService = attendanceService;
        _logger = logger;
    }

    public async Task<ProgrammaticProgressViewModel> GetTermProgressAsync(int courseId, int termId)
    {
        // =========================================================================
        // PASO 1: OBTENCIÓN DE DATOS
        // =========================================================================

        // A. Obtener el Corte (Necesitamos Fechas, Tareas y Avance guardado)
        var term = await _context.AcademicTerms
            .Include(t => t.Course)
                .ThenInclude(c => c!.Subject)
                .ThenInclude(s => s!.Career)
            .Include(t => t.Assignments)
            .Include(t => t.ProgrammaticProgress)
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.TermId == termId && t.CourseId == courseId);

        if (term == null) return null!;

        // B. Obtener TODAS las matrículas del curso (excluyendo canceladas)
        var allEnrollments = await _context.Enrollments
            .AsNoTracking()
            .Where(e => e.IdCourse == courseId && e.Status != EnrollmentStatus.Cancelled && e.Student != null)
            .Include(e => e.Student)
            .Include(e => e.Grades)
            .ToListAsync();

        // =========================================================================
        // PASO 2: CLASIFICACIÓN DE MATRÍCULA INICIAL Y FINAL DEL CORTE
        // =========================================================================
        bool hasTermStart = term.StartDate != default;
        bool hasTermEnd = term.EndDate != default;

        // A. MATRÍCULA INICIAL
        // Estudiantes inscritos antes o hasta el cierre del corte y que no se habían retirado antes del inicio.
        var initialGroup = allEnrollments.Where(e =>
            (!hasTermEnd || e.EnrollmentDate.Date <= term.EndDate.Date) &&
            (e.WithdrawDate == null || !hasTermStart || e.WithdrawDate.Value.Date >= term.StartDate.Date)
        ).ToList();

        // B. MATRÍCULA FINAL (Universo Activo al cierre del corte)
        // Estudiantes que llegaron activos al cierre o cuyo retiro fue posterior al fin del corte.
        var finalGroup = initialGroup.Where(e =>
            e.WithdrawDate.HasValue
                ? (!hasTermEnd || e.WithdrawDate.Value.Date > term.EndDate.Date)
                : (e.Status != EnrollmentStatus.Withdrawn && e.Status != EnrollmentStatus.Abandoned)
        ).ToList();


        // =========================================================================
        // PASO 3: CLASIFICACIÓN ACADÉMICA
        // =========================================================================

        // Identificar IDs de tareas que son EXÁMENES en este corte
        var examAssignmentIds = term.Assignments
            .Where(a => a.IsExam)
            .Select(a => a.AssignmentId)
            .ToList();

        var approvedList = new List<Student>();
        var failedList = new List<Student>();
        var notExaminedList = new List<Student>();

        foreach (var enrollment in finalGroup)
        {
            // A. Detección de "No Examinado"
            // Si el corte tiene exámenes, verificamos si el alumno tiene nota numérica registrada en ellos.
            bool isExamined = true;

            if (examAssignmentIds.Any())
            {
                bool hasExamGrade = enrollment.Grades
                    .Any(g => examAssignmentIds.Contains(g.AssignmentId) && g.Score.HasValue);

                if (!hasExamGrade) isExamined = false;
            }

            // B. Clasificación
            if (!isExamined)
            {
                notExaminedList.Add(enrollment.Student!);
            }
            else
            {
                // Calcular Sumatoria de Puntos SOLO de este corte
                double termSum = 0;

                foreach (var assignment in term.Assignments)
                {
                    var grade = enrollment.Grades
                        .FirstOrDefault(g => g.AssignmentId == assignment.AssignmentId);

                    if (grade != null) termSum += grade.Score ?? 0;
                }

                // Umbral de Aprobación (60 Puntos)
                if (termSum >= 60)
                    approvedList.Add(enrollment.Student!);
                else
                    failedList.Add(enrollment.Student!);
            }
        }
        // =========================================================================
        // PASO 4: LLENADO DEL VIEWMODEL
        // =========================================================================

        var saved = term.ProgrammaticProgress;
        var model = new ProgrammaticProgressViewModel
        {
            CourseId = courseId,
            CourseName = term.Course?.Subject?.SubjetName ?? "Curso Desconocido",
            CarrerName = term.Course?.Subject?.Career?.Name ?? "Desconocido",
            semester = term.Course?.Semester ?? string.Empty,
            AcademicYear = GetAcademicYear(term.Course?.Semester ?? string.Empty),
            Shift = term.Course?.Shift ?? string.Empty,
            TermName = term.Name,
            TermId = termId,
            HasSavedReport = saved != null,
            OverallProgress = saved?.OverallProgress ?? 0,
            TheoreticalHours = saved?.TheoreticalHours ?? 0,
            PracticalHours = saved?.PracticalHours ?? 0,
            DevelopedContents = saved?.DevelopedContents,
            Achievements = saved?.Achievements,
            Limitations = saved?.Weaknesses,
            Suggestions = saved?.Recommendations,
            MethodologicalAdjustments = saved?.TeacherObservations,
            Status = saved?.Status ?? ProgressStatus.Draft
        };

        // 1. Matrícula Inicial
        model.Initial.Male = initialGroup.Count(e => e.Student.Sexo == Sex.Masculino);
        model.Initial.Female = initialGroup.Count(e => e.Student.Sexo == Sex.Femenino);
        // El .Total se calcula solo en la clase CountStat

        // 2. Matrícula Final
        model.Final.Male = finalGroup.Count(e => e.Student.Sexo == Sex.Masculino);
        model.Final.Female = finalGroup.Count(e => e.Student.Sexo == Sex.Femenino);

        // 3. No Examinados (Solo Cantidad)
        model.NotExamined.Male = notExaminedList.Count(s => s.Sexo == Sex.Masculino);
        model.NotExamined.Female = notExaminedList.Count(s => s.Sexo == Sex.Femenino);

        // 4. Aprobados (Cantidad y %)
        model.Approved.Male = approvedList.Count(s => s.Sexo == Sex.Masculino);
        model.Approved.Female = approvedList.Count(s => s.Sexo == Sex.Femenino);

        model.ApprovedPct.Male = CalculatePercentage(model.Approved.Male, model.Final.Male);
        model.ApprovedPct.Female = CalculatePercentage(model.Approved.Female, model.Final.Female);
        model.ApprovedPct.Total = CalculatePercentage(model.Approved.Total, model.Final.Total);

        // 5. Reprobados (Cantidad y %)
        model.Failed.Male = failedList.Count(s => s.Sexo == Sex.Masculino);
        model.Failed.Female = failedList.Count(s => s.Sexo == Sex.Femenino);

        model.FailedPct.Male = CalculatePercentage(model.Failed.Male, model.Final.Male);
        model.FailedPct.Female = CalculatePercentage(model.Failed.Female, model.Final.Female);
        model.FailedPct.Total = CalculatePercentage(model.Failed.Total, model.Final.Total);

        return model;
    }

    // Helper para calcular Hombres/Mujeres/Porcentajes
    // =========================================================================
    // HELPER: CÁLCULO DE PORCENTAJES SEGURO
    // =========================================================================
    private double CalculatePercentage(int part, int totalUniverse)
    {
        if (totalUniverse == 0) return 0;
        return Math.Round(((double)part / totalUniverse) * 100, 2);
    }
    private string GetAcademicYear(string semester) => semester switch
    {
        "I" or "II" => "Primer Año",
        "III" or "IV" => "Segundo Año",
        "V" or "VI" => "Tercer Año",
        "VII" or "VIII" => "Cuarto Año",
        "IX" or "X" => "Quinto Año",
        "XI" or "XII" => "Sexto Año",
        _ => "Desconocido"
    };
    public async Task<FullAcademicReportViewModel> GetCourseAnaliticReport(int courseId)
    {
        var terms = await _context.AcademicTerms
        .Include(t => t.Assignments)
            .ThenInclude(t => t.Grades)
        .Where(t => t.CourseId == courseId)
        .OrderBy(a => a.TermId)
        .AsNoTracking()
        .ToListAsync();
        var enrollmentGrade = await _context.Enrollments
        .Where(e => e.IdCourse == courseId)
        .Include(e => e.Student)
        .Include(e => e.Grades)
        .OrderBy(e => e.Student!.LastName)
        .ToListAsync();
        var studentRows = enrollmentGrade.Select(e => CalculateStudentRow(e, terms)).ToList();
        var gradeBook = new GradebookViewModel
        {
            CourseId = courseId,
            CourseName = _context.Courses.Where(x => x.IdCourse == courseId).Select(x => x.Subject!.SubjetName).FirstOrDefault() ?? "S/N",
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
            var progress = await GetTermProgressAsync(courseId, term.TermId);
            if (progress != null)
            {
                programmaticProgressMap.Add(term.TermId, progress);
            }
        }
        AttendanceReportModel attendanceReport = await _attendanceService.GetReportDataAsync(courseId);
        if (attendanceReport == null) throw new Exception("Asistencia vacio");
        List<AttentionRecordRowViewModel> atenciones = await _context.AttentionRecords
        .Where(ar => ar.CourseId == courseId)
        .Select(ar => new AttentionRecordRowViewModel
        {
            DateStr = ar.Date.ToString("dd/MM/yyyy"),
            Observation = ar.Observation,
            Category = ar.Category.ToString(), // O mapeo amigable a español
            Priority = ar.Priority.ToString(),
            Status = ar.Status.ToString(),
            StudentNames = ar.Participants.Select(p => $"{p.Enrollment!.Student!.Name} {p.Enrollment.Student.LastName}").ToList()
        }).ToListAsync();
        var full = new FullAcademicReportViewModel
        {
            ProgrammaticProgress = programmaticProgressMap!,
            Attendance = attendanceReport,
            AttentionRecord = atenciones,
            GradeBook = gradeBook,
            Syllabus = await _context.SyllabusItems.Where(c => c.CourseId == courseId).AsNoTracking().ToListAsync()
        };
        return full;
    }
    private StudentRowDto CalculateStudentRow(Enrollment enrollment, List<AcademicTerm> terms)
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

        return new StudentRowDto
        {
            EnrollmentId = enrollment.EnrollmentId,
            StudentFullName = $"{enrollment!.Student!.LastName}, {enrollment.Student.Name}",
            StudentId = enrollment.Student.Id,
            StudentInitials = $"{enrollment?.Student?.Name?.FirstOrDefault()}{enrollment?.Student?.LastName?.FirstOrDefault()}",
            Grades = gradesDict,
            FinalGrade = Math.Round(finalGrade, 2) // Redondeo a 2 decimales
        };
    }
    public async Task<GradebookViewModel> GetGradebookAsync(int courseid)
    {
        var course = await _context.Courses
            .Include(c => c.Subject)
            .Where(c => c.IdCourse == courseid)
            .AsNoTracking()
            .FirstOrDefaultAsync();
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
        var gradebook = new GradebookViewModel
        {
            CourseId = course?.IdCourse ?? 0,
            CourseName = course?.Subject?.SubjetName ?? "N/A",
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
                }).ToList(),
            }).ToList(),
            Students = studentRows
        };
        return gradebook;
    }
    public async Task<List<BestAssignmentDto>> GetTopAssignmentByCourseAsync(
        int courseId,
        int top = 5,
        bool includeExams = true,
        double passingPercentageThreshold = 60.0)
    {
        var query = _context.Assignments
            .AsNoTracking()
            .Where(a => a.AcademicTerm!.CourseId == courseId);
        if (!includeExams)
        {
            query = query.Where(q => !q.IsExam);
        }
        return await GetTopAssigmentsInternalAsync(query, top, passingPercentageThreshold);
    }
    public async Task<List<BestAssignmentDto>> GetTopAssignmentsByTermAsync(
        int termId,
        int top = 3,
        double passngPercentageThreshold = 60.0)
    {
        var query = _context.Assignments
            .AsNoTracking()
            .Where(a => a.TermId == termId);
        return await GetTopAssigmentsInternalAsync(query, top, passngPercentageThreshold);
    }
    private async Task<List<BestAssignmentDto>> GetTopAssigmentsInternalAsync(
        IQueryable<Models.Assignment> query,
        int top,
        double passingPercentageThreshold)
    {
        var rawData = await query
            .Where(a => a.Grades.Any(g => g.Score.HasValue))
            .Select(a => new
            {
                Assigment = a,
                TermName = a.AcademicTerm != null ? a.AcademicTerm.Name : string.Empty,
                Scores = a.Grades
                    .Where(g => g.Score.HasValue)
                    .Select(g => g.Score!.Value)
                    .ToList()
            }).ToListAsync();
        var results = rawData
            .Select(a =>
            {
                int totalGrades = a.Scores.Count;
                double maxPoints = a.Assigment.MaxPoints;
                double avgScore = totalGrades > 0 ? a.Scores.Average() : 0;
                int approvedCount = maxPoints > 0
                    ? a.Scores.Count(s => ((s / maxPoints) * 100.0) >= passingPercentageThreshold)
                    : 0;
                return new BestAssignmentDto
                {
                    AssignmentId = a.Assigment.AssignmentId,
                    Title = a.Assigment.Title,
                    Description = a.Assigment.Description,
                    IsExam = a.Assigment.IsExam,
                    MaxPoints = maxPoints,
                    TermName = a.TermName,
                    TotalSubmissions = totalGrades,

                    AverageScore = Math.Round(avgScore, 2),

                    AveragePercentage = maxPoints > 0
                    ? Math.Round((avgScore / maxPoints) * 100.0, 2)
                    : 0,

                    HighestScore = totalGrades > 0 ? a.Scores.Max() : 0,
                    LowestScore = totalGrades > 0 ? a.Scores.Min() : 0,

                    ApprovedStudents = approvedCount,

                    ApprovalRate = totalGrades > 0
                    ? Math.Round(((double)approvedCount / totalGrades) * 100.0, 2)
                    : 0
                };
            })
            .OrderByDescending(dto => dto.AveragePercentage)
            .ThenByDescending(dto => dto.ApprovalRate)
            .Take(top)
            .ToList();
        return results;
    }
    public async Task<TermAverageSummaryDto?> GetTermAverageSummaryAsync(int termId)
    {
        var termData = await _context.AcademicTerms
            .AsNoTracking()
            .Where(t => t.TermId == termId)
            .Select(t => new
            {
                t.TermId,
                t.Name,
                t.AccumulatedWeight,
                t.ExamWeight,
                Assignment = t.Assignments.Select(a => new
                {
                    a.AssignmentId,
                    a.IsExam,
                    a.MaxPoints,
                    Scores = a.Grades
                        .Where(g => g.Score.HasValue)
                        .Select(g => g.Score!.Value)
                        .ToList()
                }).ToList()
            }).FirstOrDefaultAsync();
        if (termData == null || !termData.Assignment.Any()) return null;
        var accumulatedAssignments = termData.Assignment.Where(a => !a.IsExam && a.MaxPoints > 0).ToList();
        var examAssignments = termData.Assignment.Where(a => a.IsExam && a.MaxPoints > 0).ToList();
        double accumulatedAvgPct = 0;
        if (accumulatedAssignments.Any())
        {
            var validTaskPercentages = accumulatedAssignments
                .Where(a => a.Scores.Any())
                .Select(a => (a.Scores.Average() / a.MaxPoints) * 100.0);

            if (validTaskPercentages.Any())
                accumulatedAvgPct = validTaskPercentages.Average();
        }
        double examAvgPct = 0;
        if (examAssignments.Any())
        {
            var validExamPercentages = examAssignments
                .Where(a => a.Scores.Any())
                .Select(a => (a.Scores.Average() / a.MaxPoints) * 100.0);

            if (validExamPercentages.Any())
                examAvgPct = validExamPercentages.Average();
        }
        double weightAccumulatedNorm = termData.AccumulatedWeight / 100.0;
        double weightExamNorm = termData.ExamWeight / 100.0;
        double overallTermAverage = (accumulatedAvgPct * weightAccumulatedNorm) + (examAvgPct * weightExamNorm);
        return new TermAverageSummaryDto
        {
            TermId = termData.TermId,
            TermName = termData.Name,
            AccumulatedPerformancePercentage = Math.Round(accumulatedAvgPct, 2),
            ExamPerformancePercentage = Math.Round(examAvgPct, 2),
            OverallTermAveragePercentage = Math.Round(overallTermAverage, 2)
        };
    }
    public async Task<TermFailedReportDto> GetFailedStudentByTermAsync(int termId, double passingGrade = 60.0)
    {
        var termData = await _context.AcademicTerms
            .AsNoTracking()
            .Where(t => t.TermId == termId)
            .Select(t => new
            {
                t.TermId,
                t.Name,
                t.AccumulatedWeight,
                t.ExamWeight,
                Assigments = t.Assignments.Select(a => new
                {
                    a.AssignmentId,
                    a.IsExam,
                    a.MaxPoints,
                    Grades = a.Grades.Select(g => new
                    {
                        g.EnrollmentId,
                        StudentName = g.Enrollment != null ? $"{g.Enrollment.Student.Name} {g.Enrollment.Student.LastName}" : "Estudiante",
                        g.Score
                    }).ToList()
                }).ToList()
            }).FirstOrDefaultAsync();
        if (termData == null) return null;
        var allStudentIds = termData.Assigments
            .SelectMany(a => a.Grades)
            .Select(g => new { g.EnrollmentId, g.StudentName })
            .DistinctBy(s => s.EnrollmentId)
            .ToList();
        var failedList = new List<FailedStudentDto>();
        double weightAccumulated = termData.AccumulatedWeight;
        double weightExam = termData.ExamWeight;
        foreach (var student in allStudentIds)
        {
            double studentAccumulatedPoints = 0;
            double studentExamPoints = 0;
            int missingCount = 0;
            var accumulatedTasks = termData.Assigments.Where(a => !a.IsExam && a.MaxPoints > 0).ToList();
            if (accumulatedTasks.Any())
            {
                double taskPercentagesSum = 0;
                int tasksEvaluated = 0;
                foreach (var task in accumulatedTasks)
                {
                    var grade = task.Grades.FirstOrDefault(g => g.EnrollmentId == student.EnrollmentId);
                    if (grade?.Score != null)
                    {
                        taskPercentagesSum += (grade.Score.Value / task.MaxPoints);
                        tasksEvaluated++;
                    }
                    else
                    {
                        missingCount++;
                    }
                }
                if (tasksEvaluated > 0)
                {
                    // Promedio % de tareas entregadas escalado al peso del acumulado
                    double avgTaskPct = taskPercentagesSum / accumulatedTasks.Count;
                    studentAccumulatedPoints = avgTaskPct * weightAccumulated;
                }
            }
            var examTasks = termData.Assigments.Where(a => a.IsExam && a.MaxPoints > 0).ToList();
            if (examTasks.Any())
            {
                var exam = examTasks.First(); // Asumiendo 1 examen por corte
                var examGrade = exam.Grades.FirstOrDefault(g => g.EnrollmentId == student.EnrollmentId);

                if (examGrade?.Score != null)
                {
                    double examPct = examGrade.Score.Value / exam.MaxPoints;
                    studentExamPoints = examPct * weightExam;
                }
                else
                {
                    missingCount++;
                }
            }
            double finalScore = Math.Round(studentAccumulatedPoints + studentExamPoints, 2);

            // Si no alcanza la nota de aprobación, lo agregamos a la lista
            if (finalScore < passingGrade)
            {
                failedList.Add(new FailedStudentDto
                {
                    StudentId = student.EnrollmentId,
                    StudentName = student.StudentName,
                    AccumulatedScore = Math.Round(studentAccumulatedPoints, 2),
                    ExamScore = Math.Round(studentExamPoints, 2),
                    FinalTermScore = finalScore,
                    MissingAssignmentsCount = missingCount
                });
            }
        }
        return new TermFailedReportDto
        {
            TermId = termData.TermId,
            TermName = termData.Name,
            PassingGrade = passingGrade,
            TotalEvaluated = allStudentIds.Count,
            FailedStudents = failedList.OrderBy(f => f.FinalTermScore).ToList()
        };
    }
    public async Task<TermUnexaminedReportDto> GetUnexaminedStudentsByTermAsync(int termId)
    {
        try
        {
            var termData = await _context.AcademicTerms
            .AsNoTracking()
            .Where(t => t.TermId == termId)
            .Select(t => new
            {
                t.TermId,
                t.Name,
                t.AccumulatedWeight,
                Exam = t.Assignments
                    .Where(a => a.IsExam)
                    .Select(a => new
                    {
                        a.AssignmentId,
                        a.Title,
                        a.MaxPoints,
                        ExamineStudentIds = a.Grades
                            .Where(g => g.Score.HasValue)
                            .Select(g => g.Enrollment!.StudentId)
                            .ToList()
                    }).FirstOrDefault(),
                AccumulatedTask = t.Assignments
                    .Where(a => !a.IsExam && a.MaxPoints > 0)
                    .Select(a => new
                    {
                        a.AssignmentId,
                        a.MaxPoints,
                        Grades = a.Grades.Select(g => new { g.Enrollment!.StudentId, g.Score }).ToList()
                    }).ToList(),
                CourseStudents = t.Course != null
                        ? t.Course.Enrollments.Select(e => new
                        {
                            e.EnrollmentId,
                            StudenCode = e.StudentId,
                            FullName = $"{e.Student!.Name} {e.Student.LastName}"
                        }).Distinct().ToList()
                        : t.Assignments.SelectMany(a => a.Grades)
                            .Select(g => new
                            {
                                g.EnrollmentId,
                                StudenCode = g.Enrollment!.StudentId ?? "N/A",
                                FullName = $"{g.Enrollment!.Student!.Name ?? "N/N"} {g.Enrollment.Student.LastName}"
                            }).Distinct().ToList()
            }).FirstOrDefaultAsync();
            if (termData == null)
            {
                return new TermUnexaminedReportDto
                {
                    TermId = termId,
                    Status = TermUnexaminedReportStatus.TermNotFound
                };
            }

            var allStudents = termData.CourseStudents
                .DistinctBy(s => s.StudenCode)
                .ToList();

            if (termData.Exam == null)
            {
                return new TermUnexaminedReportDto
                {
                    TermId = termData.TermId,
                    TermName = termData.Name,
                    TotalGroupStudents = allStudents.Count,
                    Status = TermUnexaminedReportStatus.ExamNotConfigured
                };
            }

            var examinedIds = termData.Exam.ExamineStudentIds.ToHashSet();
            var unexaminedList = new List<UnexaminedStudentDto>();
            foreach (var student in allStudents)
            {
                if (!examinedIds.Contains(student.StudenCode))
                {
                    double pointsEarned = 0;
                    int completedCount = 0;
                    foreach (var task in termData.AccumulatedTask)
                    {
                        var grade = task.Grades.FirstOrDefault(g => g.StudentId == student.StudenCode);
                        if (grade?.Score != null)
                        {
                            pointsEarned += grade.Score.Value;
                            completedCount++;
                        }
                    }
                    unexaminedList.Add(new UnexaminedStudentDto
                    {
                        StudentId = student.StudenCode,
                        Code = student.EnrollmentId,
                        StudentName = student.FullName,
                        AccumulatedPointsEarned = Math.Round(pointsEarned, 2),
                        CompletedAssignmentsCount = completedCount
                    });
                }
            }
            return new TermUnexaminedReportDto
            {
                TermId = termData.TermId,
                TermName = termData.Name,
                ExamTitle = termData.Exam.Title,
                ExamMaxPoints = termData.Exam.MaxPoints,
                TotalGroupStudents = allStudents.Count,
                UnexaminedStudents = unexaminedList.OrderBy(u => u.StudentName).ToList()
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve students without an exam grade for term {TermId}.", termId);
            return new TermUnexaminedReportDto
            {
                TermId = termId,
                Status = TermUnexaminedReportStatus.DataUnavailable
            };
        }
    }
    public async Task<List<LowestAssignmentDto>> GetLowesAssigmentsByTermAsybc( 
        int termId,
        int top, 
        double passingPercentageThreshold = 60.0)
    {
        var rawAssigments = await _context.Assignments
            .AsNoTracking()
            .Where(a => a.TermId == termId)
            .Select(a => new
            {
                a.AssignmentId,
                a.Title,
                a.AcademicTerm!.Name,
                a.Description,
                a.IsExam,
                a.MaxPoints,
                Scores = a.Grades
                    .Where(g => g.Score.HasValue)
                    .Select(g => g.Score!.Value)
                    .ToList()
            })
            .Where(a => a.Scores.Any())
            .ToListAsync();
        var results = rawAssigments
            .Select(x =>
            {
                int totalGrades = x.Scores.Count;
                double maxPoints = x.MaxPoints;
                double avgScore = totalGrades > 0 ? x.Scores.Average() : 0;
                // Porcentaje de rendimiento general de la tarea
                double avgPercentage = maxPoints > 0 ? (avgScore / maxPoints) * 100.0 : 0;

                // Cantidad de estudiantes que aprobaron esta tarea individual
                int approvedCount = maxPoints > 0
                    ? x.Scores.Count(s => ((s / maxPoints) * 100.0) >= passingPercentageThreshold)
                    : 0;

                double approvalRate = totalGrades > 0
                    ? ((double)approvedCount / totalGrades) * 100.0
                    : 0;
                return new LowestAssignmentDto
                {
                    AssignmentId = x.AssignmentId,
                    Title = x.Title,
                    Description = x.Description ?? string.Empty,
                    IsExam = x.IsExam,
                    MaxPoints = maxPoints,
                    TotalSubmissions = totalGrades,
                    AverageScore = Math.Round(avgScore, 2),
                    AveragePercentage = Math.Round(avgPercentage, 2),
                    ApprovedStudents = approvedCount,
                    ApprovalRate = Math.Round(approvalRate, 2)
                };
            })
            .OrderBy(dto => dto.AveragePercentage)
            .ThenBy(dto => dto.ApprovalRate)
            .Take(top)
            .ToList();
        return results;
    }
    public async Task<List<SyllabusItem>> GetSyllabusByCourseAndTermAsync(int courseId, int termId)
    {
        var term = await _context.AcademicTerms
            .Where(t => t.TermId == termId).FirstOrDefaultAsync();
        var listContent = await _context.SyllabusItems
            .Where(s => s.CourseId == courseId && s.Date < term!.EndDate).ToListAsync();
        return listContent;
    }
    /// <summary>
    /// Calcula el Porcentaje de Estudiantes Reprobados en el corte
    /// </summary>
    public async Task<double> GetFailedPercentageByTermAsync(int termId, double passingGrade = 60.0)
    {
        var termData = await _context.AcademicTerms
                .AsNoTracking()
                .Where(t => t.TermId == termId)
                .Select(t => new
                {
                    t.AccumulatedWeight,
                    t.ExamWeight,
                    Assignments = t.Assignments.Select(a => new
                    {
                        a.IsExam,
                        a.MaxPoints,
                        Grades = a.Grades.Select(g => new { g.EnrollmentId, g.Score }).ToList()
                    }).ToList()
                })
                .FirstOrDefaultAsync();
        if (termData == null) return 0.0;
        var studentIds = termData.Assignments
            .SelectMany(a => a.Grades)
            .Select(g => g.EnrollmentId)
            .Distinct()
            .ToList();
        if (!studentIds.Any()) return 0.0;
        int failedCount = 0;
        double wAccumulated = termData.AccumulatedWeight;
        double wExam = termData.ExamWeight;
        foreach (var studentId in studentIds)
        {
            double studentAccumulatedPoints = 0;
            double studentExamPoints = 0;

            // Promedio acumulado
            var accTasks = termData.Assignments.Where(a => !a.IsExam && a.MaxPoints > 0).ToList();
            if (accTasks.Any())
            {
                double taskPercentagesSum = 0;
                int tasksEvaluated = 0;
                foreach (var task in accTasks)
                {
                    var grade = task.Grades.FirstOrDefault(g => g.EnrollmentId == studentId);
                    if (grade?.Score != null)
                    {
                        taskPercentagesSum += (grade.Score.Value / task.MaxPoints);
                        tasksEvaluated++;
                    }
                }
                if (tasksEvaluated > 0)
                {
                    studentAccumulatedPoints = (taskPercentagesSum / accTasks.Count) * wAccumulated;
                }
            }
            var examTask = termData.Assignments.FirstOrDefault(a => a.IsExam && a.MaxPoints > 0);
            if (examTask != null)
            {
                var examGrade = examTask.Grades.FirstOrDefault(g => g.EnrollmentId == studentId);
                if (examGrade?.Score != null)
                {
                    studentExamPoints = (examGrade.Score.Value / examTask.MaxPoints) * wExam;
                }
            }
            double finalScore = Math.Round(studentAccumulatedPoints + studentExamPoints, 2);
            if (finalScore < passingGrade)
            {
                failedCount++;
            }
        }
        double percentage = ((double)failedCount / studentIds.Count) * 100.0;
        return Math.Round(percentage, 2);
    }
    public async Task<int> GetUnexaminedCountByTermAsync(int termId)
    {
        var termData = await _context.AcademicTerms
                .AsNoTracking()
                .Where(t => t.TermId == termId)
                .Select(t => new
                {
                    Exam = t.Assignments.Where(a => a.IsExam).Select(a => new
                    {
                        ExamineeStudentIds = a.Grades.Where(g => g.Score.HasValue).Select(g => g.EnrollmentId).ToList()
                    }).FirstOrDefault(),
                    CourseStudentIds = t.Course != null
                        ? t.Course.Enrollments.Select(e => e.EnrollmentId).Distinct().ToList()
                        : t.Assignments.SelectMany(a => a.Grades).Select(g => g.EnrollmentId).Distinct().ToList()
                })
                .FirstOrDefaultAsync();
        if (termData == null || termData.Exam == null) return 0;

        var examinedIds = termData.Exam.ExamineeStudentIds.ToHashSet();
        int unexaminedCount = termData.CourseStudentIds.Count(id => !examinedIds.Contains(id));

        return unexaminedCount;
    }
    /// <summary>
    /// Calcula la Cantidad de Deserción en el corte evaluativo
    /// Criterio: Estudiantes matriculados que tienen 0% de asistencia/entregas
    /// o que están marcados con estado Inactivo/Retirado en la matrícula.
    /// </summary>
    public async Task<int> GetDropoutCountByTermAsync(int termId)
    {
        var termData = await _context.AcademicTerms
                .AsNoTracking()
                .Where(t => t.TermId == termId)
                .Select(t => new
                {
                    // Obtener matriculados desde el curso relacionado
                    Enrollments = t.Course != null ? t.Course.Enrollments.Select(e => new EnrollmentsBasicDto
                    {
                        EnrollmentId = e.EnrollmentId,
                        StudentId = e.StudentId,
                        Status = e.Status // Presuponiendo estado en la tabla Enrollment
                    }).ToList() : new List<EnrollmentsBasicDto>(),

                    // Entregas o notas registradas en este corte
                    ActiveStudentIdsInTerm = t.Assignments
                        .SelectMany(a => a.Grades)
                        .Where(g => g.Score.HasValue)
                        .Select(g => g.EnrollmentId)
                        .Distinct()
                        .ToList()
                })
                .FirstOrDefaultAsync();
        if (termData == null || !termData.Enrollments.Any()) return 0;
        var activeInTermIds = termData.ActiveStudentIdsInTerm.ToHashSet();
        // Se considera desertor si la matrícula está dada de baja O si no registró ninguna actividad/nota en el corte
        int dropoutCount = termData.Enrollments.Count(e => 
        e.Status == EnrollmentStatus.Withdrawn   || 
        e.Status == EnrollmentStatus.Abandoned ||
        !activeInTermIds.Contains(e.EnrollmentId));
        return dropoutCount;
    }

    public async Task<TermAnalyticsSummaryDto> GetTermAnalytic(int termId, double passingGrade = 60.0, int lowestAssignmentsTop = 3)
    {
        var termData = await _context.AcademicTerms
                 .AsNoTracking()
                 .Where(t => t.TermId == termId)
                 .Select(t => new
                 {
                     t.TermId,
                     t.Name,
                     t.AccumulatedWeight,
                     t.ExamWeight,
                     // Lista de estudiantes matriculados en el curso
                     Enrollments = t.Course != null
                         ? t.Course.Enrollments.Select(e => new EnrollmentsBasicDto
                         {
                             EnrollmentId = e.EnrollmentId,
                             Status = e.Status
                         }).ToList()
                         : new List<EnrollmentsBasicDto>(),
                     // Tareas y calificaciones
                     Assignments = t.Assignments
                         .Where(a => a.MaxPoints > 0)
                         .Select(a => new
                         {
                             a.AssignmentId,
                             a.Title,
                             a.IsExam,
                             a.MaxPoints,
                             Scores = a.Grades
                                 .Where(g => g.Score.HasValue)
                                 .Select(g => new { g.EnrollmentId, Score = g.Score!.Value })
                                 .ToList()
                         }).ToList()
                 })
                 .FirstOrDefaultAsync();
        if (termData == null) return null;
        var lowestAssignments = termData.Assignments
                .Where(a => a.Scores.Any())
                .Select(a => new LowPerformanceAssignmentSummaryDto
                {
                    Title = a.Title,
                    AveragePercentage = Math.Round((a.Scores.Average(s => s.Score) / a.MaxPoints) * 100.0, 2)
                })
                .OrderBy(a => a.AveragePercentage)
                .Take(lowestAssignmentsTop)
                .ToList();
        var examTask = termData.Assignments.FirstOrDefault(a => a.IsExam);
        var examinedIds = examTask != null
            ? examTask.Scores.Select(s => s.EnrollmentId).ToHashSet()
            : new HashSet<int>();

        var totalStudents = termData.Enrollments.Count;
        int unexaminedCount = termData.Enrollments.Count(e => !examinedIds.Contains(e.EnrollmentId));
        var activeStudentIdsInTerm = termData.Assignments
                .SelectMany(a => a.Scores)
                .Select(s => s.EnrollmentId)
                .ToHashSet();
        int dropoutCount = termData.Enrollments
                .Count(e =>
                    e.Status == EnrollmentStatus.Withdrawn ||
                    e.Status == EnrollmentStatus.Abandoned ||
                    !activeStudentIdsInTerm.Contains(e.EnrollmentId));
        int failedCount = 0;
        var evaluatedStudentIds = activeStudentIdsInTerm;

        double wAccumulated = termData.AccumulatedWeight;
        double wExam = termData.ExamWeight;
        var accTasks = termData.Assignments.Where(a => !a.IsExam).ToList();
        foreach (var studentId in evaluatedStudentIds)
        {
            double studentAccumulatedPoints = 0;
            double studentExamPoints = 0;
            // Acumulado
            if (accTasks.Any())
            {
                double taskPctSum = 0;
                int evaluatedCount = 0;
                foreach (var task in accTasks)
                {
                    var grade = task.Scores.FirstOrDefault(s => s.EnrollmentId == studentId);
                    if (grade != null)
                    {
                        taskPctSum += (grade.Score / task.MaxPoints);
                        evaluatedCount++;
                    }
                }
                if (evaluatedCount > 0)
                {
                    studentAccumulatedPoints = (taskPctSum / accTasks.Count) * wAccumulated;
                }
            }
            // Examen
            if (examTask != null)
            {
                var examGrade = examTask.Scores.FirstOrDefault(s => s.EnrollmentId == studentId);
                if (examGrade != null)
                {
                    studentExamPoints = (examGrade.Score / examTask.MaxPoints) * wExam;
                }
            }
            double finalScore = Math.Round(studentAccumulatedPoints + studentExamPoints, 2);
            if (finalScore < passingGrade)
            {
                failedCount++;
            }
        }
        int totalEvaluated = evaluatedStudentIds.Count;
        return new TermAnalyticsSummaryDto
        {
            TermId = termData.TermId,
            TermName = termData.Name,
            TotalEnrolledStudents = totalStudents,

            FailedCount = failedCount,
            FailedPercentage = totalEvaluated > 0 ? Math.Round(((double)failedCount / totalEvaluated) * 100.0, 2) : 0,

            UnexaminedCount = unexaminedCount,
            UnexaminedPercentage = totalStudents > 0 ? Math.Round(((double)unexaminedCount / totalStudents) * 100.0, 2) : 0,

            DropoutCount = dropoutCount,
            DropoutPercentage = totalStudents > 0 ? Math.Round(((double)dropoutCount / totalStudents) * 100.0, 2) : 0,

            LowestPerformanceAssignments = lowestAssignments
        };
    }

    /// <summary>
    /// Guarda o actualiza el informe de avance programático de un corte académico.
    /// </summary>
    public async Task<(bool Success, ProgressStatus Status, string Message)> SaveProgrammaticProgressAsync(SaveProgrammaticProgressDto dto)
    {
        var termExists = await _context.AcademicTerms
            .AnyAsync(t => t.TermId == dto.TermId && t.CourseId == dto.CourseId);

        if (!termExists)
        {
            return (false, ProgressStatus.Draft, "El corte académico no pertenece al curso especificado.");
        }

        bool allFieldsCompleted =
            !string.IsNullOrWhiteSpace(dto.DevelopedContents) &&
            !string.IsNullOrWhiteSpace(dto.Achievements) &&
            !string.IsNullOrWhiteSpace(dto.Limitations) &&
            !string.IsNullOrWhiteSpace(dto.Suggestions) &&
            !string.IsNullOrWhiteSpace(dto.MethodologicalAdjustments);

        var status = allFieldsCompleted ? ProgressStatus.Completed : ProgressStatus.Draft;

        var existing = await _context.programmaticProgresses
            .FirstOrDefaultAsync(p => p.TermID == dto.TermId);

        if (existing == null)
        {
            existing = new ProgrammaticProgress
            {
                TermID = dto.TermId,
                CreateAt = DateTime.UtcNow
            };
            _context.programmaticProgresses.Add(existing);
        }

        existing.OverallProgress = dto.OverallProgress;
        existing.TheoreticalHours = dto.TheoreticalHours;
        existing.PracticalHours = dto.PracticalHours;
        existing.DevelopedContents = dto.DevelopedContents?.Trim();
        existing.Achievements = dto.Achievements?.Trim();
        existing.Weaknesses = dto.Limitations?.Trim();
        existing.Recommendations = dto.Suggestions?.Trim();
        existing.TeacherObservations = dto.MethodologicalAdjustments?.Trim();
        existing.Status = status;
        existing.UpdateAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return (true, status, "Avance programático guardado correctamente.");
    }
}
