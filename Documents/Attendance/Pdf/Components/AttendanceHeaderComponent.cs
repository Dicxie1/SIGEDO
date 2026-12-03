using Asistencia.Documents.Attendance.Models;
using Asistencia.Documents.Themes;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Asistencia.Documents.Attendance.Pdf.Components;

public sealed class AttendanceHeaderComponent : IComponent
{
    private readonly AttendancePdfHeaderModel _model;
    private readonly PdfTheme _theme;

    public AttendanceHeaderComponent(AttendancePdfHeaderModel model, PdfTheme theme)
    {
        _model = model;
        _theme = theme;
    }

    public void Compose(IContainer container)
    {
        container.Column(column =>
        {
            column.Item().Row(row =>
            {
                if (!string.IsNullOrWhiteSpace(_model.LogoPath) && File.Exists(_model.LogoPath))
                {
                    row.ConstantItem(58)
                        .Height(48)
                        .AlignMiddle()
                        .Image(_model.LogoPath)
                        .FitArea();
                }

                row.RelativeItem().PaddingHorizontal(8).AlignMiddle().Column(title =>
                {
                    title.Item().AlignCenter()
                        .Text(_model.UniversityName)
                        .Style(_theme.DocumentTitleStyle)
                        .FontSize(12);

                    title.Item().PaddingTop(2).AlignCenter()
                        .Text(_model.ReportTitle.ToUpperInvariant())
                        .Style(_theme.AccentTitleTextStyle)
                        .Bold();

                    /*title.Item().PaddingTop(2).AlignCenter()
                        .Text($"Sistema de Gestión Docente (SIGEDO) · {_model.Campus}")
                        .FontSize(8)
                        .FontColor(_theme.MutedColorHex);
                    */
                });

                if (!string.IsNullOrWhiteSpace(_model.BadgeText))
                {
                    row.ConstantItem(104)
                        .AlignMiddle()
                        .Background(_theme.PrimaryColorLightestHex)
                        .Border(1)
                        .BorderColor(_theme.PrimaryColorLightHex)
                        .Padding(6)
                        .AlignCenter()
                        .Text(_model.BadgeText)
                        .Bold()
                        .FontSize(8)
                        .FontColor(_theme.PrimaryColorHex);
                }
            });

            column.Item()
                .PaddingTop(6)
                .LineHorizontal(3.5f)
                .LineColor(_theme.PrimaryColorHex);
            column.Item()
                .LineHorizontal(3.5f)
                .LineColor(_theme.YellowColorHex);
            column.Item()
                .LineHorizontal(3.5f)
                .LineColor(_theme.ForestGreenColorHex);

        });
    }
}
