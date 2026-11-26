namespace Asistencia.Models.DTOs
{
    public class TermAverageSummaryDto
    {
        public int TermId { get; set; }
        public string TermName { get; set; } = string.Empty;
        public int TotalStudentsEvaluated { get; set; }

        // Promedios en escala real de notas
        public double AverageAccumulatedScore { get; set; } // Promedio obtenido en tareas
        public double AverageExamScore { get; set; }        // Promedio obtenido en el examen

        // Porcentajes de aprovechamiento (% respecto a los MaxPoints de las tareas)
        public double AccumulatedPerformancePercentage { get; set; }
        public double ExamPerformancePercentage { get; set; }

        // PROMEDIO GENERAL PONDERADO DEL PARCIAL (0 a 100%)
        public double OverallTermAveragePercentage { get; set; }
    }
}
