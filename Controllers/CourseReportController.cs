namespace Asistencia.Controllers;

using Asistencia.Data;
using Asistencia.Documents.FullReport.Models;
using Asistencia.Documents.ProgrammaticProgress;
using Asistencia.Models;
using Asistencia.Models.Analytics;
using Asistencia.Models.DTOs;
using Asistencia.Models.ViewModels;
using Asistencia.Services;
using Asistencia.Services.Analytics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using System.Threading.Tasks;

public class CourseReportController : Controller
{
    private readonly ReportTermService _reportService;
    private readonly ApplicationDbContext _context; // Solo para llenar el Select de Cortes
    private readonly AcademicRagService _ragService;
    private readonly ProgramaticProgressRagService _programmaticRagService;
    public CourseReportController(ReportTermService reportService, 
        ApplicationDbContext context, 
        AcademicRagService ragService,
        ProgramaticProgressRagService progressRagService)
    {
        _reportService = reportService;
        _context = context;
        _ragService = ragService;
        _programmaticRagService = progressRagService;
    }
    [HttpGet("/Course/{courseId}/ProgrammaticProgress/{termId?}")]
    public async Task<IActionResult> ProgrammaticProgress(int courseId, int? termId)
    {
        // 1. MANEJO DEL CORTE POR DEFECTO
        if (termId == null)
        {
            var defaultTerm = await _context.AcademicTerms
                .Where(t => t.CourseId == courseId)
                .OrderBy(t => t.StartDate)
                .FirstOrDefaultAsync();

            if (defaultTerm != null)
            {
                termId = defaultTerm.TermId;
            }
            else
            {
                TempData["Error"] = "Este curso no tiene cortes académicos configurados.";
                return RedirectToAction("Details", "Course", new { courseid = courseId });
            }
        }

        var termExists = await _context.AcademicTerms
                .AnyAsync(t => t.TermId == termId.Value &&
                   t.CourseId == courseId);
        if (!termExists)
        {
            return NotFound();
        }

        // 2. OBTENER DATOS DEL SERVICIO
        var model = await _reportService.GetTermProgressAsync(courseId, termId.Value);

        if (model == null)
        {
            return NotFound("No se encontraron datos para el corte solicitado.");
        }

        // 3. PREPARAR DATOS PARA LA VISTA (Dropdown de Selección)
        ViewBag.Terms = await _context.AcademicTerms
            .Where(t => t.CourseId == courseId)
            .OrderBy(t => t.StartDate)
            .Select(t => new { t.TermId, t.Name })
            .ToListAsync();

        ViewBag.CourseId = courseId;

        return View(model);
    }

    [HttpPost("/Course/{courseId}/ProgrammaticProgress/{termId}/Save")]
    public async Task<IActionResult> SaveProgrammaticProgress(int courseId, int termId, [FromBody] SaveProgrammaticProgressDto dto)
    {
        if (dto == null || !ModelState.IsValid)
        {
            return BadRequest(new { success = false, message = "Datos inválidos para guardar el avance programático." });
        }

        dto.CourseId = courseId;
        dto.TermId = termId;

        var result = await _reportService.SaveProgrammaticProgressAsync(dto);
        if (!result.Success)
        {
            return NotFound(new { success = false, message = result.Message });
        }

        return Json(new
        {
            success = true,
            status = result.Status.ToString(),
            message = result.Message
        });
    }

