namespace Asistencia.Documents.Attendance.Models
{
    /// <summary>
    /// Modelo de datos para el reporte PDF de asistencia de una sesión específica.
    /// </summary>
    public class SessionAttendanceReportModel
    {
        public string UniversityName { get; set; } = "UNIVERSIDAD DE LAS REGIONES AUTÓNOMAS DE LA COSTA CARIBE NICARAGÜENSE";
        public string Campus { get; set; } = "URACCAN";
        public string LogoPath { get; set; } = string.Empty;

        // Información del curso
        public int CourseId { get; set; }
        public string CourseCode { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public string CareerName { get; set; } = string.Empty;
        public string ProfessorName { get; set; } = string.Empty;
        public string Term { get; set; } = string.Empty;
        public string Shift { get; set; } = string.Empty;
        public string ClassroomName { get; set; } = string.Empty;

        // Información de la sesión
        public int AttendanceId { get; set; }
        public DateOnly SessionDate { get; set; }
        public string Topic { get; set; } = string.Empty;
        public decimal TotalHours { get; set; }
        public double AttendancePercentage { get; set; }

        public SessionAttendanceSummary Summary { get; set; } = new();
        public List<SessionStudentAttendanceRow> Students { get; set; } = new();
    }

    /// <summary>
    /// Totales y desglose por sexo de la sesión de asistencia.
    /// </summary>
    public class SessionAttendanceSummary
    {
        public int TotalStudents { get; set; }
        public int TotalWomen { get; set; }
        public int TotalMen { get; set; }

        public int PresentCount { get; set; }
        public int PresentWomen { get; set; }
        public int PresentMen { get; set; }

        public int LateCount { get; set; }
        public int LateWomen { get; set; }
        public int LateMen { get; set; }

        public int ExcusedCount { get; set; }
        public int ExcusedWomen { get; set; }
        public int ExcusedMen { get; set; }

        public int AbsentCount { get; set; }
        public int AbsentWomen { get; set; }
        public int AbsentMen { get; set; }
    }

    /// <summary>
    /// Fila de detalle por estudiante en el reporte de sesión.
    /// </summary>
    public class SessionStudentAttendanceRow
    {
        public string StudentCode { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string StatusCode { get; set; } = "-";
        public string StatusLabel { get; set; } = string.Empty;
        public string StatusColorHex { get; set; } = "#334155";
        public decimal HoursAttended { get; set; }
        public string Observation { get; set; } = string.Empty;
    }
}
