namespace Asistencia.Models
{
    public class EnrollmentsBasicDto
    {
        public int EnrollmentId { get; set; }
        public string StudentId { get; set; } = string.Empty;
        public EnrollmentStatus Status { get; set; }
    }
}
