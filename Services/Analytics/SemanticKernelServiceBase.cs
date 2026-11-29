using Microsoft.SemanticKernel;

namespace Asistencia.Services.Analytics
{
    public abstract class SemanticKernelServiceBase
    {
        protected readonly Kernel KernelInstance;
        public SemanticKernelServiceBase(IConfiguration configuration)
        {
            string apiKey = configuration["GeminiOpenAiEndpoint:ApiKey"] ?? string.Empty;
            string modelId = configuration["GeminiOpenAiEndpoint:ModelId"] ?? "gemini-1.5-pro";
            string baseUrl = configuration["GeminiOpenAiEndpoint:BaseUrl"] ?? "http://localhost:11434/v1/";
            var customHttpClient = new HttpClient
            {
                BaseAddress = new Uri(baseUrl),
                Timeout = Timeout.InfiniteTimeSpan // Un timeout razonable de 15 minutos para respuestas largas
            };

            var kernelBuilder = Kernel.CreateBuilder();

            // Configuramos el cliente compatible con OpenAI (Gemini u Ollama)
            kernelBuilder.AddOpenAIChatCompletion(
                modelId: modelId,
                apiKey: apiKey,
                endpoint: new Uri(baseUrl),
                httpClient: customHttpClient
            );
            KernelInstance = kernelBuilder.Build();
        }
    }
}
