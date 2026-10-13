using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MarvimAssistant.Tests;

public sealed class ConfiguracaoDaIATests : IDisposable
{
    private readonly string _vault = Path.Combine(Path.GetTempPath(), "marvim-vault-" + Guid.NewGuid().ToString("N"));

    public ConfiguracaoDaIATests() => Directory.CreateDirectory(_vault);

    public void Dispose() => Directory.Delete(_vault, recursive: true);

    private IReadOnlyList<string> CheckStartup(Dictionary<string, string?> llm)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Telegram:BotToken"] = "123456:ABC-def_GHI",
            ["Telegram:AllowedUserId"] = "42",
            ["Vault:Path"] = _vault,
        };
        foreach (var (key, value) in llm)
            settings[$"Llm:{key}"] = value;

        return StartupConfigurationCheck.Validate(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
    }

    [Fact]
    public void Sem_chave_o_Marvim_sobe_mesmo_sem_nenhum_modelo()
    {
        Assert.Empty(CheckStartup([]));
    }

    [Fact]
    public void Sem_chave_com_os_modelos_do_appsettings_tambem_sobe()
    {
        Assert.Empty(CheckStartup(new() { ["ModeloVisao"] = "gpt-4o", ["ModeloTexto"] = "gpt-4o-mini", ["ModeloTranscricao"] = "whisper-1" }));
    }

    [Fact]
    public void Chave_com_os_tres_modelos_nao_tem_falhas()
    {
        Assert.Empty(CheckStartup(new() { ["ApiKey"] = "sk-teste", ["ModeloVisao"] = "v", ["ModeloTexto"] = "t", ["ModeloTranscricao"] = "w" }));
    }

    [Theory]
    [InlineData("ModeloVisao", "LLM_MODELO_VISAO")]
    [InlineData("ModeloTexto", "LLM_MODELO_TEXTO")]
    [InlineData("ModeloTranscricao", "LLM_MODELO_TRANSCRICAO")]
    public void Chave_com_um_modelo_vazio_falha_citando_a_variavel(string modeloVazio, string variavel)
    {
        var llm = new Dictionary<string, string?> { ["ApiKey"] = "sk-teste", ["ModeloVisao"] = "v", ["ModeloTexto"] = "t", ["ModeloTranscricao"] = "w" };
        llm[modeloVazio] = "  ";

        var failures = CheckStartup(llm);

        Assert.Single(failures);
        Assert.Contains(variavel, failures[0]);
    }

    [Fact]
    public void Chave_sem_nenhum_modelo_reporta_os_tres_de_uma_vez()
    {
        var failures = CheckStartup(new() { ["ApiKey"] = "sk-teste" });

        Assert.Equal(3, failures.Count);
    }

    [Fact]
    public void A_mensagem_de_falha_nunca_mostra_a_chave()
    {
        var failures = CheckStartup(new() { ["ApiKey"] = "sk-segredo-123" });

        Assert.DoesNotContain(failures, f => f.Contains("sk-segredo-123"));
    }

    // ----- O que o DI registra -----

    [Fact]
    public async Task Sem_chave_as_portas_de_IA_avisam_que_nao_estao_configuradas()
    {
        using var provider = new ServiceCollection().AddIA(new LlmOptions()).BuildServiceProvider();

        await Assert.ThrowsAsync<IANaoConfiguradaException>(() => provider.GetRequiredService<ILeitorDeRecibos>().LerAsync(new MemoryStream(), "image/jpeg", [], CancellationToken.None));
        await Assert.ThrowsAsync<IANaoConfiguradaException>(() => provider.GetRequiredService<ITranscricaoDeAudio>().TranscreverAsync(new MemoryStream(), "audio/ogg", CancellationToken.None));
        await Assert.ThrowsAsync<IANaoConfiguradaException>(() => provider.GetRequiredService<IInterpretacaoDeFala>().InterpretarAsync("oi", null, DateTimeOffset.UnixEpoch, CancellationToken.None));
    }

    [Fact]
    public void Com_chave_o_Recibo_a_transcricao_e_a_interpretacao_usam_os_adapters_da_IA_sem_chamar_a_rede()
    {
        var llm = new LlmOptions { ApiKey = "sk-teste", ModeloVisao = "v", ModeloTexto = "t", ModeloTranscricao = "w" };
        using var provider = new ServiceCollection().AddIA(llm).BuildServiceProvider();

        Assert.IsType<LeitorDeRecibosMeai>(provider.GetRequiredService<ILeitorDeRecibos>());
        Assert.IsType<TranscricaoDeAudioMeai>(provider.GetRequiredService<ITranscricaoDeAudio>());
        Assert.IsType<InterpretacaoDeFalaMeai>(provider.GetRequiredService<IInterpretacaoDeFala>());
    }

    [Fact]
    public void O_prazo_da_IA_e_de_60_segundos()
    {
        Assert.Equal(TimeSpan.FromSeconds(60), IAServiceCollectionExtensions.Timeout);
    }
}
