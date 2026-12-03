using Asistencia.Documents.Themes;
using Asistencia.Models.DTOs;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace Asistencia.Documents.Attendance.Pdf.Components;

/// <summary>Manual roster with one printable input cell per attendance field.</summary>
public sealed class ManualAttendanceTableComponent : IComponent
{
    private readonly IReadOnlyList<StudentInfo> _students;
    private readonly PdfTheme _theme;

    public ManualAttendanceTableComponent(IReadOnlyList<StudentInfo> students, PdfTheme theme)
    {
        _students = students;
        _theme = theme;
    }

    public void Compose(IContainer container)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(25);      // #
                columns.ConstantColumn(82);      // Código
                columns.RelativeColumn(3.5f);    // Nombre
                columns.ConstantColumn(25);      // P
                columns.ConstantColumn(25);      // T
                columns.ConstantColumn(25);      // J
                columns.ConstantColumn(25);      // A
                columns.ConstantColumn(62);      // Hora de llegada
                columns.RelativeColumn(2);       // Notas
            });

            table.Header(header =>
            {
                header.Cell().RowSpan(2).Element(_theme.TableHeaderCell)
                    .Text("#").Style(_theme.TableHeaderTextStyle).AlignCenter();
                header.Cell().RowSpan(2).Element(_theme.TableHeaderCell)
                    .Text("Código").Style(_theme.TableHeaderTextStyle);
                header.Cell().RowSpan(2).Element(_theme.TableHeaderCell)
                    .Text("Nombre completo").Style(_theme.TableHeaderTextStyle);
                header.Cell().ColumnSpan(4).Element(_theme.TableHeaderCell)
                    .AlignCenter().Text("Asistencia").Style(_theme.TableHeaderTextStyle);
                header.Cell().RowSpan(2).Element(_theme.TableHeaderCell)
                    .Text("Hora llegada").Style(_theme.TableHeaderTextStyle);
                header.Cell().RowSpan(2).Element(_theme.TableHeaderCell)
                    .Text("Notas").Style(_theme.TableHeaderTextStyle);

                header.Cell().Element(_theme.TableHeaderCell)
                    .AlignCenter().Text("P").Style(_theme.TableHeaderTextStyle);
                header.Cell().Element(_theme.TableHeaderCell)
                    .AlignCenter().Text("T").Style(_theme.TableHeaderTextStyle);
                header.Cell().Element(_theme.TableHeaderCell)
                    .AlignCenter().Text("J").Style(_theme.TableHeaderTextStyle);
                header.Cell().Element(_theme.TableHeaderCell)
                    .AlignCenter().Text("A").Style(_theme.TableHeaderTextStyle);
            });

            for (var index = 0; index < _students.Count; index++)
            {
                var student = _students[index];
                var rowBackground = index % 2 == 0 ? "#FFFFFF" : _theme.SurfaceColorHex;

                table.Cell().Element(cell => BodyCell(cell, rowBackground))
                    .AlignCenter().Text((index + 1).ToString());
                table.Cell().Element(cell => BodyCell(cell, rowBackground))
                    .Text(student.Code);
                table.Cell().Element(cell => BodyCell(cell, rowBackground))
                    .Text(student.FullName);

                // P, T, J and A are deliberately empty for handwritten marking.
                for (var statusColumn = 0; statusColumn < 4; statusColumn++)
                    table.Cell().Element(_theme.ManualEntryCell);

                table.Cell().Element(_theme.ManualEntryCell);
                table.Cell().Element(cell => BodyCell(cell, rowBackground))
                    .Text(student.Note ?? string.Empty);
            }

            table.Cell().ColumnSpan(9).Element(_theme.TableGridCell)
            .AlignMiddle()
                .AlignCenter().Text("-- Fin del listado --").Italic().Bold();
        });
    }

    private IContainer BodyCell(IContainer container, string background) =>
        container.Background(background)
            .Border(1)
            .BorderColor(_theme.BorderColorHex)
            .PaddingHorizontal(3)
            .PaddingVertical(2)
            .MinHeight(18)
            .AlignMiddle();
}