    [HttpGet]    
    public async Task<ActionResult> Imprimir(int courseId, int termId, bool download = false)
    {
        var model = await _reportService.GetTermProgressAsync(courseId, termId);

        if (model == null)
        {
            return NotFound("No se encontraron datos para generar el reporte.");
        }

        var document = new ProgrammatiProgressDoc(model);
        byte[] file = document.GeneratePdf();
        string fileName = $"Avance_Programatico_{courseId}_{termId}.pdf";

        if (download)
        {
            return File(file, "application/pdf", fileName);
        }

        Response.Headers.Append("Content-Disposition", $"inline; filename=\"{fileName}\"");
        return File(file, "application/pdf");
    }
    [HttpGet("/Course/{courseId}/AnalyticReport")]
    public async Task<IActionResult> AnalyticReport(int courseId)
    {
        FullAcademicReportViewModel reportData = await _reportService.GetCourseAnaliticReport(courseId);
        if (reportData == null) return BadRequest();

        var viewModel = new AcademicPreviewViewModel
        {
            CourseId = courseId,
            CourseName = reportData.ProgrammaticProgress?.FirstOrDefault().Value?.CourseName ?? "N/A",
            MarkdownContent = ""
        };
        return View(viewModel);
    }
    [HttpGet("/Course/{courseid}/AnalyticPreviewReport/{termId?}")]
    public async Task<IActionResult> AnaliticPreview(int courseid, int? termId)
    {
        var term = termId.HasValue
            ? await _context.AcademicTerms.FirstOrDefaultAsync(t => t.TermId == termId.Value && t.CourseId == courseid)
            : await _context.AcademicTerms.Where(t => t.CourseId == courseid).OrderBy(t => t.StartDate).FirstOrDefaultAsync();

        if (term == null) return NotFound("No se encontró el corte académico solicitado.");

        var termReport = await _reportService.GetFailedStudentByTermAsync(term.TermId);
        var unexaminedExam = await _reportService.GetUnexaminedStudentsByTermAsync(term.TermId);
        var lowestAssignment = await _reportService.GetLowesAssigmentsByTermAsybc(term.TermId, 4, 60);
        var syllabus = await _reportService.GetSyllabusByCourseAndTermAsync(courseid, term.TermId);
        syllabus = syllabus.Where(s => s.Date >= term.StartDate && s.Date <= term.EndDate).ToList();

        ViewBag.Instruction = _programmaticRagService.PreviewContext(termReport, unexaminedExam, lowestAssignment, syllabus, term.Name);
        return View();
    }
    [HttpGet("/Course/{courseid}/StreamAnalyticReport")]
    public async Task StreamAnalyticReport(int courseid)
    {
        Response.ContentType = "text/event-stream";
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("Connection", "keep-alive");
        Response.Headers.Append("X-Accel-Buffering", "no");
        FullAcademicReportViewModel reportViewModel = await _reportService.GetCourseAnaliticReport(courseid);
        if (reportViewModel == null) return;
        await _ragService.GenerateAcademicAnaliticsStreamAsync(reportViewModel, Response.Body);
    }
    [HttpPost("/Course/{courseId}/ProgrammaticProgress/{termId}/GenerateReflection")]
    public async Task GenerateReflection(
        int courseId,
        int termId,
        [FromBody] GenerateReflectionRequest request)
    {
        ReflectionSection? selectedSection = null;
        if (!string.IsNullOrWhiteSpace(request.Section))
        {
            if (!Enum.TryParse<ReflectionSection>(request.Section, true, out var parsedSection) ||
                !Enum.IsDefined(typeof(ReflectionSection), parsedSection))
            {
                Response.StatusCode = StatusCodes.Status400BadRequest;
                await Response.WriteAsync("La sección solicitada no es válida.");
                return;
            }

            selectedSection = parsedSection;
        }

        if (request.AdditionalPrompt?.Length > 6000)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            await Response.WriteAsync("El prompt adicional no puede superar los 6000 caracteres.");
            return;
        }

        Response.ContentType = "text/event-stream";
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("Connection", "keep-alive");
        Response.Headers.Append("X-Accel-Buffering", "no");
        var term = await _context.AcademicTerms.FirstOrDefaultAsync(t => t.TermId == termId && t.CourseId == courseId);
        if (term == null) return;

        // Datos de contexto del corte
        ProgrammaticProgressViewModel progress = await _reportService.GetTermProgressAsync(courseId, termId);
        if (progress == null) return;

        List<SyllabusItem> syllabus = await _context.SyllabusItems
            .Where(s => s.CourseId == courseId && s.Date >= term.StartDate && s.Date <= term.EndDate)
            .OrderBy(s => s.OrderIndex)
            .AsNoTracking()
            .ToListAsync();
        var gradebook = await _reportService.GetGradebookAsync(courseId);
        var termSummary = await _reportService.GetTermAverageSummaryAsync(termId);
        var termReport = await _reportService.GetFailedStudentByTermAsync(termId);
        var unexaminedExam = await _reportService.GetUnexaminedStudentsByTermAsync(termId);
        var lowestAssignment = await _reportService.GetLowesAssigmentsByTermAsybc(termId, 4, 60);
        var termAnalytics = await _reportService.GetTermAnalytic(termId);

        await _programmaticRagService.GenerateReflectionAsync(
            progress,
            syllabus,
            gradebook,
            termSummary!,
            termReport,
            unexaminedExam,
            lowestAssignment,
            termAnalytics,
            term,
            Response.Body,
            selectedSection,
            request.AdditionalPrompt);
    }
}
