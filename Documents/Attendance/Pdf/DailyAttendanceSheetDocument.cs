using Asistencia.Documents.Themes;
using Asistencia.Extensions;
using Asistencia.Models.DTOs;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
namespace Asistencia.Documents.Attendance.Pdf
{
    public class DailyAttendanceSheetDocument : IDocument
    {
        private readonly CourseAttendance _courseInfo;
        private readonly List<StudentInfo> _students;
        private readonly PdfTheme _theme = new();

        public DailyAttendanceSheetDocument(CourseAttendance course, List<StudentInfo> students)
        {
            _courseInfo = course;
            _students = students;
        }
        public DocumentMetadata GetMetadata() => DocumentMetadata.Default;

        public void Compose(IDocumentContainer container)
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter);
                page.Margin(20);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(_theme.BodyTextStyle);

                page.Header().Element(ComposeHeader);
                page.Content().Element(ComposeContent);
                page.Footer().Element(ComposeFooter);
            });
        }
        void ComposeHeader(IContainer container)
        {
            container.Column(column =>
            {
                // Fila superior: Logo y Universidad
                column.Item().Row(row =>
                {
                    row.RelativeItem(1).Height(50).AlignMiddle().AlignLeft().Image("wwwroot/img/logo.png", ImageScaling.FitHeight);
                    row.RelativeItem(5).AlignMiddle().AlignCenter().Text("UNIVERSIDAD DE LAS REGIONES AUTÓNOMAS DE COSTA CARIBE NICARAGÜENSE").Style(_theme.DocumentTitleStyle).FontSize(15);
                    row.RelativeItem(1); // Espacio vacío
                });
                column.Item().Text("Control de Asistencia".ToUpper()).Style(_theme.AccentTitleTextStyle).Bold().AlignCenter();
                column.Item().PaddingVertical(5).LineHorizontal(1);

                // Fila de información académica y docente
                column.Item().Row(row =>
                {
                    row.RelativeItem(2).Column(col =>
                    {
                        col.Item().Text($"Carrera: {_courseInfo.Career}");
                        col.Item().Text($"Régimen: {_courseInfo.Regimen}");
                        col.Item().Text($"Modalidad: {_courseInfo.Modality}");
                    });
                    row.RelativeItem(2).Column(col =>
                    {
                        col.Item().Text($"Año Lectivo: {_courseInfo.AcademicYear}");
                        col.Item().Text($"Año Académico: {_courseInfo.Year}");
                        col.Item().Text($"Semestre: {_courseInfo.Semester}");
                        col.Item().Text($"Turno: {_courseInfo.Shift}");
                    });
                    row.RelativeItem(2).Column(col =>
                    {
                        col.Item().Text($"Sección: {_courseInfo.Section}");
                        col.Item().Text($"Grado: {_courseInfo.Grade}");
                        col.Item().Text($"Recinto: {_courseInfo.Campus}");
                    });
                    var utils = new Utils();
                    var qrBytes = utils.GenerarCodigoQR(_courseInfo.CourseCode);
                    row.RelativeItem().AlignTop().AlignRight().Width(50).Height(50).Element(qr =>
                    {
                        qr.Image(qrBytes).FitWidth();
                    });
                });

                column.Item().PaddingTop(5).Column(row =>
                {
                    row.Item().Text(text =>
                    {
                        text.Span("Docente:").Bold().FontSize(10);
                        text.Span($"      {_courseInfo.TeacherName} ").FontSize(10);
                    });
                    row.Item().Row(col =>
                    {
                        col.RelativeItem(2).Text(text =>
                        {
                            text.Span("Curso:").Bold().FontSize(10);
                            text.Span($"   \t\t\t\t\t   {_courseInfo.CourseCode} - {_courseInfo.CourseName} ").FontSize(10);
                        });
                        col.ConstantItem(120).Text(text =>
                        {
                            text.Span("Fecha:").Bold().FontSize(10);
                            text.Span($"      {DateTime.Now:dd/MM/yyyy} ").FontSize(10);
                        });

                    });
                });

                column.Item().PaddingVertical(5).LineHorizontal(1);
            });
        }
        void ComposeContent(IContainer container)
        {
            container.Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(25);  // #
                    columns.ConstantColumn(100);  // Código
                    columns.RelativeColumn(4);   // Nombre
                    columns.ConstantColumn(20);  // Presente
                    columns.ConstantColumn(20);  // Tardanza
                    columns.ConstantColumn(20);  // Justificado
                    columns.ConstantColumn(20);  // Aucente
                    columns.ConstantColumn(60);  // Hora llegada
                    columns.RelativeColumn(1);   // Notas
                });

                // Header
                table.Header(header =>
                {
                    header.Cell().RowSpan(2).Element(_theme.TableHeaderCell)
                        .Text("#").Style(_theme.TableHeaderTextStyle).AlignCenter();
                    header.Cell().RowSpan(2).Element(_theme.TableHeaderCell)
                        .Text("Código").Style(_theme.TableHeaderTextStyle);
                    header.Cell().RowSpan(2).Element(_theme.TableHeaderCell)
                        .Text("Nombre Completo").Style(_theme.TableHeaderTextStyle);
                    header.Cell().ColumnSpan(4).Element(_theme.TableHeaderCell)
                        .Text("Asistencia").AlignCenter().Style(_theme.TableHeaderTextStyle);
                    header.Cell().RowSpan(2).Element(_theme.TableHeaderCell)
                        .Text("Hora Llegada").Style(_theme.TableHeaderTextStyle);
                    header.Cell().RowSpan(2).Element(_theme.TableHeaderCell)
                        .Text("Notas").Style(_theme.TableHeaderTextStyle);

    

                    header.Cell().Element(_theme.TableHeaderCell).AlignCenter().Text("P").Style(_theme.TableHeaderTextStyle);
                    header.Cell().Element(_theme.TableHeaderCell).AlignCenter().Text("T").Style(_theme.TableHeaderTextStyle);
                    header.Cell().Element(_theme.TableHeaderCell).AlignCenter().Text("J").Style(_theme.TableHeaderTextStyle);
                    header.Cell().Element(_theme.TableHeaderCell).AlignCenter().Text("A").Style(_theme.TableHeaderTextStyle);

                });

                // Rows
                int index = 1;
                foreach (var student in _students)
                {
                    table.Cell().Element(_theme.TableGridCell)
                        .Text(index.ToString()).AlignCenter();
                    table.Cell().Element(_theme.TableGridCell)
                        .Text(student.Code);
                    table.Cell().Element(_theme.TableGridCell)
                        .Text(student.FullName);
                    table.Cell().Element(_theme.ManualEntryCell);
                    table.Cell().Element(_theme.ManualEntryCell);
                    table.Cell().Element(_theme.ManualEntryCell);
                    table.Cell().Element(_theme.ManualEntryCell);
                    table.Cell().Element(_theme.ManualEntryCell).Text("");
                    table.Cell().Element(_theme.ManualEntryCell)
                        .Text(student.Note ?? "");
                    index++;
                }
                table.Cell().Element(_theme.TableGridCell).Text("").AlignCenter();
                table.Cell().Element(_theme.TableGridCell).Text("").AlignCenter();
                table.Cell().Element(_theme.TableGridCell)
                    .Text("-- Fin Listado --").AlignCenter().Italic().Bold();
                table.Cell().Element(_theme.TableGridCell).Text("").AlignCenter();
                table.Cell().Element(_theme.TableGridCell).Text("").AlignCenter();
                table.Cell().Element(_theme.TableGridCell).Text("").AlignCenter();
                index++;
                for (int i = index; i <= 33; i++)
                {
                    table.Cell().Element(_theme.TableGridCell).Text("");
                    table.Cell().Element(_theme.TableGridCell).Text("");
                    table.Cell().Element(_theme.TableGridCell).Text("");
                    table.Cell().Element(_theme.ManualEntryCell).Text("");
                    table.Cell().Element(_theme.ManualEntryCell).Text("");
                    table.Cell().Element(_theme.ManualEntryCell).Text("");
                }
            });
        }
        void ComposeFooter(IContainer container)
        {
            container.PaddingTop(10).Column(col =>
            {
                col.Item().LineHorizontal(1);
                col.Spacing(5);
                col.Item().Row(row =>
                {
                    row.RelativeItem().AlignCenter().Column(col =>
                    {
                        col.Item().Height(10);
                        col.Item().LineHorizontal(1);
                        col.Item().Text("Docente : Dicxie Danuard Madrigal Brack").FontSize(8);
                        col.Item().AlignCenter().Text("Firma").FontSize(8);
                    });
                });
            });
        }
    }
}
