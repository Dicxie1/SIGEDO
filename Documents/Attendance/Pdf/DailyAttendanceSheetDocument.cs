using System.Globalization;
using Asistencia.Documents.Attendance.Models;
using Asistencia.Documents.Attendance.Pdf.Components;
using Asistencia.Documents.Themes;
using Asistencia.Extensions;
using Asistencia.Models.DTOs;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Asistencia.Documents.Attendance.Pdf;

/// <summary>
/// Printable attendance sheet. Its visual identity is shared with the
/// automatic session report, while its roster remains suitable for handwriting.
/// </summary>
public class DailyAttendanceSheetDocument : IDocument
{
    private const int MinimumRows = 33;
    private const string UniversityName =
        "UNIVERSIDAD DE LAS REGIONES AUTÓNOMAS DE LA COSTA CARIBE NICARAGÜENSE";

    private readonly CourseAttendance _courseInfo;
    private readonly List<StudentInfo> _students;
    private readonly string _logoPath;
    private readonly PdfTheme _theme = new();

    public DailyAttendanceSheetDocument(
        CourseAttendance course,
        List<StudentInfo> students,
        string? logoPath = null)
    {
        _courseInfo = course ?? throw new ArgumentNullException(nameof(course));
        _students = students ?? new List<StudentInfo>();
        _logoPath = logoPath ?? Path.Combine("wwwroot", "img", "logo.png");
    }

    public DocumentMetadata GetMetadata() => new()
    {
        Title = $"Control de asistencia - {_courseInfo.CourseName}",
        Author = "SIGEDO - Sistema de Gestión Docente",
        Subject = "Hoja manual de asistencia"
    };

    public void Compose(IDocumentContainer container)
    {
        container.Page(page =>
        {
            // Landscape keeps all nine manual-entry columns readable.
            page.Size(PageSizes.Letter.Landscape());
            page.Margin(25);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(_theme.BodyTextStyle);

            page.Header().Component(new AttendanceHeaderComponent(
                new AttendancePdfHeaderModel
                {
                    UniversityName = UniversityName,
                    LogoPath = _logoPath,
                    ReportTitle = "Control de asistencia",
                    Campus = _courseInfo.Campus
                },
                _theme));

            page.Content().PaddingVertical(8).Column(column =>
            {
                column.Spacing(10);
                column.Item().Component(new AttendanceCourseInfoComponent(
                    BuildCourseInfoModel(),
                    _theme));
                column.Item().Component(new ManualAttendanceTableComponent(_students, _theme));
                column.Item().PaddingTop(8).ShowEntire().Component(
                    new AttendanceSignatureComponent(
                        _courseInfo.TeacherName,
                        "Docente · Firma y sello",
                        _theme));
            });

            page.Footer().Component(new AttendancePageFooterComponent(
                _theme,
                "P = Presente · T = Tardanza · J = Justificado · A = Ausente"));
        });
    }

    private AttendanceCourseInfoModel BuildCourseInfoModel()
    {
        var qrBytes = string.IsNullOrWhiteSpace(_courseInfo.CourseCode)
            ? null
            : new Utils().GenerarCodigoQR(_courseInfo.CourseCode);

        return new AttendanceCourseInfoModel
        {
            QrCodeBytes = qrBytes,
            Fields = new[]
            {
                new AttendanceInfoField("Carrera", _courseInfo.Career),
                new AttendanceInfoField("Régimen", _courseInfo.Regimen),
                new AttendanceInfoField("Modalidad", _courseInfo.Modality),
                new AttendanceInfoField("Año lectivo", _courseInfo.AcademicYear.ToString(CultureInfo.InvariantCulture)),
                new AttendanceInfoField("Año académico", _courseInfo.Year.ToString(CultureInfo.InvariantCulture)),
                new AttendanceInfoField("Semestre", _courseInfo.Semester),
                new AttendanceInfoField("Turno", _courseInfo.Shift),
                new AttendanceInfoField("Sección", _courseInfo.Section),
                new AttendanceInfoField("Grado", _courseInfo.Grade),
                new AttendanceInfoField("Recinto", _courseInfo.Campus),
                new AttendanceInfoField("Docente", _courseInfo.TeacherName),
                new AttendanceInfoField("Asignatura", $"{_courseInfo.CourseCode} - {_courseInfo.CourseName}".Trim(' ', '-')),
                new AttendanceInfoField("Fecha", "___________________________")
            }
        };
    }
}
