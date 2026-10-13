using Microsoft.Extensions.Time.Testing;

namespace MarvimAssistant.Tests;

public sealed class ConfirmacoesStoreTests
{
    private sealed record OutraConfirmacao(DateTimeOffset CriadaEm) : Confirmacao(CriadaEm);

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 8, 13, 32, 5, TimeSpan.Zero));

    private ConfirmacaoDeRecibo Recibo(string anexo = "Anexos/Recibo.jpg") =>
        new(_clock.GetUtcNow(), TipoDeLista.Semana, 1791466325, anexo, ["arroz"], LeituraDoRecibo.Ilegivel("x"));

    [Fact]
    public void Guarda_e_devolve_pela_mensagem()
    {
        var store = new ConfirmacoesStore(_clock);
        var recibo = Recibo();

        store.Guardar(10, recibo);

        Assert.Same(recibo, store.Obter<ConfirmacaoDeRecibo>(10));
        Assert.Null(store.Obter<ConfirmacaoDeRecibo>(11));
    }

    [Fact]
    public void Guardar_de_novo_para_a_mesma_mensagem_substitui()
    {
        var store = new ConfirmacoesStore(_clock);
        store.Guardar(10, Recibo("Anexos/a.jpg"));

        store.Guardar(10, Recibo("Anexos/b.jpg"));

        Assert.Equal("Anexos/b.jpg", store.Obter<ConfirmacaoDeRecibo>(10)!.Anexo);
    }

    [Fact]
    public void Remover_tira_a_Confirmacao_e_diz_se_havia()
    {
        var store = new ConfirmacoesStore(_clock);
        store.Guardar(10, Recibo());

        Assert.True(store.Remover(10));
        Assert.False(store.Remover(10));
        Assert.Null(store.Obter<ConfirmacaoDeRecibo>(10));
    }

    [Fact]
    public void Pedir_com_o_tipo_errado_nao_devolve_nada_e_nao_remove()
    {
        var store = new ConfirmacoesStore(_clock);
        store.Guardar(10, new OutraConfirmacao(_clock.GetUtcNow()));

        Assert.Null(store.Obter<ConfirmacaoDeRecibo>(10));
        Assert.NotNull(store.Obter<OutraConfirmacao>(10));
    }

    [Fact]
    public void Expira_em_24_horas_exatas()
    {
        var store = new ConfirmacoesStore(_clock);
        store.Guardar(10, Recibo());

        _clock.Advance(ConfirmacoesStore.Validade - TimeSpan.FromSeconds(1));
        Assert.NotNull(store.Obter<ConfirmacaoDeRecibo>(10));

        _clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(store.Obter<ConfirmacaoDeRecibo>(10));
    }

    [Fact]
    public void Guardar_descarta_as_expiradas_e_mantem_as_vivas()
    {
        var store = new ConfirmacoesStore(_clock);
        store.Guardar(1, Recibo());
        _clock.Advance(TimeSpan.FromHours(23));
        store.Guardar(2, Recibo());
        _clock.Advance(TimeSpan.FromHours(2)); // a 1 tem 25 h, a 2 tem 2 h

        store.Guardar(3, Recibo());

        Assert.Null(store.Obter<ConfirmacaoDeRecibo>(1));
        Assert.NotNull(store.Obter<ConfirmacaoDeRecibo>(2));
        Assert.NotNull(store.Obter<ConfirmacaoDeRecibo>(3));
    }

    [Fact]
    public async Task E_seguro_entre_threads()
    {
        var store = new ConfirmacoesStore(_clock);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(t => Task.Run(() =>
        {
            for (var i = 0; i < 500; i++)
            {
                store.Guardar(t * 1000 + i, Recibo());
                Assert.NotNull(store.Obter<ConfirmacaoDeRecibo>(t * 1000 + i));
                store.Remover(t * 1000 + i);
            }
        })));
    }
}
