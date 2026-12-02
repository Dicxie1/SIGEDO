using Asistencia.Services.Interfaces;
using ClosedXML.Excel;
using Asistencia.Models;
using Asistencia.Documents.Themes;

namespace Asistencia.Documents;
public class ExcelGradeBookDocument : IGradebookExportService
{
    private readonly ExcelTheme _theme;
    private readonly IWebHostEnvironment _environment;

    public ExcelGradeBookDocument(ExcelTheme theme, IWebHostEnvironment environment)
    {
        _theme = theme;
        _environment = environment;
    }

    public byte[] GenerateExportReport(Course course, List<AcademicTerm> terms, List<Enrollment> enrollments)
    {
        using (var workbook = new XLWorkbook())
        {
            var ws = workbook.Worksheets.Add("Sábana de Notas");
            // ENCABEZADOS DE TABLA
            int headerRow = 11;
            SetupTableHeaders(ws, headerRow, terms, out int finalCol);
            TitleHeaderSpan(ws, finalCol, "UNIVERSIDAD DE LAS REGIONES AUTÓNOMA DE LA COSTA CARIBEN NICARAGÜENSE");
            SubjectHeaderSpan(ws, 2, 3, finalCol, "SÁBANA DE CALIFICACIONES");
            DetailGradebook(ws, course);
            // DATOS DE ESTUDIANTES
            FillStudentData(ws, headerRow + 3, enrollments, terms, out int endrow);

            // 4. ESTILOS FINALES
            var lastRow = headerRow + 3 + enrollments.Count - 1;
            var tableRange = ws.Range(headerRow, 1, lastRow, finalCol);
            tableRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            tableRange.Style.Border.OutsideBorder = XLBorderStyleValues.Medium;
            
            
            ws.Column(1).Width = 3;
            ws.Column(2).Width = 20;
            ws.Column(3).Width = 50; // Nombre estudiante
            ws.Column(finalCol).Width = 10;
            ws.Row(2).Height = 22;
            HeaderLogo(ws);
            using (var stream = new MemoryStream())
            {
                workbook.SaveAs(stream);
                return stream.ToArray();
            }
        }
    }
    private void TitleHeaderSpan(IXLWorksheet ws, int finalColumn, string title)
    {
        var titleRange = ws.Range(1, 3, 1, finalColumn);
        titleRange.Merge();
        titleRange.Value = title;
        _theme.ApplyDefaultTitle(titleRange);
        titleRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        titleRange.Style.Alignment.WrapText = true;
        ws.Row(1).Height = 50;
        titleRange.Style.Alignment.Horizontal =
            XLAlignmentHorizontalValues.Center;
        titleRange.Style.Alignment.Vertical =
            XLAlignmentVerticalValues.Center;
    }
    private void SubjectHeaderSpan(IXLWorksheet ws, int row, int initColum,int lasColumn, string title)
    {
        var subjectRange = ws.Range(row, initColum, row, lasColumn);
        subjectRange.Merge();
        subjectRange.Value = title;
        subjectRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        subjectRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        _theme.ApplySectionAccentHeader(subjectRange);
    }
    public void HeaderLogo(IXLWorksheet ws)
    {
        var webRootPath = _environment.WebRootPath;
        if (string.IsNullOrWhiteSpace(webRootPath))
            webRootPath = Path.Combine(_environment.ContentRootPath, "wwwroot");

        var logoPath = Path.Combine(webRootPath, "img", "logo.png");
        if (!File.Exists(logoPath))
            throw new FileNotFoundException("No se encontró el logotipo para el reporte.", logoPath);

        var picture = ws.AddPicture(logoPath)
            .MoveTo(ws.Cell("B1"), 5, 5);

        const int maxWidth = 80;
        const int maxHeight = 80;
        var scale = Math.Min(
            (double)maxWidth / picture.OriginalWidth,
            (double)maxHeight / picture.OriginalHeight);

        picture.Width = (int)(picture.OriginalWidth * scale);
        picture.Height = (int)(picture.OriginalHeight * scale);
    }
    public void DetailGradebook(IXLWorksheet ws, Course course)
    {
        InsertDetailCourseField(ws, 3, "Asignatura:", course?.Subject?.SubjetName ?? "Campo Vacio");
        InsertDetailCourseField(ws, 4, "Docente:", "Lic. Dicxie Danuard Madrigal Brack");
        InsertDetailCourseField(ws, 5, "Ano:", $"{course?.Year ?? 0}");
        InsertDetailCourseField(ws, 6, "Turno:", $"{course?.Shift ?? "No Definido"}");
        InsertDetailCourseField(ws, 7, "Aula:", course?.Classroom?.ClassroomName ?? "N/A");
        InsertDetailCourseField(ws, 8, "Horas Semanal", $"{course?.HoursPerWeek} h");
        InsertDetailCourseField(ws, 9, "Semestre: ", course?.Semester ?? "N/A");
        InsertDetailCourseField(ws, 10, $"Generado: {DateTime.Now:dd/MM/yyyy HH:mm}", "");
        
    }
    public void InsertDetailCourseField(IXLWorksheet ws, int row, string fieldName, string fieldValue)
    {
        var fieldKey = ws.Range(row, 1, row, 2).Merge();
        fieldKey.Value = fieldName;
        _theme.ApplyTableBody(fieldKey);
        fieldKey.Style.Font.Bold = true;

        var fieldProperty = ws.Range(row, 3, row, 4).Merge();
        fieldProperty.Value = fieldValue;
        _theme.ApplyTableBody(fieldProperty);
        
    }
    // Método privado para limpiar el código principal
    private void SetupTableHeaders(IXLWorksheet ws, int headerRow, List<AcademicTerm> terms, out int currentCol)
    {
        ws.Cell(headerRow, 1).Value = "#";
        ws.Cell(headerRow, 2).Value = "Carnet";
        ws.Cell(headerRow, 3).Value = "Nombre Completo";

        var numRow = ws.Range(headerRow, 1, headerRow + 2, 1).Merge();
        _theme.ApplyTableHeader(numRow);
        numRow.Style.Alignment.Vertical = XLAlignmentVerticalValues.Bottom;
        var studentID = ws.Range(headerRow, 2, headerRow + 2, 2).Merge();
        _theme.ApplyTableHeader(studentID);
        studentID.Style.Alignment.Vertical = XLAlignmentVerticalValues.Bottom;
        var studentFullname = ws.Range(headerRow, 3, headerRow + 2, 3).Merge();
        _theme.ApplyTableHeader(studentFullname);
        studentFullname.Style.Alignment.Vertical = XLAlignmentVerticalValues.Bottom;
        currentCol = 4;
        foreach (var term in terms)
        {
            int startCol = currentCol;
            var tasks = term.Assignments
                .Where(a => !a.IsExam)
                .ToList();
            var exams = term.Assignments
                .Where(a => a.IsExam)
                .ToList();
            // Tareas individuales
            foreach (var task in tasks)
            {
                var cell = ws.Range(
                    headerRow + 1, currentCol,
                    headerRow + 2, currentCol);

                cell.Merge();
                cell.Value = task.Title;
                _theme.ApplyTableHeader(cell);

                cell.Style.Alignment.TextRotation = 90;
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Bottom;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                ws.Column(currentCol).Width = 3;
                currentCol++;
            }
            // Acumulado de tareas
            var accumulatedHeader = ws.Range(
                headerRow + 1, currentCol,
                headerRow + 2, currentCol);

            accumulatedHeader.Merge();
            accumulatedHeader.Value = "ACUMULADO";
            _theme.ApplyGreenTableHeader(accumulatedHeader);
            accumulatedHeader.Style.Alignment.TextRotation = 90;

            ws.Column(currentCol).Width = 4;
            currentCol++;

            // Examen, en una columna
            var examHeader = ws.Range(
                headerRow + 1, currentCol,
                headerRow + 2, currentCol);

            examHeader.Merge();
            examHeader.Value = "EXAMEN";
            _theme.ApplyExamHeader(examHeader);
            examHeader.Style.Alignment.TextRotation = 90;
            examHeader.Style.Alignment.Vertical = XLAlignmentVerticalValues.Bottom;
            examHeader.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            ws.Column(currentCol).Width = 4;
            currentCol++;

            // Total del parcial
            var totalHeader = ws.Range(
                headerRow + 1, currentCol,
                headerRow + 2, currentCol);

            totalHeader.Merge();
            totalHeader.Value = "TOTAL";
            _theme.ApplyTermTotalHeader(totalHeader);
            totalHeader.Style.Alignment.TextRotation = 90;

            ws.Column(currentCol).Width = 4;
            currentCol++;

            // Encabezado superior con el nombre del parcial
            var headerRange = ws.Range(
                headerRow, startCol,
                headerRow, currentCol - 1);

            headerRange.Merge();
            headerRange.Value = $"{term.Name} ({term.WeightOnFinalGrade}%)";
            _theme.ApplyTableHeader(headerRange);
        }

        var finalHeader = ws.Cell(headerRow, currentCol);
        finalHeader.Value = "NOTA FINAL";
        
        var notafinal = ws.Range(headerRow, currentCol, headerRow + 2, currentCol).Merge();
        _theme.ApplyTermTotalHeader(notafinal);
        notafinal.Style.Alignment.Vertical = XLAlignmentVerticalValues.Bottom;
        
        ws.Row(headerRow + 2).Height = 120;
        
    }
    private void FillStudentData(IXLWorksheet ws, int startRow, List<Enrollment> enrollments, List<AcademicTerm> terms, out int endrow)
    {
        endrow = startRow;
        int count = 1;

        foreach (var enrollment in enrollments)
        {
            ws.Cell(endrow, 1).Value = count++;
            ws.Cell(endrow, 2).Value = enrollment?.Student?.Id;
            ws.Cell(endrow, 3).Value = $"{enrollment?.Student?.LastName}, {enrollment?.Student?.Name}";

            var gradesDict = enrollment?.Grades?.GroupBy(g => g.AssignmentId)
                .ToDictionary(group => group.Key, group => group.First().Score)
                ?? new Dictionary<int, double?>();
            int col = 4;
            double finalGradeAccumulator = 0;
            int termsParcial = 0;
            foreach (var term in terms)
            {
                var tasks = term.Assignments
                    .Where(a => !a.IsExam)
                    .ToList();
                var exams = term.Assignments
                    .Where(a => a.IsExam)
                    .ToList();

                double accumulated = 0;
                double examTotal = 0;

                // Nota de cada tarea y suma del acumulado
                foreach (var task in tasks)
                {
                    if (gradesDict.TryGetValue(task.AssignmentId, out var scoreValue))
                    {
                        double score = scoreValue ?? 0;
                        ws.Cell(endrow, col).Value = score;
                        ws.Cell(endrow, col).Style.Alignment.Horizontal =
                            XLAlignmentHorizontalValues.Center;
                        accumulated += score;
                    }

                    col++;
                }

                // Columna ACUMULADO: suma únicamente las tareas.
                var accumulatedCell = ws.Cell(endrow, col);
                accumulatedCell.Value = accumulated;
                accumulatedCell.Style.Font.Bold = true;
                accumulatedCell.Style.Fill.BackgroundColor =
                    XLColor.FromHtml(_theme.PrimaryColorLightestHex);
                accumulatedCell.Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;
                col++;

                // Columna EXAMEN: suma las actividades marcadas como examen.
                foreach (var exam in exams)
                {
                    if (gradesDict.TryGetValue(exam.AssignmentId, out var scoreValue))
                        examTotal += scoreValue ?? 0;
                }

                var examCell = ws.Cell(endrow, col);
                examCell.Value = examTotal;
                examCell.Style.Font.Bold = true;
                examCell.Style.Fill.BackgroundColor =
                    XLColor.FromHtml(_theme.AccentColorLightestHex);
                examCell.Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;
                col++;

                // TOTAL del parcial = acumulado de tareas + examen.
                double termTotal = accumulated + examTotal;
                var totalCell = ws.Cell(endrow, col);
                totalCell.Value = termTotal;
                totalCell.Style.Font.Bold = true;
                totalCell.Style.Fill.BackgroundColor =
                    XLColor.FromHtml(_theme.SurfaceColorHex);
                totalCell.Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;
                col++;

                finalGradeAccumulator += termTotal;
                termsParcial++;
            }

            // Nota Final
            var finalCell = ws.Cell(endrow, col);
            if (termsParcial > 0)
            {
                double finalGrade = finalGradeAccumulator / termsParcial;
                finalCell.Value = finalGrade;
                finalCell.Style.Font.Bold = true;
                finalCell.Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;

                if (finalGrade < 60)
                {
                    finalCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#dc3545");
                    finalCell.Style.Font.FontColor = XLColor.White;
                }
                else
                {
                    finalCell.Style.Font.FontColor = XLColor.FromHtml("#0d6efd");
                }
            }
            else
                finalCell.Value = string.Empty;

            endrow++;
        }
    }
}
