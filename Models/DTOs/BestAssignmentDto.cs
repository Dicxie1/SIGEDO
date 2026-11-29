namespace Asistencia.Models.DTOs
{
    public class BestAssignmentDto
    {
        public int AssignmentId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsExam { get; set; }
        public double MaxPoints { get; set; }
        public string TermName { get; set; } = string.Empty;
        // Métricas calculadas
        public int TotalSubmissions { get; set; }
        public double AverageScore { get; set; }
        public double AveragePercentage { get; set; } // Rendimiento promedio % (Score / MaxPoints * 100)
        public int ApprovedStudents { get; set; }     // Cantidad que sacó >= 60% (o la nota mínima)
        public double ApprovalRate { get; set; }       // Tasa de aprobación %
        public double HighestScore { get; set; }
        public double LowestScore { get; set; }
    }
}
