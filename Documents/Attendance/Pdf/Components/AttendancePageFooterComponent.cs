using Asistencia.Documents.Themes;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace Asistencia.Documents.Attendance.Pdf.Components;

public sealed class AttendancePageFooterComponent : IComponent
{
    private readonly string? _legend;
    private readonly PdfTheme _theme;

    public AttendancePageFooterComponent(PdfTheme theme, string? legend = null)
    {
        _theme = theme;
        _legend = legend;
    }

    public void Compose(IContainer container)
    {
        container.PaddingTop(6).Column(column =>
        {
            column.Item().LineHorizontal(0.75f).LineColor(_theme.BorderColorHex);
            column.Item().PaddingTop(4).Row(row =>
            {
                row.RelativeItem().Column(left =>
                {
                    if (!string.IsNullOrWhiteSpace(_legend))
                        left.Item().Text(_legend).FontSize(7.5f).FontColor(_theme.MutedColorHex);

                    left.Item().Text($"Generado el {DateTime.Now:dd/MM/yyyy HH:mm}")
                        .FontSize(7.5f)
                        .FontColor(_theme.MutedColorHex);
                });

                row.AutoItem().AlignRight().AlignMiddle().Text(text =>
                {
                    text.DefaultTextStyle(style => style.FontSize(8).FontColor(_theme.MutedColorHex));
                    text.Span("Página ");
                    text.CurrentPageNumber();
                    text.Span(" de ");
                    text.TotalPages();
                });
            });
        });
    }
}
