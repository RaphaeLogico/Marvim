using Microsoft.Extensions.Options;

namespace MarvimAssistant;

/// <summary>
/// A configuração da IA: o provedor (Gemini ou OpenAI), a chave e o modelo de cada tarefa. Tudo é opcional: sem <see cref="ApiKey"/> o
/// Marvim sobe sem os recursos de IA (ADR 0002). Os modelos têm um padrão por provedor (<see cref="ComPadroes"/>) e se trocam no .env.
/// </summary>
public sealed class LlmOptions
{
    public const string Section = "Llm";

    public const string Gemini = "gemini";
    public const string OpenAI = "openai";

    /// <summary>O provedor da IA (<c>LLM_PROVEDOR</c>): <c>gemini</c> (o padrão) ou <c>openai</c>.</summary>
    public string Provedor { get; set; } = Gemini;

    /// <summary>A chave da API (<c>LLM_API_KEY</c>, ou <c>OPENAI_API_KEY</c>). Vazia desliga os recursos de IA.</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>O modelo que lê a foto do Recibo (<c>LLM_MODELO_VISAO</c>): precisa aceitar imagem e saída estruturada.</summary>
    public string ModeloVisao { get; set; } = "";

    /// <summary>O modelo que interpreta a fala (<c>LLM_MODELO_TEXTO</c>).</summary>
    public string ModeloTexto { get; set; } = "";

    /// <summary>O modelo que transcreve o áudio (<c>LLM_MODELO_TRANSCRICAO</c>).</summary>
    public string ModeloTranscricao { get; set; } = "";

    /// <summary>Há chave de API: os recursos de IA estão ligados.</summary>
    public bool Configurada => !string.IsNullOrWhiteSpace(ApiKey);

    public bool UsaOpenAI => string.Equals(Provedor?.Trim(), OpenAI, StringComparison.OrdinalIgnoreCase);

    public bool ProvedorConhecido => UsaOpenAI || string.Equals(Provedor?.Trim(), Gemini, StringComparison.OrdinalIgnoreCase);

    /// <summary>Preenche com o padrão do provedor os modelos que o .env deixou em branco.</summary>
    public LlmOptions ComPadroes()
    {
        var (visao, texto, transcricao) = UsaOpenAI
            ? ("gpt-4o", "gpt-4o-mini", "whisper-1")
            : ("gemini-2.5-flash", "gemini-2.5-flash", "gemini-2.5-flash");
        if (string.IsNullOrWhiteSpace(ModeloVisao)) ModeloVisao = visao;
        if (string.IsNullOrWhiteSpace(ModeloTexto)) ModeloTexto = texto;
        if (string.IsNullOrWhiteSpace(ModeloTranscricao)) ModeloTranscricao = transcricao;
        return this;
    }
}

public sealed class LlmOptionsValidator : IValidateOptions<LlmOptions>
{
    public ValidateOptionsResult Validate(string? name, LlmOptions options)
    {
        if (!options.Configurada)
            return ValidateOptionsResult.Success;

        var failures = new List<string>();
        if (!options.ProvedorConhecido)
            failures.Add($"O provedor de IA \"{options.Provedor}\" não existe: use LLM_PROVEDOR=gemini ou LLM_PROVEDOR=openai.");

        if (string.IsNullOrWhiteSpace(options.ModeloVisao))
            failures.Add("Falta o modelo de visão: defina LLM_MODELO_VISAO no .env (ou Llm:ModeloVisao no appsettings).");

        if (string.IsNullOrWhiteSpace(options.ModeloTexto))
            failures.Add("Falta o modelo de texto: defina LLM_MODELO_TEXTO no .env (ou Llm:ModeloTexto no appsettings).");

        if (string.IsNullOrWhiteSpace(options.ModeloTranscricao))
            failures.Add("Falta o modelo de transcrição: defina LLM_MODELO_TRANSCRICAO no .env (ou Llm:ModeloTranscricao no appsettings).");

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
