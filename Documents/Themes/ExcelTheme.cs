using ClosedXML.Excel;
using DocumentFormat.OpenXml.Spreadsheet;
namespace Asistencia.Documents.Themes
{
    public sealed class ExcelTheme : DocumentBaseTheme 
    {
        public void ApplyDefaultTitle(IXLRange range)
        {
            range.Style.Font.Bold = true;
            range.Style.Font.FontName = FontFamily;
            range.Style.Font.FontColor = XLColor.FromHtml(PrimaryColorHex);
            range.Style.Font.FontSize = DocumentTitleFontSize;
        }
        public void ApplyTitle(IXLRange range)
        {
            range.Style.Fill.BackgroundColor =
                XLColor.FromHtml(PrimaryColorHex);
            range.Style.Font.FontColor = XLColor.White;
            range.Style.Font.FontName = FontFamily;
            range.Style.Font.Bold = true;

            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }
        public void ApplySectionHeader(IXLRange range)
        {
            range.Style.Fill.BackgroundColor = XLColor.FromHtml(AccentColorHex);
            range.Style.Font.FontColor = XLColor.White;
            range.Style.Font.FontName = FontFamily;
            range.Style.Font.FontSize = SectionTitleFontSize;
            range.Style.Font.Bold = true;

            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            range.Style.Border.BottomBorder = XLBorderStyleValues.Thin;

            range.Style.Border.BottomBorderColor =
                XLColor.FromHtml(BorderColorHex);
        }
        public void ApplySectionAccentHeader(IXLRange range)
        {
            range.Style.Font.FontName = FontFamily;
            range.Style.Font.FontSize = SectionTitleFontSize;
            range.Style.Font.Bold = true;
            range.Style.Font.FontColor = XLColor.FromHtml(AccentColorHex);
        }
        public void ApplyTableHeader(IXLRange range)
        {
            range.Style.Fill.BackgroundColor = XLColor.FromHtml(PrimaryColorLightestHex);
            range.Style.Font.FontColor = XLColor.FromHtml(PrimaryColorHex);
            range.Style.Font.FontName = FontFamily;
            range.Style.Font.FontSize = BodyFontSize;
            range.Style.Font.Bold = true;

            range.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;
            range.Style.Alignment.Vertical =
                XLAlignmentVerticalValues.Center;
            range.Style.Alignment.WrapText = true;
            range.Style.Border.OutsideBorder =
                XLBorderStyleValues.Thin;
            range.Style.Border.OutsideBorderColor =
                XLColor.FromHtml(BorderColorHex);

        }
        public void ApplyExamHeader(IXLRange range)
        {
            ApplyTableHeader(range);
            range.Style.Fill.BackgroundColor = XLColor.FromHtml(AccentColorLightestHex);
            range.Style.Font.FontColor = XLColor.FromHtml(AccentColorDarkestHex);
        }
        public void ApplyTermTotalHeader(IXLRange range)
        {
            range.Style.Fill.BackgroundColor = XLColor.FromHtml(PrimaryColorHex);
            range.Style.Font.FontColor = XLColor.White;
            range.Style.Font.FontName = FontFamily;
            range.Style.Font.FontSize = BodyFontSize;
            range.Style.Font.Bold = true;
            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Bottom;
            range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            range.Style.Border.OutsideBorderColor = XLColor.FromHtml(BorderColorHex);
        }
        public void ApplyGreenTableHeader(IXLRange range)
        {
            range.Style.Fill.BackgroundColor = XLColor.FromHtml(ForestGreenColorHex);
            range.Style.Font.FontColor = XLColor.White;
            range.Style.Font.FontName = FontFamily;
            range.Style.Font.FontSize = BodyFontSize;
            range.Style.Font.Bold = true;
            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Bottom;
            range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            range.Style.Border.OutsideBorderColor = XLColor.FromHtml(BorderColorHex);
        }
        public void ApplyTableBody(IXLRange range)
        {
            range.Style.Font.FontColor =
            XLColor.FromHtml(TextColorHex);

            range.Style.Font.FontName = FontFamily;
            range.Style.Font.FontSize = BodyFontSize;

            range.Style.Alignment.Vertical =
                XLAlignmentVerticalValues.Center;

            range.Style.Border.BottomBorder =
                XLBorderStyleValues.Thin;

            range.Style.Border.BottomBorderColor =
                XLColor.FromHtml(BorderColorHex);
        }
        public void ApplyMutedText(IXLRange range)
        {
            range.Style.Font.FontColor =
                XLColor.FromHtml(MutedColorHex);

            range.Style.Font.FontName = FontFamily;
            range.Style.Font.FontSize = BodyFontSize;
        }
    }
}
