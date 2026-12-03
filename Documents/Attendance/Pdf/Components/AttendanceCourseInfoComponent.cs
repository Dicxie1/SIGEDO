using Asistencia.Documents.Attendance.Models;
using Asistencia.Documents.Themes;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace Asistencia.Documents.Attendance.Pdf.Components;

public sealed class AttendanceCourseInfoComponent : IComponent
{
    private const int FieldsPerRow = 3;
    private readonly AttendanceCourseInfoModel _model;
    private readonly PdfTheme _theme;

    public AttendanceCourseInfoComponent(AttendanceCourseInfoModel model, PdfTheme theme)
    {
        _model = model;
        _theme = theme;
    }

    public void Compose(IContainer container)
    {
        container.Element(_theme.InformationPanel).Row(row =>
        {
            row.RelativeItem().Column(content =>
            {
                content.Spacing(4);

                for (var index = 0; index < _model.Fields.Count; index += FieldsPerRow)
                {
                    var fields = _model.Fields.Skip(index).Take(FieldsPerRow).ToList();
                    content.Item().Row(fieldRow =>
                    {
                        foreach (var field in fields)
                        {
                            fieldRow.RelativeItem().PaddingRight(8).Text(text =>
                            {
                                text.Span($"{field.Label}: ")
                                    .Bold()
                                    .FontColor(_theme.PrimaryColorHex);
                                text.Span(field.Value);
                            });
                        }

                    });
                }
            });

            if (_model.QrCodeBytes is { Length: > 0 })
            {
                row.ConstantItem(58)
                    .PaddingLeft(8)
                    .AlignMiddle()
                    .Image(_model.QrCodeBytes)
                    .FitArea();
            }
        });
    }
}
