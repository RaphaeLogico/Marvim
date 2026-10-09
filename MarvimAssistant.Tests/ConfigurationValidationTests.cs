using MarvimAssistant;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace MarvimAssistant.Tests;

public sealed class ConfigurationValidationTests : IDisposable
{
    private readonly string _vault;

    public ConfigurationValidationTests()
    {
        _vault = Path.Combine(Path.GetTempPath(), "marvim-vault-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_vault);
    }

    public void Dispose()
    {
        if (Directory.Exists(_vault))
            Directory.Delete(_vault, recursive: true);
    }

    private static ValidateOptionsResult ValidateTelegram(string botToken, long allowedUserId) =>
        new TelegramOptionsValidator().Validate(null, new TelegramOptions { BotToken = botToken, AllowedUserId = allowedUserId });

    private static ValidateOptionsResult ValidateVault(string path) =>
        new VaultOptionsValidator().Validate(null, new VaultOptions { Path = path });

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Token_ausente_falha_citando_o_token(string token)
    {
        var result = ValidateTelegram(token, allowedUserId: 42);

        Assert.True(result.Failed);
        Assert.Contains("TELEGRAM_BOT_TOKEN", string.Join(' ', result.Failures!));
    }

    [Theory]
    [InlineData("sem-dois-pontos")]
    [InlineData("\"123456:ABC\"")]
    [InlineData("123456:AB C")]
    public void Token_fora_do_formato_falha_citando_o_token(string token)
    {
        var result = ValidateTelegram(token, allowedUserId: 42);

        Assert.True(result.Failed);
        Assert.Contains("TELEGRAM_BOT_TOKEN", string.Join(' ', result.Failures!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void User_id_ausente_ou_invalido_falha_citando_o_user_id(long userId)
    {
        var result = ValidateTelegram("123456:ABC-def_GHI", userId);

        Assert.True(result.Failed);
        Assert.Contains("TELEGRAM_ALLOWED_USER_ID", string.Join(' ', result.Failures!));
    }

    [Fact]
    public void Configuracao_do_Telegram_valida_passa()
    {
        var result = ValidateTelegram("123456:ABC-def_GHI", allowedUserId: 42);

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("https://rapha.github.io/marvim-miniapp/")]
    [InlineData("https://rapha.github.io/marvim-miniapp/index.html?tema=escuro")]
    public void Url_do_Mini_App_ausente_ou_https_valida_passa(string? url)
    {
        var result = new TelegramOptionsValidator().Validate(
            null, new TelegramOptions { BotToken = "123456:ABC-def_GHI", AllowedUserId = 42, MiniAppUrl = url });

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("http://rapha.github.io/marvim-miniapp/")] // o Telegram só abre Mini App em HTTPS
    [InlineData("rapha.github.io/marvim-miniapp")]
    [InlineData("/marvim-miniapp/index.html")]
    [InlineData("\"https://rapha.github.io/marvim-miniapp/\"")]
    [InlineData("https://rapha.github.io/marvim miniapp/")]
    [InlineData("ftp://rapha.github.io/marvim-miniapp/")]
    [InlineData("https://rapha.github.io/marvim-miniapp/#topo")] // o id do Lembrete vai depois, na query
    public void Url_do_Mini_App_que_nao_e_https_falha_citando_a_url(string url)
    {
        var result = new TelegramOptionsValidator().Validate(
            null, new TelegramOptions { BotToken = "123456:ABC-def_GHI", AllowedUserId = 42, MiniAppUrl = url });

        Assert.True(result.Failed);
        Assert.Contains("TELEGRAM_MINIAPP_URL", string.Join(' ', result.Failures!));
    }

    [Fact]
    public void Url_do_Mini_App_invalida_impede_a_partida_junto_com_as_outras_falhas()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Telegram:BotToken"] = "123456:ABC-def_GHI",
            ["Telegram:AllowedUserId"] = "42",
            ["Telegram:MiniAppUrl"] = "http://inseguro.example/",
            ["Vault:Path"] = _vault,
        };

        var failures = StartupConfigurationCheck.Validate(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());

        Assert.Single(failures, f => f.Contains("TELEGRAM_MINIAPP_URL"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Caminho_do_Vault_vazio_falha_citando_o_caminho(string path)
    {
        var result = ValidateVault(path);

        Assert.True(result.Failed);
        Assert.Contains("OBSIDIAN_VAULT_PATH", string.Join(' ', result.Failures!));
    }

    [Fact]
    public void Vault_inexistente_falha_citando_o_caminho_e_nao_cria_a_pasta()
    {
        var missing = Path.Combine(_vault, "nao-existe");

        var result = ValidateVault(missing);

        Assert.True(result.Failed);
        Assert.Contains(missing, string.Join(' ', result.Failures!));
        Assert.False(Directory.Exists(missing));
    }

    [Fact]
    public void Vault_existente_passa()
    {
        var result = ValidateVault(_vault);

        Assert.True(result.Succeeded);
    }

    private IReadOnlyList<string> CheckStartup(
        string? token = "123456:ABC-def_GHI", string? userId = "42", string? vaultPath = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Telegram:BotToken"] = token,
            ["Telegram:AllowedUserId"] = userId,
            ["Vault:Path"] = vaultPath ?? _vault,
        };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        return StartupConfigurationCheck.Validate(configuration);
    }

    [Fact]
    public void Configuracao_completa_e_valida_nao_tem_falhas()
    {
        Assert.Empty(CheckStartup());
    }

    [Fact]
    public void Varios_problemas_sao_reportados_de_uma_vez()
    {
        var failures = CheckStartup(token: "", vaultPath: Path.Combine(_vault, "nao-existe"));

        Assert.Contains(failures, f => f.Contains("TELEGRAM_BOT_TOKEN"));
        Assert.Contains(failures, f => f.Contains("nao-existe"));
    }

    [Fact]
    public void User_id_nao_numerico_falha_citando_o_user_id()
    {
        var failures = CheckStartup(userId: "abc");

        Assert.Contains(failures, f => f.Contains("TELEGRAM_ALLOWED_USER_ID"));
    }

    [Fact]
    public void Configuracao_ausente_falha_em_vez_de_lancar_excecao()
    {
        var empty = new ConfigurationBuilder().Build();

        var failures = StartupConfigurationCheck.Validate(empty);

        Assert.Contains(failures, f => f.Contains("TELEGRAM_BOT_TOKEN"));
        Assert.Contains(failures, f => f.Contains("TELEGRAM_ALLOWED_USER_ID"));
        Assert.Contains(failures, f => f.Contains("OBSIDIAN_VAULT_PATH"));
    }
}
