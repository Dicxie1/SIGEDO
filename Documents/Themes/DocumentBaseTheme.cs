namespace Asistencia.Documents.Themes
{
    public abstract class DocumentBaseTheme
    {
        /* Colors */
        // Blue
        public virtual string PrimaryColorHex { get; } = "#003876";
        public virtual string PrimaryColorLightestHex { get; } = "#E6EBF1";
        public virtual string PrimaryColorLighterHex { get; } = "#CCD7E4";
        public virtual string PrimaryColorLightHex { get; } = "#809BBC";
        public virtual string PrimaryColorDarkHex { get; } = "#002D5E";
        public virtual string PrimaryColorDarkestHex { get; } = "#002247";
        //Accent
        public virtual string AccentColorHex { get; } = "#F7931E";
        public virtual string AccentColorLightestHex { get; } = "#FEF4E9";
        public virtual string AccentColorLighterHex { get; } = "#FCE3C7";
        public virtual string AccentColorLightHex { get; } = "#FBC78F";
        public virtual string AccentColorDarkHex { get; } = "#C67518";
        public virtual string AccentColorDarkestHex { get; } = "#94580C";
        // Green 
        public virtual string ForestGreenColorHex { get; } = "#228B22";
        public virtual string ForestGreenLightestHex { get; } = "#E9F3E9";
        public virtual string ForestGreenLighterHex { get; } = "#D3E8D3";
        public virtual string ForestGreenLightHex { get; } = "#91C591";
        public virtual string ForestGreenDarkHex { get; } = "#1B6F1B";
        public virtual string ForestGreenDarkestHex { get; } = "#145314";

        // Yellow
        public virtual string YellowColorHex { get; } = "#FEE500";
        public virtual string YellowLightestHex { get; } = "#FFFBDA";
        public virtual string YellowLighterHex { get; } = "#FEF599";
        public virtual string YellowLightHex { get; } = "#FFED4D";
        public virtual string YellowDarkHex { get; } = "#D8C300";
        public virtual string YellowDarkestHex { get; } = "#A59500";

        public virtual string TextColorHex { get; } = "#334155";
        public virtual string MutedColorHex { get; } = "#64748B";
        public virtual string BorderColorHex { get; } = "#D1D5DB";
        public virtual string SurfaceColorHex { get; } = "#F8FAFC";
        /* Font*/
        public virtual string FontFamily { get; } = "Arial";
        public virtual float BodyFontSize { get; } = 9f;
        public virtual float SectionTitleFontSize { get; } = 12f;
        public virtual float DocumentTitleFontSize { get; } = 18f;
        protected  static string RemoveHexPrefix( string hexColor)
        {
            return hexColor.TrimStart('#');
        }
    }
}
