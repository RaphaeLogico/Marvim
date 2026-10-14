using Microsoft.Extensions.DependencyInjection;

namespace MarvimAssistant.Tests;

/// <summary>
/// Os adapters contra a API de verdade, para validar à mão a qualidade da leitura e da transcrição. Ficam pulados em qualquer rodada
/// normal (ver <see cref="FactComIAAttribute"/>). Para rodar:
/// <c>MARVIM_TESTES_COM_IA=1 LLM_API_KEY=… MARVIM_TESTE_RECIBO=C:\caminho\recibo.jpg MARVIM_TESTE_AUDIO=C:\caminho\voz.ogg dotnet test --filter AdaptersComIAReal</c>.
/// O provedor vem de <c>LLM_PROVEDOR</c> (padrão: gemini) e os modelos de <c>LLM_MODELO_*</c> ou, se faltarem, dos padrões do provedor.
/// </summary>
public sealed class AdaptersComIARealTests
{
    private static ServiceProvider Provider()
    {
        var llm = new LlmOptions
        {
            Provedor = Environment.GetEnvironmentVariable("LLM_PROVEDOR") ?? LlmOptions.Gemini,
            ApiKey = Environment.GetEnvironmentVariable("LLM_API_KEY") ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY")!,
            ModeloVisao = Environment.GetEnvironmentVariable("LLM_MODELO_VISAO") ?? "",
            ModeloTexto = Environment.GetEnvironmentVariable("LLM_MODELO_TEXTO") ?? "",
            ModeloTranscricao = Environment.GetEnvironmentVariable("LLM_MODELO_TRANSCRICAO") ?? "",
        }.ComPadroes();
        return new ServiceCollection().AddIA(llm).BuildServiceProvider();
    }

    [FactComIA]
    public async Task Le_um_recibo_de_verdade()
    {
        var path = Environment.GetEnvironmentVariable("MARVIM_TESTE_RECIBO");
        Assert.True(File.Exists(path), "Defina MARVIM_TESTE_RECIBO com o caminho de uma foto de recibo (.jpg ou .png).");
        using var provider = Provider();
        await using var foto = File.OpenRead(path);
        var mime = Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg";

        var leitura = await provider.GetRequiredService<ILeitorDeRecibos>().LerAsync(foto, mime, ["arroz", "leite", "café", "sal"], CancellationToken.None);

        Assert.True(leitura.Legivel, leitura.Motivo);
        Assert.NotEmpty(leitura.Casadas.Cast<object>().Concat(leitura.Extras));
        Assert.True(leitura.TotalCentimos > 0);
    }

    [FactComIA]
    public async Task Transcreve_uma_mensagem_de_voz_de_verdade()
    {
        var path = Environment.GetEnvironmentVariable("MARVIM_TESTE_AUDIO");
        Assert.True(File.Exists(path), "Defina MARVIM_TESTE_AUDIO com o caminho de uma mensagem de voz (.ogg).");
        using var provider = Provider();
        await using var audio = File.OpenRead(path);

        var texto = await provider.GetRequiredService<ITranscricaoDeAudio>().TranscreverAsync(audio, "audio/ogg", CancellationToken.None);

        Assert.False(string.IsNullOrWhiteSpace(texto));
    }
}
