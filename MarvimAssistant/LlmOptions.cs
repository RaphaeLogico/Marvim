using Microsoft.Extensions.Options;

namespace MarvimAssistant;

/// <summary>
/// A configuração da IA (OpenAI): a chave e o modelo de cada tarefa. Tudo é opcional: sem <see cref="ApiKey"/> o Marvim sobe sem os
/// recursos de IA (ADR 0002). Os nomes dos modelos nunca ficam no código.
/// </summary>
public sealed class LlmOptions
{
    public const string Section = "Llm";

    /// <summary>A chave da API (<c>OPENAI_API_KEY</c> ou <c>LLM_API_KEY</c>). Vazia desliga os recursos de IA.</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>O modelo que lê a foto do Recibo (<c>LLM_MODELO_VISAO</c>): precisa aceitar imagem e saída estruturada.</summary>
    public string ModeloVisao { get; set; } = "";

    /// <summary>O modelo que interpreta a fala (<c>LLM_MODELO_TEXTO</c>).</summary>
    public string ModeloTexto { get; set; } = "";

    /// <summary>O modelo que transcreve o áudio (<c>LLM_MODELO_TRANSCRICAO</c>).</summary>
    public string ModeloTranscricao { get; set; } = "";

    /// <summary>Há chave de API: os recursos de IA estão ligados.</summary>
    public bool Configurada => !string.IsNullOrWhiteSpace(ApiKey);
}

public sealed class LlmOptionsValidator : IValidateOptions<LlmOptions>
{
    public ValidateOptionsResult Validate(string? name, LlmOptions options)
    {
        if (!options.Configurada)
            return ValidateOptionsResult.Success;

        var failures = new List<string>();
        if (string.IsNullOrWhiteSpace(options.ModeloVisao))
            failures.Add("Falta o modelo de visão: defina LLM_MODELO_VISAO no .env (ou Llm:ModeloVisao no appsettings).");

        if (string.IsNullOrWhiteSpace(options.ModeloTexto))
            failures.Add("Falta o modelo de texto: defina LLM_MODELO_TEXTO no .env (ou Llm:ModeloTexto no appsettings).");

        if (string.IsNullOrWhiteSpace(options.ModeloTranscricao))
            failures.Add("Falta o modelo de transcrição: defina LLM_MODELO_TRANSCRICAO no .env (ou Llm:ModeloTranscricao no appsettings).");

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
