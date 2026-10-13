namespace MarvimAssistant.Tests;

/// <summary>A reescrita do texto da lista por <see cref="ChecklistDeCompras.Reconcile"/>, sem Telegram nem disco.</summary>
public sealed class ChecklistDeComprasReciboTests
{
    private const string Cabecalho = "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-08T14:32:05+01:00\n---\n\n";
    private const string Anexo = "Anexos/Recibo 2026-10-13.jpg";
    private static readonly DateTimeOffset Agora = new(2026, 10, 13, 19, 42, 0, TimeSpan.FromHours(1));

    private static LeituraDoRecibo Leitura(CompraCasada[] casadas, CompraExtra[]? extras = null, long? total = null)
    {
        extras ??= [];
        var soma = casadas.Sum(c => c.ValorCentimos) + extras.Sum(e => e.ValorCentimos);
        return new LeituraDoRecibo(true, null, casadas, extras, 0, soma, total ?? soma, false);
    }

    private static (string Text, ResultadoDaConciliacao Resultado) Reconcile(string text, string[] pendentes, LeituraDoRecibo leitura) =>
        ChecklistDeCompras.Reconcile(text, pendentes, leitura, Anexo, Agora);

    private const string Bloco =
        "\n## Recibos\n\n### 13/10/2026 19:42 · 8,77 €\n![[Anexos/Recibo 2026-10-13.jpg]]\n";

    [Fact]
    public void Marca_os_casados_com_o_valor_acrescenta_os_extras_marcados_e_cria_o_bloco_de_Recibos()
    {
        var text = Cabecalho + "- [ ] arroz\n- [ ] leite\n- [ ] café\n- [ ] sal\n";
        var leitura = Leitura([new CompraCasada(0, 249), new CompraCasada(2, 410)], [new CompraExtra("chocolate", 129)], total: 877);

        var (novo, resultado) = Reconcile(text, ["arroz", "leite", "café", "sal"], leitura);

        Assert.Equal(
            Cabecalho + "- [x] arroz · 2,49 €\n- [ ] leite\n- [x] café · 4,10 €\n- [ ] sal\n- [x] chocolate · 1,29 €\n" + Bloco,
            novo);
        Assert.Equal(new ResultadoDaConciliacao(true, 2, 1, ["leite", "sal"], false).Faltaram, resultado.Faltaram);
        Assert.Equal(2, resultado.Comprados);
        Assert.Equal(1, resultado.Extras);
        Assert.False(resultado.ListaConcluida);
    }

    [Fact]
    public void Sem_pendentes_a_lista_esta_concluida()
    {
        var text = Cabecalho + "- [ ] arroz\n- [x] pão\n";

        var (novo, resultado) = Reconcile(text, ["arroz"], Leitura([new CompraCasada(0, 249)], total: 877));

        Assert.Equal(Cabecalho + "- [x] arroz · 2,49 €\n- [x] pão\n" + Bloco, novo);
        Assert.True(resultado.ListaConcluida);
        Assert.Empty(resultado.Faltaram);
    }

    [Fact]
    public void Segundo_Recibo_acumula_no_bloco_e_os_extras_entram_antes_dele()
    {
        var text = Cabecalho + "- [x] arroz · 2,49 €\n- [ ] leite\n" + Bloco;

        var (novo, resultado) = Reconcile(text, ["leite"], Leitura([new CompraCasada(0, 89)], [new CompraExtra("pão", 150)], total: 877));

        Assert.Equal(
            Cabecalho + "- [x] arroz · 2,49 €\n- [x] leite · 0,89 €\n- [x] pão · 1,50 €\n" + Bloco + "\n### 13/10/2026 19:42 · 8,77 €\n![[Anexos/Recibo 2026-10-13.jpg]]\n",
            novo);
        Assert.True(resultado.ListaConcluida);
    }

    [Fact]
    public void Item_ja_marcado_sem_valor_so_ganha_o_valor()
    {
        var text = Cabecalho + "- [x] arroz\n- [ ] leite\n";

        var (novo, resultado) = Reconcile(text, ["arroz", "leite"], Leitura([new CompraCasada(0, 249)], total: 877));

        // O usuário marcou o arroz no celular antes de confirmar: ele só ganha o valor.
        Assert.StartsWith(Cabecalho + "- [x] arroz · 2,49 €\n- [ ] leite\n", novo);
        Assert.Equal(1, resultado.Comprados);
        Assert.Equal(["leite"], resultado.Faltaram);
    }

