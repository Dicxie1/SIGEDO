using System.ComponentModel.DataAnnotations;

namespace Asistencia.Models.DTOs;

/// <summary>
/// DTO para guardar o actualizar el informe de avance programático de un corte académico.
/// </summary>
public class SaveProgrammaticProgressDto
{
    [Required]
    public int CourseId { get; set; }

    [Required]
    public int TermId { get; set; }

    [Range(0, 100)]
    public double OverallProgress { get; set; }

    [Range(0, 500)]
    public int TheoreticalHours { get; set; }

    [Range(0, 500)]
    public int PracticalHours { get; set; }

    public string? DevelopedContents { get; set; }
    public string? Achievements { get; set; }
    public string? Limitations { get; set; }
    public string? Suggestions { get; set; }
    public string? MethodologicalAdjustments { get; set; }
}
