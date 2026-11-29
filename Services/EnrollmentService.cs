using Asistencia.Data;
using Asistencia.Models;
using Asistencia.Models.DTOs;
using Microsoft.EntityFrameworkCore;

namespace Asistencia.Services;

/// <summary>
/// Servicio para gestionar el estado y las fechas de matrícula de los estudiantes en un curso.
/// </summary>
public class EnrollmentService
{
    private readonly ApplicationDbContext _context;

    public EnrollmentService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<(bool Success, string Message)> UpdateEnrollmentAsync(UpdateEnrollmentDto dto)
    {
        var enrollment = await _context.Enrollments
            .FirstOrDefaultAsync(e => e.EnrollmentId == dto.EnrollmentId && e.IdCourse == dto.CourseId);

        if (enrollment == null)
        {
            return (false, "No se encontró la matrícula especificada en este curso.");
        }

        if (dto.WithdrawDate.HasValue && dto.WithdrawDate.Value.Date < dto.EnrollmentDate.Date)
        {
            return (false, "La fecha de retiro no puede ser anterior a la fecha de matrícula.");
        }

        enrollment.Status = dto.Status;
        enrollment.EnrollmentDate = dto.EnrollmentDate;

        if (dto.Status == EnrollmentStatus.Withdrawn || dto.Status == EnrollmentStatus.Abandoned)
        {
            enrollment.WithdrawDate = dto.WithdrawDate ?? DateTime.Now;
        }
        else if (dto.Status == EnrollmentStatus.Active || dto.Status == EnrollmentStatus.Completed)
        {
            enrollment.WithdrawDate = null;
        }
        else
        {
            enrollment.WithdrawDate = dto.WithdrawDate;
        }

        await _context.SaveChangesAsync();
        return (true, "Matrícula actualizada correctamente.");
    }
}