    [Fact]
    public void Item_ja_marcado_com_valor_de_outro_Recibo_vira_um_Item_novo()
    {
        var text = Cabecalho + "- [x] arroz · 2,00 €\n- [ ] leite\n";

        var (novo, resultado) = Reconcile(text, ["arroz"], Leitura([new CompraCasada(0, 249)], total: 877));

        Assert.StartsWith(Cabecalho + "- [x] arroz · 2,00 €\n- [ ] leite\n- [x] arroz · 2,49 €\n", novo);
        Assert.Equal(0, resultado.Comprados);
        Assert.Equal(1, resultado.Extras);
    }

    [Fact]
    public void Item_que_sumiu_da_lista_entra_como_extra_com_o_nome_da_lista()
    {
        var text = Cabecalho + "- [ ] leite\n";

        var (novo, resultado) = Reconcile(text, ["arroz", "leite"], Leitura([new CompraCasada(0, 249)], total: 877));

        Assert.StartsWith(Cabecalho + "- [ ] leite\n- [x] arroz · 2,49 €\n", novo);
        Assert.Equal(0, resultado.Comprados);
        Assert.Equal(1, resultado.Extras);
        Assert.Equal(["leite"], resultado.Faltaram);
    }

    [Fact]
    public void Acha_o_Item_pelo_texto_mesmo_que_ele_tenha_mudado_de_lugar_ou_de_maiusculas()
    {
        var text = Cabecalho + "- [ ] sal\n- [ ] Café\n- [ ] arroz\n";

        var (novo, _) = Reconcile(text, ["arroz", "cafe"], Leitura([new CompraCasada(0, 249), new CompraCasada(1, 410)], total: 877));

        Assert.StartsWith(Cabecalho + "- [ ] sal\n- [x] Café · 4,10 €\n- [x] arroz · 2,49 €\n", novo);
    }

    [Fact]
    public void Preserva_CRLF_texto_solto_e_propriedades_do_usuario()
    {
        var text = ("---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-08T14:32:05+01:00\nfavorita: sim\n---\n\nLembrar do cupom\n- [ ] arroz\n- \n- [ ] sal\n")
            .Replace("\n", "\r\n");

        var (novo, _) = Reconcile(text, ["arroz", "sal"], Leitura([new CompraCasada(0, 249)], [new CompraExtra("pão", 100)], total: 877));

        Assert.Equal(
            ("---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-08T14:32:05+01:00\nfavorita: sim\n---\n\nLembrar do cupom\n- [x] arroz · 2,49 €\n- \n- [ ] sal\n- [x] pão · 1,00 €\n" + Bloco)
            .Replace("\n", "\r\n"),
            novo);
    }

    [Fact]
    public void Lista_sem_nenhum_Item_recebe_so_os_extras()
    {
        var (novo, resultado) = Reconcile("---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-08T14:32:05+01:00\n---\n", [], Leitura([], [new CompraExtra("leite", 89)], total: 877));

        Assert.Equal(Cabecalho + "- [x] leite · 0,89 €\n" + Bloco, novo);
        Assert.True(resultado.ListaConcluida);
    }

    [Theory]
    [InlineData("- [ ] queijo", "queijo")]
    [InlineData("queijo · 1,00 €", "queijo")]
    [InlineData("  queijo\n   fresco ", "queijo fresco")]
    [InlineData("", "item")]
    public void Nome_de_extra_que_vem_da_IA_e_limpo_como_o_texto_do_usuario(string nome, string esperado)
    {
        var (novo, _) = Reconcile(Cabecalho, [], Leitura([], [new CompraExtra(nome, 100)], total: 100));

        Assert.Contains($"\n- [x] {esperado} · 1,00 €\n", novo);
    }

    [Fact]
    public void Posicao_fora_dos_pendentes_enviados_e_ignorada()
    {
        var (novo, resultado) = Reconcile(Cabecalho + "- [ ] arroz\n", ["arroz"], Leitura([new CompraCasada(5, 249)], total: 877));

        Assert.StartsWith(Cabecalho + "- [ ] arroz\n", novo);
        Assert.Equal(0, resultado.Comprados);
    }

    [Fact]
    public void O_resultado_reconciliado_e_lido_de_volta_com_os_valores()
    {
        var (novo, _) = Reconcile(Cabecalho + "- [ ] arroz\n", ["arroz"], Leitura([new CompraCasada(0, 249)], [new CompraExtra("pão", 100)], total: 349));

        var items = ChecklistDeCompras.Items(novo);

        Assert.Equal([("arroz", true, 249L), ("pão", true, 100L)], items.Select(i => (i.Texto, i.Marcado, i.ValorCentimos!.Value)));
    }
}
