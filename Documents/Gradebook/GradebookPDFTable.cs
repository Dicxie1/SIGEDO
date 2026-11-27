using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
namespace Asistencia.Documents.Gradebook
{
    public class GradebookPDFTable : IComponent
    {
        private readonly string UraccanBlue = "#003876";
        private readonly string UraccanOrange = "#F7931E";
        private readonly string BorderColorLight = Colors.Grey.Lighten2;
        GradebookViewModel? _gradebook;
        public GradebookPDFTable(GradebookViewModel? gradebook)
        {
            _gradebook = gradebook;
        }
        public void Compose(IContainer container)
        {
            if(_gradebook?.Terms == null || !_gradebook.Terms.Any())
            {
                container.Background(Colors.Grey.Lighten1).Padding(15).AlignCenter().Column(
                    col =>
                    {
                        col.Item().Text("⚠️").Bold().FontSize(20).AlignCenter();
                        col.Item().Text("No hay registro de califiacaciones estructurado para la asignatura ").Italic().FontColor(Colors.Grey.Darken1).FontSize(14);
                    }
                );
                return;
            }
           
            int totalAssignmetsCount = _gradebook.Terms.Sum(t => (t.Assignments?.Count ?? 0));
            int totalTermsExtraColumns = _gradebook.Terms.Count * 2;
            int totalColumns = totalAssignmetsCount + 2;
            container.Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(2);
                    foreach (var term in _gradebook.Terms)
                    {
                        foreach (var task in term!.Assignments!)
                        {
                            columns.ConstantColumn(30);
                        }
                        columns.ConstantColumn(35);
                        columns.ConstantColumn(36);
                    }
                    columns.ConstantColumn(38);
                });
                table.Header(header =>
                {
                    header.Cell().Background(Colors.Green.Lighten3).Padding(4).AlignMiddle().Text("").Bold().FontSize(8).FontColor(Colors.Green.Darken3);
                    foreach (var term in _gradebook.Terms)
                    {
                        int termColSpan = (term.Assignments?.Count ?? 0) + 2;
                        header.Cell()
                            .ColumnSpan((uint)termColSpan)
                            .Background(UraccanBlue)
                            .Border(1)
                            .BorderColor(Colors.White)
                            .Padding(3)
                            .AlignCenter().Text(t =>
                            {
                                t.Span($"{term.Name} ({term.Weight}%)").FontColor(Colors.White).Bold().FontSize(8);
                            });
                    }
                    header.Cell()
                        .Background(UraccanBlue)
                        .Border(1).BorderColor(Colors.White)
                        .Padding(4).AlignCenter().AlignMiddle()
                        .Text("Nota\nFinal").Bold().FontColor(Colors.White).FontSize(8).AlignCenter();
                    header.Cell().Background(Colors.Green.Lighten3).Padding(2).Text("Nombre de Estudiantes").Bold().FontSize(8).FontColor(Colors.Green.Darken4);

                    foreach (var term in _gradebook.Terms)
                    {
                        foreach (var task in term.Assignments!)
                        {
                            var taskBg = task.IsExam ? Colors.Red.Lighten5 : Colors.White;
                            var taskTextColor = task.IsExam ? Colors.Red.Darken3 : Colors.Blue.Darken3;
                            string shortTitle = task.Title.Length > 9 ? task.Title.Substring(0, 7) + ".." : task.Title;

                            header.Cell().Background(taskBg).Border(1).BorderColor(BorderColorLight).Padding(2).AlignCenter().AlignMiddle().Column(c =>
                            {
                                c.Item().Text(shortTitle).Bold().FontColor(taskTextColor).FontSize(6.5f).LineHeight(0.9f);
                                c.Item().Text(text =>
                                {
                                    text.Span($"{task.MaxPoints}").FontColor(Colors.Grey.Darken1).FontSize(6);
                                    text.Span("pts").FontSize(5.4F).FontColor(Colors.Grey.Darken1).Subscript();

                                });
                            });
                        }
                        header.Cell().Background(Colors.Grey.Lighten3).Border(1).BorderColor(BorderColorLight).Padding(2).AlignCenter().AlignMiddle()
                            .Text("Total\nAcum").Bold().FontSize(6.5f).FontColor(Colors.Green.Darken3).AlignCenter();
                        header.Cell().Background(Colors.Grey.Lighten3).Border(1).BorderColor(BorderColorLight).Padding(2).AlignCenter().AlignMiddle()
                            .Text($"Total\n{term.Name}").Bold().FontSize(7).AlignCenter();
                    }
                    header.Cell()
                      .Background(UraccanBlue)
                      .Border(1).BorderColor(Colors.White)
                      .Padding(4).AlignCenter().AlignMiddle()
                       .Text("");
                });
                int studentIndex = 1;

                foreach (var student in _gradebook.Students!)
                {
                    var rowBg = studentIndex % 2 == 0 ? Colors.Grey.Lighten5 : Colors.White;
                    table.Cell().Background(rowBg).Border(1).BorderColor(BorderColorLight).Padding(4).AlignMiddle().Column(c =>
                    {
                        c.Item().Text(student.StudentFullName ?? "SIn Nombre").Bold().FontSize(6.7F);
                        c.Item().Text(student.StudentId ?? "N/A").Bold().FontSize(7).FontColor(Colors.Grey.Lighten1);

                    });
                    foreach (var term in _gradebook.Terms)
                    {
                        double taskSum = 0;
                        double termSum = 0;
                        foreach (var task in term.Assignments!)
                        {
                            double? gradeVal = student.Grades != null && student!.Grades!.ContainsKey(task.AssignmentId) ? student.Grades[task.AssignmentId] : null;
                            if (gradeVal.HasValue)
                            {
                                termSum += gradeVal.Value;
                                if (!task.IsExam) taskSum += gradeVal.Value;
                            }
                            var cellBg = task.IsExam ? Colors.Red.Lighten5 : rowBg;
                            string gradeText = gradeVal.HasValue ? gradeVal.Value.ToString("0.#") : "-";
                            table.Cell().Background(cellBg).Border(1).BorderColor(BorderColorLight).Padding(2).AlignCenter().AlignMiddle().Text(gradeText).FontSize(7.5f).FontColor(task.IsExam ? Colors.Red.Darken3 : Colors.Black).AlignCenter();
                        }
                        table.Cell().Background(Colors.Grey.Lighten3).Border(1).BorderColor(BorderColorLight).Padding(2).AlignCenter().AlignMiddle()
                                .Text(taskSum.ToString("0.#")).Bold().FontSize(7.5F).FontColor(Colors.Green.Darken3).AlignCenter();
                        table.Cell().Background(Colors.Grey.Lighten3).Border(1).BorderColor(BorderColorLight).Padding(2).AlignCenter().AlignMiddle().Text($" {termSum.ToString("#.##")}").Bold().FontSize(7.5F).AlignCenter();
                    }
                    string finalGradeText = student.FinalGrade.ToString("0.#");
                    table.Cell().Background(UraccanBlue).Border(1).BorderColor(Colors.White).Padding(4).AlignCenter().AlignMiddle().Text(finalGradeText).Bold().FontColor(Colors.White).FontSize(8.5f);

                    studentIndex++;
                }
            });
        }
    }
}
