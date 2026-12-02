using Asistencia.Models.ViewModels;
using Asistencia.Services;
using Microsoft.AspNetCore.Mvc;
namespace Asistencia.Controllers;

public class AttendanceController : Controller
{
    private readonly AttendanceService _attendanceService;

    public AttendanceController(AttendanceService attendanceService)
    {
        _attendanceService = attendanceService;
    }
    [HttpPost]
    public IActionResult SavaSudentesAttendances()
    {

        return View();
    }
    [HttpGet("/Course/{courseid}/Attendance/{attendance}")]
    public async Task<IActionResult> AttendanceDetail(int courseid, int attendance)
    {
        if (courseid <= 0 || attendance <= 0) return BadRequest();

        var viewModel = await _attendanceService.GetSessionDetailViewAsync(courseid, attendance);
        if (viewModel == null) return NotFound();

        return View("_AttendanceDetail", viewModel);
    }

    [HttpGet("/Course/{courseid}/Attendance/Edit/{attendance}")]
    public async Task<IActionResult> EditAttendance(int courseid, int attendance)
    {
        if (courseid <= 0 || attendance <= 0) return BadRequest();

        var model = await _attendanceService.GetSessionForEditAsync(courseid, attendance);
        if (model == null) return NotFound("No se encontraron registros");

        return View("_AttendanceEdit", model);
    }

    [HttpPost]
    public async Task<IActionResult> UpdateAttedance([FromBody] AttendanceUpdateDto model)
    {
        if (!ModelState.IsValid) return BadRequest();

        var result = await _attendanceService.UpdateSessionAttendanceAsync(model);
        if (result.NotFound) return NotFound(new { success = false, message = result.Message });
        if (!result.Success) return Json(new { success = false, message = result.Message });

        return Json(new { success = true });
    }
    [HttpGet("/Course/{courseid}/Attendance/Export/Excel")]
    public async Task<IActionResult> GetExcelBook(int courseid)
    {
        if (courseid == 0) return NoContent();
        var document = await _attendanceService.GetAttendanceExcelAsync(courseid);
        string contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        string fileName = $"Sabana_Asistencia_Curso_{courseid}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
        return File(document, contentType, fileName);
    }

    [HttpGet("/Course/{courseid}/Attendance/Export/PDF")]
    public async Task<IActionResult> GetAttendancePdf(int courseid)
    {
        if (courseid == 0) return NoContent();
        var pdfBytes = await _attendanceService.GetAttendanceCoursePdfAsync(courseid);
        string fileName = $"Reporte_Asistencia_Curso_{courseid}_{DateTime.Now:yyyyMMdd_HHmm}.pdf";
        return File(pdfBytes, "application/pdf", fileName);
    }

    [HttpGet("/Course/{courseid}/Attendance/{attendanceId}/Export/DailyPDF")]
    public async Task<IActionResult> GetDailyAttendancePdf(int courseid, int attendanceId)
    {
        if (courseid == 0 || attendanceId == 0) return NoContent();
        var pdfBytes = await _attendanceService.GetAttendanceDailyPdfAsync(attendanceId);
        string fileName = $"Hoja_Asistencia_Diaria_{courseid}_{attendanceId}_{DateTime.Now:yyyyMMdd_HHmm}.pdf";
        return File(pdfBytes, "application/pdf", fileName);
    }

    [HttpGet("/Course/{courseid}/Attendance/{attendanceId}/Export/SessionPDF")]
    public async Task<IActionResult> GetSessionAttendancePdf(int courseid, int attendanceId, bool preview = false)
    {
        if (courseid <= 0 || attendanceId <= 0) return BadRequest();
        var pdfBytes = await _attendanceService.GetSessionAttendancePdfAsync(courseid, attendanceId);
        if (pdfBytes == null) return NotFound();

        if (preview)
        {
            return File(pdfBytes, "application/pdf");
        }

        string fileName = $"Reporte_Asistencia_Sesion_{courseid}_{attendanceId}_{DateTime.Now:yyyyMMdd_HHmm}.pdf";
        return File(pdfBytes, "application/pdf", fileName);
    }
    public async Task<int> AttendancePercentageAsync(int enrollmentId)
    {
        return await _attendanceService.GetAttendancePercentageAsync(enrollmentId);
    }

    /// <summary>
    /// Metodo que calcula el total de las horas de un curso.
    /// </summary>
    public async Task<decimal> TotalCourseHours(int IdCourse)
    {
        return await _attendanceService.GetTotalCourseHoursAsync(IdCourse);
    }

    /// <summary>
    /// Calcula la cantidad de horas recibidas por un estudiante en particular.
    /// </summary>
    public async Task<decimal> TotalAttendanceCourse(int enrollmentId)
    {
        return await _attendanceService.GetTotalAttendanceHoursAsync(enrollmentId);
    }

    

}