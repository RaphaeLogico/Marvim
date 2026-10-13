namespace MarvimAssistant.Tests;

public sealed class ChecklistDeComprasValorTests
{
    private const string Cabecalho = "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-08T14:32:05+01:00\n---\n\n";

    [Fact]
    public void Items_separa_o_valor_do_texto()
    {
        var items = ChecklistDeCompras.Items(Cabecalho + "- [x] arroz · 2,49 €\n- [ ] sal\n");

        Assert.Equal("arroz", items[0].Texto);
        Assert.Equal(249, items[0].ValorCentimos);
        Assert.True(items[0].Marcado);
        Assert.Equal("sal", items[1].Texto);
        Assert.Null(items[1].ValorCentimos);
    }

    [Fact]
    public void Item_com_cara_de_valor_mas_fora_do_formato_fica_no_texto()
    {
        var items = ChecklistDeCompras.Items(Cabecalho + "- [ ] vinho · 2.49 €\n- [ ] pão · 3 €\n");

        Assert.Equal("vinho · 2.49 €", items[0].Texto);
        Assert.Null(items[0].ValorCentimos);
        Assert.Equal("pão · 3 €", items[1].Texto);
    }

    [Fact]
    public void O_valor_nao_muda_a_identidade_do_Item()
    {
        Assert.Equal(ChecklistDeCompras.HashOf("arroz"), ChecklistDeCompras.HashOf(ChecklistDeCompras.Items(Cabecalho + "- [x] arroz · 2,49 €\n")[0].Texto));
        Assert.Equal("arroz", ChecklistDeCompras.Normalize(ChecklistDeCompras.Items(Cabecalho + "- [x] Arroz · 2,49 €\n")[0].Texto).Trim());
    }

    [Fact]
    public void Botao_antigo_sem_valor_ainda_acha_o_Item_que_ganhou_valor()
    {
        var items = ChecklistDeCompras.Items(Cabecalho + "- [x] arroz · 2,49 €\n");

        var item = ChecklistDeCompras.FindItem(items, 0, ChecklistDeCompras.HashOf("arroz"));

        Assert.NotNull(item);
        Assert.Equal(249, item.ValorCentimos);
    }

    [Fact]
    public void Adicionar_Item_marcado_com_valor_volta_pendente_sem_o_valor()
    {
        var text = Cabecalho + "- [x] arroz · 2,49 €\n- [ ] sal\n";
        var resultado = ChecklistDeCompras.Classify(ChecklistDeCompras.Items(text), ["Arroz"], out var reativar);

        Assert.Equal(["Arroz"], resultado.Voltaram);
        Assert.Equal(Cabecalho + "- [ ] arroz\n- [ ] sal\n", ChecklistDeCompras.Apply(text, reativar, []));
    }

    [Fact]
    public void Adicionar_Item_igual_a_pendente_com_valor_nao_duplica()
    {
        var text = Cabecalho + "- [ ] arroz · 2,49 €\n";

        var resultado = ChecklistDeCompras.Classify(ChecklistDeCompras.Items(text), ["arroz"], out _);

        Assert.Equal(["arroz"], resultado.JaEstavam);
        Assert.Empty(resultado.Adicionados);
    }

    [Fact]
    public void Toggle_preserva_o_valor()
    {
        var text = Cabecalho + "- [x] arroz · 2,49 €\n";

        var desmarcado = ChecklistDeCompras.Toggle(text, ChecklistDeCompras.Items(text)[0].Linha);

        Assert.Equal(Cabecalho + "- [ ] arroz · 2,49 €\n", desmarcado);
    }

    [Fact]
    public void Itens_novos_entram_antes_do_bloco_de_Recibos()
    {
        var text = Cabecalho + "- [x] arroz · 2,49 €\n\n## Recibos\n\n### 08/10/2026 19:42 · 2,49 €\n![[Anexos/Recibo 2026-10-08.jpg]]\n";

        var novo = ChecklistDeCompras.Apply(text, [], ["sal"]);

        Assert.Equal(
            Cabecalho + "- [x] arroz · 2,49 €\n- [ ] sal\n\n## Recibos\n\n### 08/10/2026 19:42 · 2,49 €\n![[Anexos/Recibo 2026-10-08.jpg]]\n",
            novo);
    }

    [Fact]
    public void Itens_novos_antes_do_bloco_sem_linha_em_branco_ganham_uma()
    {
        var text = Cabecalho + "- [x] arroz\n## Recibos\n\n### x\n";

        var novo = ChecklistDeCompras.Apply(text, [], ["sal"]);

        Assert.Equal(Cabecalho + "- [x] arroz\n- [ ] sal\n\n## Recibos\n\n### x\n", novo);
    }

    [Fact]
    public void Itens_novos_antes_do_bloco_preservam_CRLF()
    {
        var text = (Cabecalho + "- [x] arroz\n\n## Recibos\n\n### x\n").Replace("\n", "\r\n");

        var novo = ChecklistDeCompras.Apply(text, [], ["sal"]);

        Assert.Equal((Cabecalho + "- [x] arroz\n- [ ] sal\n\n## Recibos\n\n### x\n").Replace("\n", "\r\n"), novo);
    }

    [Fact]
    public void Sem_bloco_de_Recibos_o_Item_novo_continua_indo_para_o_fim()
    {
        var novo = ChecklistDeCompras.Apply(Cabecalho + "- [x] arroz · 2,49 €\n", [], ["sal"]);

        Assert.Equal(Cabecalho + "- [x] arroz · 2,49 €\n- [ ] sal\n", novo);
    }

    [Fact]
    public void Linha_dentro_do_bloco_de_Recibos_que_parece_checklist_e_um_Item()
    {
        // O bloco só tem títulos e embeds; se o usuário puser um checklist ali, ele é um Item como qualquer outro.
        var items = ChecklistDeCompras.Items(Cabecalho + "- [ ] arroz\n\n## Recibos\n\n- [ ] solto\n");

        Assert.Equal(["arroz", "solto"], items.Select(i => i.Texto));
    }
}
