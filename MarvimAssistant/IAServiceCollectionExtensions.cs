using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using OpenAI;

namespace MarvimAssistant;

/// <summary>Registra as portas de IA (ADR 0002): os adapters do Gemini ou da OpenAI com chave, ou as portas "não configurado" sem ela.</summary>
public static class IAServiceCollectionExtensions
{
    /// <summary>O prazo de uma chamada à IA, de ponta a ponta. Separado dos 45 s do Long Polling do Telegram.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    /// <param name="handler">O transporte HTTP das chamadas; só os testes o trocam, para ver o que o SDK realmente envia sem usar a rede.</param>
    public static IServiceCollection AddIA(this IServiceCollection services, LlmOptions llm, HttpMessageHandler? handler = null)
    {
        if (!llm.Configurada)
        {
            services.AddSingleton<IASemConfiguracao>();
            services.AddSingleton<ILeitorDeRecibos>(sp => sp.GetRequiredService<IASemConfiguracao>());
            services.AddSingleton<ITranscricaoDeAudio>(sp => sp.GetRequiredService<IASemConfiguracao>());
            services.AddSingleton<IInterpretacaoDeFala>(sp => sp.GetRequiredService<IASemConfiguracao>());
            return services;
        }

        if (!llm.UsaOpenAI)
        {
            var http = new HttpClient(handler ?? new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(10) }) { Timeout = Timeout };
            var gemini = new GeminiCliente(http, llm.ApiKey);
            services.AddSingleton<ILeitorDeRecibos>(new LeitorDeRecibosGemini(gemini, llm.ModeloVisao));
            services.AddSingleton<IInterpretacaoDeFala>(new InterpretacaoDeFalaGemini(gemini, llm.ModeloTexto));
            services.AddSingleton<ITranscricaoDeAudio>(new TranscricaoDeAudioGemini(gemini, llm.ModeloTranscricao));
            return services;
        }

        var openAi = CreateClient(llm.ApiKey, handler);
        services.AddSingleton<ILeitorDeRecibos>(new LeitorDeRecibosMeai(openAi.GetChatClient(llm.ModeloVisao).AsIChatClient()));
        services.AddSingleton<IInterpretacaoDeFala>(new InterpretacaoDeFalaMeai(openAi.GetChatClient(llm.ModeloTexto).AsIChatClient()));
#pragma warning disable MEAI001 // ISpeechToTextClient ainda é experimental no Microsoft.Extensions.AI (ADR 0002).
        services.AddSingleton<ITranscricaoDeAudio>(new TranscricaoDeAudioMeai(openAi.GetAudioClient(llm.ModeloTranscricao).AsISpeechToTextClient()));
#pragma warning restore MEAI001
        return services;
    }

    /// <summary>
    /// O cliente da OpenAI com um <see cref="HttpClient"/> próprio e o prazo de <see cref="Timeout"/>. As retentativas do próprio SDK
    /// ficam desligadas: quem tenta de novo é o Marvim (<see cref="Retentativa"/>), para o prazo total ser previsível.
    /// </summary>
    private static OpenAIClient CreateClient(string apiKey, HttpMessageHandler? handler)
    {
        var http = new HttpClient(handler ?? new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(10) }) { Timeout = Timeout };
        return new OpenAIClient(
            new ApiKeyCredential(apiKey),
            new OpenAIClientOptions
            {
                Transport = new HttpClientPipelineTransport(http),
                NetworkTimeout = Timeout,
                RetryPolicy = new ClientRetryPolicy(maxRetries: 0),
            });
    }
}
