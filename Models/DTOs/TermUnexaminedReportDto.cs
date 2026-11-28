namespace Asistencia.Models.DTOs
{
    public class UnexaminedStudentDto
    {
        public string StudentId { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public int Code { get; set; }  
        public double AccumulatedPointsEarned { get; set; } // Puntos que traía en el acumulado
        public int CompletedAssignmentsCount { get; set; } // Actividades acumuladas entregadas
    }

    public class TermUnexaminedReportDto
    {
        public int TermId { get; set; }
        public TermUnexaminedReportStatus Status { get; set; } = TermUnexaminedReportStatus.Ready;
        public string TermName { get; set; } = string.Empty;
        public string ExamTitle { get; set; } = string.Empty;
        public double ExamMaxPoints { get; set; }
        public int TotalGroupStudents { get; set; }
        public List<UnexaminedStudentDto> UnexaminedStudents { get; set; } = new();
    }

    public enum TermUnexaminedReportStatus
    {
        Ready,
        TermNotFound,
        ExamNotConfigured,
        DataUnavailable
    }
}
