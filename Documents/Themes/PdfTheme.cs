using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace Asistencia.Documents.Themes
{
    public sealed class PdfTheme : DocumentBaseTheme
    {
        public TextStyle BodyTextStyle =>
            TextStyle.Default
            .FontFamily(FontFamily)
            .FontSize(BodyFontSize)
            .FontColor(TextColorHex);

        public TextStyle AccentTitleTextStyle =>
            TextStyle.Default
                .FontFamily(FontFamily)
                .FontSize(SectionTitleFontSize)
                .FontColor(AccentColorHex);

        public TextStyle SectionTitleStyle =>
            TextStyle.Default
                .FontFamily(FontFamily)
                .FontSize(SectionTitleFontSize)
                .Bold()
                .FontColor(PrimaryColorHex);

        public TextStyle DocumentTitleStyle =>
            TextStyle.Default
                .FontFamily(FontFamily)
                .FontSize(DocumentTitleFontSize)
                .Bold()
                .FontColor(PrimaryColorHex);
        public TextStyle TableHeaderTextStyle =>
            TextStyle.Default
                .FontFamily(FontFamily)
                .FontSize(BodyFontSize)
                .Bold()
                .FontColor("#FFFFFF");

        public IContainer TableHeaderCell(IContainer container)
        {
            return container
                .Background(PrimaryColorHex)
                .Border(1)
                .BorderColor(BorderColorHex)
                .PaddingHorizontal(5)
                .PaddingVertical(5)
                .AlignMiddle();
        }

        public IContainer TableBodyCell(IContainer container)
        {
            return container
                .BorderBottom(1)
                .BorderColor(BorderColorHex);
        }
        public IContainer TableGridCell(IContainer container)
        {
            return container
                .Border(1)
                .BorderColor(BorderColorHex)
                .PaddingHorizontal(3)
                .PaddingVertical(2)
                .MinHeight(18);
        }
        public IContainer ManualEntryCell(IContainer container)
        {
            return container
                .Background("#FFFFFF")
                .Border(1)
                .BorderColor(BorderColorHex)
                .PaddingHorizontal(3)
                .PaddingVertical(2)
                .MinHeight(18);
        }
        public IContainer InformationPanel(IContainer container)
        {
            return container
                .Background(SurfaceColorHex)
                .Border(1)
                .BorderColor(BorderColorHex)
                .Padding(8);
        }
    }
}
