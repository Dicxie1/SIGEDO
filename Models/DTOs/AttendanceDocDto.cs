using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Asistencia.Extensions;
namespace Asistencia.Models.DTOs
{
    public class StudentInfo
    {
        public string Code {get; set;} = string.Empty;
        public string FullName {get; set;} = string.Empty;
        public string AttendanceStatus {get; set;} = string.Empty;
        public int HoursAttended {get; set;} = 0;
        public string Note {get; set;} = string.Empty;
    }
    public class CourseAttendance
    {
        public string Career { get; set; } = string.Empty;
        public string Regimen { get; set; }  = string.Empty;
        public string Modality { get; set; }  = string.Empty;
        public int AcademicYear { get; set; }  = 0;
        public int Year { get; set; } = 0;
        public string Semester { get; set; } = string.Empty;
        public string Shift { get; set; } = string.Empty;
        public string Section { get; set; } = string.Empty;
        public string Grade { get; set; } = string.Empty;
        public string Campus { get; set; } = "Universidad de las regiones Autonoma de la Costa Caribe Nicaraguense";
        public string CourseCode { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public string TeacherName { get; set; } = string.Empty;
    }
   
}
