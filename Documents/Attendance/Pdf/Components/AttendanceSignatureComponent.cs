using Asistencia.Documents.Themes;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace Asistencia.Documents.Attendance.Pdf.Components;

public sealed class AttendanceSignatureComponent : IComponent
{
    private readonly string _name;
    private readonly string _caption;
    private readonly PdfTheme _theme;

    public AttendanceSignatureComponent(string name, string caption, PdfTheme theme)
    {
        _name = name;
        _caption = caption;
        _theme = theme;
    }

    public void Compose(IContainer container)
    {
        container.Row(row =>
        {
            row.RelativeItem();
            row.ConstantItem(230).Column(column =>
            {
                column.Item().Height(24);
                column.Item().LineHorizontal(1).LineColor(_theme.TextColorHex);
                column.Item().PaddingTop(3).AlignCenter()
                    .Text(string.IsNullOrWhiteSpace(_name) ? "Docente" : _name)
                    .Bold()
                    .FontSize(8.5f)
                    .FontColor(_theme.PrimaryColorHex);
                column.Item().AlignCenter()
                    .Text(_caption)
                    .FontSize(7.5f)
                    .FontColor(_theme.MutedColorHex);
            });
            row.RelativeItem();
        });
    }
}
