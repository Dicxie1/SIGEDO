namespace Asistencia.Models.DTOs
{
    public class LowPerformanceAssignmentSummaryDto
    {
        public string Title { get; set; } = string.Empty;
        public double AveragePercentage { get; set; } // Ej: 30.0 (representa 30%)
    }

    public class TermAnalyticsSummaryDto
    {
        public int TermId { get; set; }
        public string TermName { get; set; } = string.Empty;
        public int TotalEnrolledStudents { get; set; }

        // Métricas de desempeño/estudiantes
        public int FailedCount { get; set; }
        public double FailedPercentage { get; set; }

        public int UnexaminedCount { get; set; }
        public double UnexaminedPercentage { get; set; }

        public int DropoutCount { get; set; }
        public double DropoutPercentage { get; set; }

        // ACTIVIDADES CON MENOR RENDIMIENTO (Resumido)
        public List<LowPerformanceAssignmentSummaryDto> LowestPerformanceAssignments { get; set; } = new();
    }
}
