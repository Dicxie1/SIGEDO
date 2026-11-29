using System.Text;

namespace Asistencia.Services.Analytics
{
    public class SseWriter
    {
        public static async Task SendAsync(Stream stream, string eventName, string text)
        {
            string base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
            string message = $"event: {eventName}\ndata:{base64}\n\n";
            var bytes = Encoding.UTF8.GetBytes(message);
            await stream.WriteAsync(bytes);
            await stream.FlushAsync();
        }
    }
}
