namespace Asistencia.Models.DTOs
{
    public class LowestAssignmentDto
    {
        public int AssignmentId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsExam { get; set; }
        public double MaxPoints { get; set; }

        public int TotalSubmissions { get; set; }       // Total de entregas calificadas
        public double AverageScore { get; set; }         // Promedio directo obtenido (ej. 3.5 / 10 pts)
        public double AveragePercentage { get; set; }    // % de rendimiento respecto a MaxPoints (ej. 35%)
        public int ApprovedStudents { get; set; }       // Estudiantes que alcanzaron el umbral
        public double ApprovalRate { get; set; }         // % de aprobación en la tarea
    }
}
