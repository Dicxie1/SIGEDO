using System.Globalization;
using Asistencia.Documents.Attendance.Models;
using Asistencia.Documents.Themes;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Asistencia.Documents.Attendance.Pdf
{
    /// <summary>
    /// Documento QuestPDF para el reporte oficial de asistencia de una sesión específica.
    /// </summary>
    public class SessionAttendanceReportDocument : IDocument
    {
        private static readonly CultureInfo EsNiCulture = new("es-NI");
        private readonly SessionAttendanceReportModel _model;
        private readonly PdfTheme _theme = new();

        public SessionAttendanceReportDocument(SessionAttendanceReportModel model)
        {
            _model = model;
        }

        public DocumentMetadata GetMetadata() => new()
        {
            Title = $"Reporte de Asistencia - {_model.CourseName} ({_model.SessionDate:dd/MM/yyyy})",
            Author = "SIGEDO - Sistema de Gestión Docente",
            Subject = "Reporte de Asistencia por Sesión"
        };

        public void Compose(IDocumentContainer container)
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter);
                page.Margin(25);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(_theme.BodyTextStyle);

                page.Header().Element(ComposeHeader);
                page.Content().PaddingVertical(8).Column(col =>
                {
                    col.Spacing(10);
                    col.Item().Element(ComposeSessionInfo);
                    col.Item().Element(ComposeSummaryCards);
                    col.Item().Element(ComposeStudentsTable);
                    col.Item().PaddingTop(14).ShowEntire().Element(ComposeSignature);
                });
                page.Footer().Element(ComposeFooter);
            });
        }

        private void ComposeHeader(IContainer container)
        {
            container.Column(col =>
            {
                col.Item().Row(row =>
                {
                    if (!string.IsNullOrWhiteSpace(_model.LogoPath) && File.Exists(_model.LogoPath))
                    {
                        row.ConstantItem(52).AlignMiddle().Image(_model.LogoPath).FitArea();
                    }

                    row.RelativeItem().PaddingHorizontal(8).AlignMiddle().Column(titleCol =>
                    {
                        titleCol.Item().Text(_model.UniversityName)
                            .Bold()
                            .FontSize(12)
                            .FontColor(_theme.PrimaryColorHex);

                        titleCol.Item().Text("REPORTE DE ASISTENCIA POR SESIÓN")
                            .Bold()
                            .FontSize(11)
                            .FontColor(_theme.AccentColorHex);

                        titleCol.Item().Text($"Sistema de Gestión Docente (SIGEDO) · {_model.Campus}")
                            .FontSize(8)
                            .FontColor(_theme.MutedColorHex);
                    });

                    row.ConstantItem(95).AlignMiddle()
                        .Background(_theme.PrimaryColorLightestHex)
                        .Border(1)
                        .BorderColor(_theme.PrimaryColorLightHex)
                        .Padding(6)
                        .Column(badge =>
                        {
                            badge.Item().AlignCenter().Text($"SESIÓN #{_model.AttendanceId}")
                                .Bold().FontSize(8).FontColor(_theme.PrimaryColorHex);
                            badge.Item().AlignCenter().Text(_model.SessionDate.ToString("dd/MM/yyyy"))
                                .Bold().FontSize(10).FontColor(_theme.PrimaryColorDarkHex);
                            badge.Item().AlignCenter().Text($"{_model.AttendancePercentage:0.#}% asist.")
                                .Bold().FontSize(8)
                                .FontColor(_model.AttendancePercentage < 60 ? "#DC3545" : _theme.ForestGreenColorHex);
                        });
                });

                col.Item().PaddingTop(6).LineHorizontal(1.5f).LineColor(_theme.PrimaryColorHex);
            });
        }

        private void ComposeSessionInfo(IContainer container)
        {
            var formattedDate = _model.SessionDate.ToDateTime(TimeOnly.MinValue)
                .ToString("dddd, dd 'de' MMMM 'de' yyyy", EsNiCulture);
            var topicText = string.IsNullOrWhiteSpace(_model.Topic)
                ? "Sin tema registrado"
                : _model.Topic;

            container.Element(_theme.InformationPanel).Column(col =>
            {
                col.Spacing(5);

                col.Item().Row(row =>
                {
                    row.RelativeItem(3).Column(left =>
                    {
                        left.Spacing(2);
                        left.Item().Text(t =>
                        {
                            t.Span("Asignatura: ").Bold().FontColor(_theme.PrimaryColorHex);
                            t.Span(string.IsNullOrWhiteSpace(_model.CourseCode)
                                ? _model.CourseName
                                : $"{_model.CourseCode} - {_model.CourseName}");
                        });
                        if (!string.IsNullOrWhiteSpace(_model.CareerName))
                        {
                            left.Item().Text(t =>
                            {
                                t.Span("Carrera: ").Bold().FontColor(_theme.PrimaryColorHex);
                                t.Span(_model.CareerName);
                            });
                        }
                        left.Item().Text(t =>
                        {
                            t.Span("Docente: ").Bold().FontColor(_theme.PrimaryColorHex);
                            t.Span(_model.ProfessorName);
                        });
                    });

                    row.RelativeItem(2).Column(right =>
                    {
                        right.Spacing(2);
                        right.Item().Text(t =>
                        {
                            t.Span("Fecha: ").Bold().FontColor(_theme.PrimaryColorHex);
                            t.Span(EsNiCulture.TextInfo.ToTitleCase(formattedDate));
                        });
                        right.Item().Text(t =>
                        {
                            t.Span("Período / Turno: ").Bold().FontColor(_theme.PrimaryColorHex);
                            t.Span($"{_model.Term} · {_model.Shift}");
                        });
                        right.Item().Text(t =>
                        {
                            t.Span("Duración / Aula: ").Bold().FontColor(_theme.PrimaryColorHex);
                            t.Span($"{_model.TotalHours:0.##} hrs · {_model.ClassroomName}");
                        });
                    });
                });

                col.Item().LineHorizontal(0.75f).LineColor(_theme.BorderColorHex);

                col.Item().Text(t =>
                {
                    t.Span("Tema impartido: ").Bold().FontColor(_theme.PrimaryColorHex);
                    t.Span(topicText);
                });
            });
        }

        private void ComposeSummaryCards(IContainer container)
        {
            var summary = _model.Summary;

            container.Column(col =>
            {
                col.Spacing(5);

                col.Item().Row(row =>
                {
                    row.Spacing(6);
                    row.RelativeItem().Element(c => ComposeKpiCard(c, "Total", summary.TotalStudents, summary.TotalStudents, _theme.PrimaryColorHex, true));
                    row.RelativeItem().Element(c => ComposeKpiCard(c, "Presentes (P)", summary.PresentCount, summary.TotalStudents, "#28A745"));
                    row.RelativeItem().Element(c => ComposeKpiCard(c, "Tardanzas (T)", summary.LateCount, summary.TotalStudents, "#FD7E14"));
                    row.RelativeItem().Element(c => ComposeKpiCard(c, "Justificados (J)", summary.ExcusedCount, summary.TotalStudents, "#17A2B8"));
                    row.RelativeItem().Element(c => ComposeKpiCard(c, "Ausentes (A)", summary.AbsentCount, summary.TotalStudents, "#DC3545"));
                });

                col.Item()
                    .Background(_theme.SurfaceColorHex)
                    .Border(1)
                    .BorderColor(_theme.BorderColorHex)
                    .PaddingHorizontal(8)
                    .PaddingVertical(4)
                    .Row(row =>
                    {
                        row.RelativeItem().Text(t =>
                        {
                            t.Span("Desglose por sexo: ").Bold().FontSize(8).FontColor(_theme.PrimaryColorHex);
                            t.Span($"Total (M: {summary.TotalWomen} | H: {summary.TotalMen})  ·  ").FontSize(8);
                            t.Span($"Presentes (M: {summary.PresentWomen} | H: {summary.PresentMen})  ·  ").FontSize(8);
                            t.Span($"Tardanzas (M: {summary.LateWomen} | H: {summary.LateMen})  ·  ").FontSize(8);
                            t.Span($"Just. (M: {summary.ExcusedWomen} | H: {summary.ExcusedMen})  ·  ").FontSize(8);
                            t.Span($"Aus. (M: {summary.AbsentWomen} | H: {summary.AbsentMen})").FontSize(8);
                        });
                    });
            });
        }

        private void ComposeKpiCard(IContainer container, string label, int count, int total, string accentHex, bool isTotalCard = false)
        {
            var pct = total > 0 ? Math.Round((double)count / total * 100, 1) : 0;

            container
                .Border(1).BorderColor(_theme.BorderColorHex)
                .BorderTop(3).BorderColor(accentHex)
                .Background(Colors.White)
                .PaddingHorizontal(6)
                .PaddingVertical(5)
                .Column(col =>
                {
                    col.Item().Text(label).FontSize(7.5f).Bold().FontColor(_theme.MutedColorHex);
                    col.Item().Row(r =>
                    {
                        r.RelativeItem().AlignBottom().Text(count.ToString())
                            .FontSize(13).Bold().FontColor(_theme.PrimaryColorDarkHex);
                        r.AutoItem().AlignBottom().Text(isTotalCard ? "100%" : $"{pct:0.#}%")
                            .FontSize(8).Bold().FontColor(accentHex);
                    });
                });
        }

        private void ComposeStudentsTable(IContainer container)
        {
            container.Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(26);   // #
                    columns.ConstantColumn(78);   // Carnet
                    columns.RelativeColumn(3.2f); // Estudiante
                    columns.ConstantColumn(68);   // Estado
                    columns.ConstantColumn(60);   // Horas
                    columns.RelativeColumn(2.2f); // Observación
                });

                table.Header(header =>
                {
                    header.Cell().Element(HeaderCell).AlignCenter().Text("#").Style(_theme.TableHeaderTextStyle);
                    header.Cell().Element(HeaderCell).Text("Carnet").Style(_theme.TableHeaderTextStyle);
                    header.Cell().Element(HeaderCell).Text("Estudiante").Style(_theme.TableHeaderTextStyle);
                    header.Cell().Element(HeaderCell).AlignCenter().Text("Estado").Style(_theme.TableHeaderTextStyle);
                    header.Cell().Element(HeaderCell).AlignCenter().Text("Horas").Style(_theme.TableHeaderTextStyle);
                    header.Cell().Element(HeaderCell).Text("Observación").Style(_theme.TableHeaderTextStyle);

                    IContainer HeaderCell(IContainer c) =>
                        c.Background(_theme.PrimaryColorHex)
                         .Border(1)
                         .BorderColor(_theme.PrimaryColorDarkHex)
                         .PaddingHorizontal(5)
                         .PaddingVertical(5)
                         .AlignMiddle();
                });

                if (_model.Students.Count == 0)
                {
                    table.Cell().ColumnSpan(6)
                        .Border(1).BorderColor(_theme.BorderColorHex)
                        .Padding(12)
                        .AlignCenter()
                        .Text("No existen registros de asistencia para esta sesión.")
                        .Italic()
                        .FontColor(_theme.MutedColorHex);
                    return;
                }

                for (int i = 0; i < _model.Students.Count; i++)
                {
                    var student = _model.Students[i];
                    var rowBg = i % 2 == 1 ? _theme.SurfaceColorHex : "#FFFFFF";

                    table.Cell().Element(c => BodyCell(c, rowBg)).AlignCenter()
                        .Text((i + 1).ToString()).FontSize(8.5f).FontColor(_theme.MutedColorHex);

                    table.Cell().Element(c => BodyCell(c, rowBg))
                        .Text(student.StudentCode).FontSize(8.5f);

                    table.Cell().Element(c => BodyCell(c, rowBg))
                        .Text(student.FullName).SemiBold().FontSize(8.5f);

                    table.Cell().Element(c => BodyCell(c, rowBg)).AlignCenter()
                        .Text($"{student.StatusCode} · {student.StatusLabel}")
                        .Bold()
                        .FontSize(8)
                        .FontColor(student.StatusColorHex);

                    var hoursDisplay = student.HoursAttended > 0
                        ? $"{student.HoursAttended:0.##} / {_model.TotalHours:0.##} h"
                        : $"0 / {_model.TotalHours:0.##} h";

                    table.Cell().Element(c => BodyCell(c, rowBg)).AlignCenter()
                        .Text(hoursDisplay).FontSize(8.5f);

                    var hasObservation = !string.IsNullOrWhiteSpace(student.Observation);
                    table.Cell().Element(c => BodyCell(c, rowBg))
                        .Text(hasObservation ? student.Observation : "—")
                        .FontSize(8.5f)
                        .FontColor(hasObservation ? _theme.TextColorHex : _theme.MutedColorHex);
                }

                IContainer BodyCell(IContainer c, string bgHex) =>
                    c.Background(bgHex)
                     .BorderBottom(1)
                     .BorderColor(_theme.BorderColorHex)
                     .PaddingHorizontal(5)
                     .PaddingVertical(4)
                     .AlignMiddle();
            });
        }

        private void ComposeSignature(IContainer container)
        {
            container.Row(row =>
            {
                row.RelativeItem();
                row.ConstantItem(220).Column(col =>
                {
                    col.Item().Height(24);
                    col.Item().LineHorizontal(1).LineColor(_theme.TextColorHex);
                    col.Item().PaddingTop(3).AlignCenter().Text(_model.ProfessorName)
                        .Bold().FontSize(8.5f).FontColor(_theme.PrimaryColorHex);
                    col.Item().AlignCenter().Text("Docente · Firma y Sello")
                        .FontSize(7.5f).FontColor(_theme.MutedColorHex);
                });
                row.RelativeItem();
            });
        }

        private void ComposeFooter(IContainer container)
        {
            container.PaddingTop(6).Column(col =>
            {
                col.Item().LineHorizontal(0.75f).LineColor(_theme.BorderColorHex);
                col.Item().PaddingTop(4).Row(row =>
                {
                    row.RelativeItem().Column(left =>
                    {
                        left.Item().Text("Leyenda: P = Presente · T = Tardanza · J = Justificado · A = Ausente")
                            .FontSize(7.5f).FontColor(_theme.MutedColorHex);
                        left.Item().Text($"Generado el {DateTime.Now:dd/MM/yyyy HH:mm}")
                            .FontSize(7.5f).FontColor(_theme.MutedColorHex);
                    });

                    row.AutoItem().AlignRight().AlignMiddle().Text(x =>
                    {
                        x.DefaultTextStyle(s => s.FontSize(8).FontColor(_theme.MutedColorHex));
                        x.Span("Página ");
                        x.CurrentPageNumber();
                        x.Span(" de ");
                        x.TotalPages();
                    });
                });
            });
        }
    }
}
