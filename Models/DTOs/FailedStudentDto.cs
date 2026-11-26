namespace Asistencia.Models.DTOs
{
    public class FailedStudentDto
    {
        public int StudentId { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public double AccumulatedScore { get; set; }      // Puntos obtenidos en el acumulado
        public double ExamScore { get; set; }             // Puntos obtenidos en el examen
        public double FinalTermScore { get; set; }        // Nota final del corte (ej. 0 - 100 pts)
        public int MissingAssignmentsCount { get; set; }  // Tareas sin entregar / sin calificar
    }
    public class TermFailedReportDto
    {
        public int TermId { get; set; }
        public string TermName { get; set; } = string.Empty;
        public double PassingGrade { get; set; }           // Nota mínima para aprobar (ej. 60.0)
        public int TotalEvaluated { get; set; }
        public List<FailedStudentDto> FailedStudents { get; set; } = new();
    }
}
