using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace Asistencia.Models
{
    public class ProgrammaticProgress
    {
        [Key]
        [ForeignKey(nameof(Term))]
        public int TermID { get; set; }

        public virtual AcademicTerm Term { get; set; } = null!;
        [Required]
        public double OverallProgress { get; set; }
        public int TheoreticalHours { get; set; }
        public int PracticalHours { get; set; }
        public string? DevelopedContents { get; set; }
        public string? Strengths { get; set; }
        public string? Weaknesses { get; set; }
        public string? Recommendations { get; set; }

        public string? Achievements { get; set; }
        public string? TeacherObservations { get; set; }

        public ProgressStatus Status { get; set; } = ProgressStatus.Draft;
        public DateTime CreateAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdateAt { get; set; }
    }

    public enum ProgressStatus
    {
        Draft,
        Completed,
        Approved
    }
}
