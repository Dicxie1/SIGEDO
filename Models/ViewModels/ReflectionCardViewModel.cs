namespace Asistencia.Models.ViewModels
{
    public class ReflectionCardViewModel
    {
        public string Title { get; set; } = string.Empty;

        public string Icon { get; set; } = string.Empty;

        public string Color { get; set; } = "primary";

        public string Placeholder { get; set; } = string.Empty;

        public string PropertyName { get; set; } = string.Empty;

        public string? Value { get; set; }
    }
}
