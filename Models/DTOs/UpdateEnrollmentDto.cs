using System.ComponentModel.DataAnnotations;

namespace Asistencia.Models.DTOs;

/// <summary>
/// DTO para actualizar el estado y las fechas de matrícula de un estudiante en un curso.
/// </summary>
public class UpdateEnrollmentDto
{
    [Required]
    public int EnrollmentId { get; set; }

    [Required]
    public int CourseId { get; set; }

    [Required]
    public EnrollmentStatus Status { get; set; }

    [Required]
    public DateTime EnrollmentDate { get; set; }

    public DateTime? WithdrawDate { get; set; }
}
