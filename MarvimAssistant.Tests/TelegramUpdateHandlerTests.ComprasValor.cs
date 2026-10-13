namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    // ----- Valor pago no Item (o sufixo " · 2,49 €" que um Recibo põe na linha) -----

    [Fact]
    public async Task Lista_mostra_o_valor_no_botao_do_Item_comprado()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] sal\n- [x] arroz · 2,49 €\n");

        var reply = await VerCompras();

        Assert.Equal("🛒 Lista da Semana (desde 08/10): 1 pendentes, 1 comprados", reply.Envio!.Texto);
        Assert.Equal(
            [$"⬜ sal → cmp:t:{ListaDaSemana}:0:{HashSal}", $"✅ arroz · 2,49 € → cmp:t:{ListaDaSemana}:1:{HashArroz}", "➕ Adicionar → cmp:a:s"],
            ButtonsOf(reply.Envio.Teclado));
    }

    [Fact]
    public async Task Botao_de_antes_do_Recibo_ainda_acha_o_Item_que_ganhou_valor()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz · 2,49 €\n- [ ] sal\n");

        var reply = await TocarItem(ListaDaSemana, 0, HashArroz);

        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz · 2,49 €\n- [ ] sal\n", ComprasContent(SemanaDeHoje));
        Assert.Null(reply.Callback!.Toast);
    }

    [Fact]
    public async Task Mandar_de_novo_um_Item_comprado_com_valor_volta_pendente_sem_o_valor()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz · 2,49 €\n");

        var reply = await _handler.HandleAsync(TextUpdate("/compras Arroz"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("Voltaram para a lista: Arroz"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Item_pendente_com_valor_nao_e_duplicado()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz · 2,49 €\n");

        var reply = await _handler.HandleAsync(TextUpdate("/compras arroz"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("Já estavam na lista: arroz"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz · 2,49 €\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Concluir_a_lista_conta_e_lista_os_pendentes_pelo_texto_sem_o_valor()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz · 2,49 €\n- [ ] sal · 0,80 €\n");

        var reply = await _handler.HandleAsync(TextUpdate("/feito"), CancellationToken.None);

        Assert.Contains("Ficaram 1 pendentes: sal.", reply.Envio!.Texto);
    }
}
