using System.Text.Json;

namespace MarvimAssistant.Tests;

public sealed class ContratoDoReciboTests
{
    private const string Completo = """
        {
          "legivel": true,
          "motivo": null,
          "total_centimos": 877,
          "linhas": [
            { "no_recibo": "ARROZ AGULHA 1KG", "nome": "arroz", "valor_centimos": 249, "item": 0 },
            { "no_recibo": "LTE MG UHT 1L", "nome": "leite", "valor_centimos": 89, "item": 1 },
            { "no_recibo": "CAFE TORRADO 250G", "nome": "café", "valor_centimos": 410, "item": 2 },
            { "no_recibo": "CHOC LEITE 100G", "nome": "chocolate", "valor_centimos": 129, "item": null }
          ]
        }
        """;

    private static LeituraDoRecibo Ler(string json, int pendentes = 4) => ContratoDoRecibo.Ler(json, pendentes);

    private static string Linhas(string total, params string[] linhas) =>
        $$"""{ "legivel": true, "motivo": null, "total_centimos": {{total}}, "linhas": [ {{string.Join(", ", linhas)}} ] }""";

    private static string Linha(string noRecibo, string nome, string valor, string item) =>
        $$"""{ "no_recibo": "{{noRecibo}}", "nome": "{{nome}}", "valor_centimos": {{valor}}, "item": {{item}} }""";

    // ----- O caminho feliz -----

    [Fact]
    public void Le_os_casados_os_extras_e_o_total()
    {
        var leitura = Ler(Completo);

        Assert.True(leitura.Legivel);
        Assert.Equal([new CompraCasada(0, 249), new CompraCasada(1, 89), new CompraCasada(2, 410)], leitura.Casadas);
        Assert.Equal([new CompraExtra("chocolate", 129)], leitura.Extras);
        Assert.Equal(0, leitura.DescontosCentimos);
        Assert.Equal(877, leitura.TotalCentimos);
        Assert.Equal(877, leitura.SomaCentimos);
        Assert.False(leitura.TotalCalculado);
        Assert.False(leitura.SomaDiverge);
    }

    [Fact]
    public void Aceita_a_resposta_dentro_de_uma_cerca_de_markdown_e_com_texto_em_volta()
    {
        var leitura = Ler($"Aqui está o recibo:\n```json\n{Completo}\n```\nEspero ter ajudado!");

        Assert.Equal(4, leitura.Casadas.Count + leitura.Extras.Count);
    }

    [Fact]
    public void Aceita_virgula_sobrando_e_campo_motivo_ausente()
    {
        var leitura = Ler("""{ "legivel": true, "total_centimos": 249, "linhas": [ { "no_recibo": "A", "nome": "arroz", "valor_centimos": 249, "item": 0, }, ], }""");

        Assert.Equal([new CompraCasada(0, 249)], leitura.Casadas);
    }

    [Fact]
    public void Aceita_valor_inteiro_escrito_como_decimal()
    {
        var leitura = Ler(Linhas("249.0", Linha("A", "arroz", "249.0", "0")));

        Assert.Equal([new CompraCasada(0, 249)], leitura.Casadas);
        Assert.Equal(249, leitura.TotalCentimos);
    }

    // ----- Índices -----

    [Theory]
    [InlineData("4")]
    [InlineData("99")]
    [InlineData("-1")]
    public void Indice_fora_do_intervalo_vira_extra(string item)
    {
        var leitura = Ler(Linhas("249", Linha("A", "arroz", "249", item)));

        Assert.Empty(leitura.Casadas);
        Assert.Equal([new CompraExtra("arroz", 249)], leitura.Extras);
    }

    [Fact]
    public void Indice_ausente_ou_nulo_vira_extra()
    {
        var leitura = Ler("""{ "legivel": true, "total_centimos": 300, "linhas": [ { "no_recibo": "A", "nome": "arroz", "valor_centimos": 100 }, { "no_recibo": "B", "nome": "sal", "valor_centimos": 200, "item": null } ] }""");

        Assert.Equal([new CompraExtra("arroz", 100), new CompraExtra("sal", 200)], leitura.Extras);
    }

    [Fact]
    public void Indice_que_nao_e_inteiro_vira_extra()
    {
        var leitura = Ler(Linhas("249", Linha("A", "arroz", "249", "\"0\"")));

        Assert.Empty(leitura.Casadas);
        Assert.Single(leitura.Extras);
    }

    [Fact]
    public void Linhas_com_o_mesmo_indice_somam_os_valores()
    {
        var leitura = Ler(Linhas("178", Linha("LEITE", "leite", "89", "1"), Linha("LEITE", "leite", "89", "1")));

        Assert.Equal([new CompraCasada(1, 178)], leitura.Casadas);
    }

    [Fact]
    public void Casados_saem_na_ordem_dos_itens_da_lista()
    {
        var leitura = Ler(Linhas("300", Linha("C", "sal", "100", "2"), Linha("A", "arroz", "200", "0")));

        Assert.Equal([0, 2], leitura.Casadas.Select(c => c.Item));
    }

    [Fact]
    public void Dois_extras_iguais_continuam_duas_linhas()
    {
        var leitura = Ler(Linhas("200", Linha("X", "iogurte", "100", "null"), Linha("X", "iogurte", "100", "null")));

        Assert.Equal([new CompraExtra("iogurte", 100), new CompraExtra("iogurte", 100)], leitura.Extras);
    }

    // ----- Descontos, zero e total -----

    [Fact]
    public void Desconto_entra_na_soma_mas_nao_vira_Item_nem_mexe_no_valor_do_casado()
    {
        var leitura = Ler(Linhas("229", Linha("LEITE", "leite", "249", "1"), Linha("DESCONTO", "desconto", "-20", "1")));

        Assert.Equal([new CompraCasada(1, 249)], leitura.Casadas);
        Assert.Empty(leitura.Extras);
        Assert.Equal(-20, leitura.DescontosCentimos);
        Assert.Equal(229, leitura.SomaCentimos);
        Assert.False(leitura.SomaDiverge);
    }

    [Fact]
    public void Item_de_valor_zero_e_um_Item()
    {
        var leitura = Ler(Linhas("0", Linha("BRINDE", "brinde", "0", "null")));

        Assert.Equal([new CompraExtra("brinde", 0)], leitura.Extras);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"8,77\"")]
    [InlineData("-5")]
    [InlineData("12.5")]
    public void Total_ausente_ou_invalido_e_calculado_pela_soma(string total)
    {
        var leitura = Ler(Linhas(total, Linha("A", "arroz", "249", "0"), Linha("B", "leite", "89", "1")));

        Assert.True(leitura.TotalCalculado);
        Assert.Equal(338, leitura.TotalCentimos);
        Assert.False(leitura.SomaDiverge);
    }

    [Fact]
    public void Total_que_nao_bate_com_a_soma_e_sinalizado_sem_falhar()
    {
        var leitura = Ler(Linhas("900", Linha("A", "arroz", "249", "0")));

        Assert.True(leitura.SomaDiverge);
        Assert.Equal(900, leitura.TotalCentimos);
        Assert.Equal(249, leitura.SomaCentimos);
    }

    // ----- Nomes -----

    [Fact]
    public void Nome_vazio_usa_o_texto_do_recibo()
    {
        var leitura = Ler(Linhas("249", Linha("ARROZ AGULHA 1KG", "  ", "249", "null")));

        Assert.Equal("ARROZ AGULHA 1KG", leitura.Extras[0].Nome);
    }

    [Fact]
    public void Nome_sem_texto_do_recibo_e_sem_nome_e_invalido()
    {
        Assert.Throws<RespostaDaIAInvalidaException>(() => Ler(Linhas("249", Linha("", "", "249", "null"))));
    }

    [Fact]
    public void Nome_tem_os_espacos_e_as_quebras_de_linha_colapsados()
    {
        var leitura = Ler("""{ "legivel": true, "total_centimos": 100, "linhas": [ { "no_recibo": "X", "nome": "  leite \n  meio   gordo ", "valor_centimos": 100, "item": null } ] }""");

        Assert.Equal("leite meio gordo", leitura.Extras[0].Nome);
    }

    // ----- Ilegível -----

    [Fact]
    public void Ilegivel_carrega_o_motivo()
    {
        var leitura = Ler("""{ "legivel": false, "motivo": "foto desfocada", "total_centimos": null, "linhas": [] }""");

        Assert.False(leitura.Legivel);
        Assert.Equal("foto desfocada", leitura.Motivo);
    }

    [Fact]
    public void Ilegivel_sem_motivo_tem_um_motivo_padrao()
    {
        var leitura = Ler("""{ "legivel": false }""");

        Assert.False(leitura.Legivel);
        Assert.False(string.IsNullOrWhiteSpace(leitura.Motivo));
    }

    [Fact]
    public void Legivel_sem_nenhuma_linha_e_ilegivel()
    {
        var leitura = Ler("""{ "legivel": true, "total_centimos": 0, "linhas": [] }""");

        Assert.False(leitura.Legivel);
        Assert.Equal("nenhum produto encontrado", leitura.Motivo);
    }

    [Fact]
    public void Legivel_so_com_descontos_e_ilegivel()
    {
        var leitura = Ler(Linhas("-20", Linha("D", "desconto", "-20", "null")));

        Assert.False(leitura.Legivel);
    }

    // ----- Respostas inválidas (contam como falha da IA) -----

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("não consegui")]
    [InlineData("[]")]
    [InlineData("\"texto\"")]
    [InlineData("null")]
    [InlineData("{ \"legivel\": true, \"linhas\": [ { \"no_recibo\": \"A\"")] // truncado
    [InlineData("{}")]
    [InlineData("""{ "legivel": "sim", "linhas": [] }""")]
    [InlineData("""{ "legivel": true }""")]
    [InlineData("""{ "legivel": true, "linhas": {} }""")]
    [InlineData("""{ "legivel": true, "linhas": [ 5 ] }""")]
    [InlineData("""{ "legivel": true, "linhas": [ { "no_recibo": "A", "nome": "arroz" } ] }""")]
    [InlineData("""{ "legivel": true, "linhas": [ { "no_recibo": "A", "nome": "arroz", "valor_centimos": "2,49" } ] }""")]
    [InlineData("""{ "legivel": true, "linhas": [ { "no_recibo": "A", "nome": "arroz", "valor_centimos": 2.5 } ] }""")]
    [InlineData("""{ "legivel": true, "linhas": [ { "no_recibo": "A", "nome": "arroz", "valor_centimos": null } ] }""")]
    [InlineData("""{ "legivel": true, "linhas": [ { "no_recibo": 5, "nome": "arroz", "valor_centimos": 1 } ] }""")]
    public void Resposta_fora_do_contrato_lanca(string json)
    {
        Assert.Throws<RespostaDaIAInvalidaException>(() => Ler(json));
    }

    [Fact]
    public void A_excecao_diz_o_que_estava_errado()
    {
        var ex = Assert.Throws<RespostaDaIAInvalidaException>(() => Ler("""{ "legivel": true, "linhas": [ { "no_recibo": "A", "nome": "arroz" } ] }"""));

        Assert.Contains("valor_centimos", ex.Message);
    }

    // ----- O que vai para o provedor -----

    [Fact]
    public void O_schema_e_um_JSON_valido_que_exige_todos_os_campos_do_contrato()
    {
        using var schema = JsonDocument.Parse(ContratoDoRecibo.Schema);
        var root = schema.RootElement;

        Assert.False(root.GetProperty("additionalProperties").GetBoolean());
        Assert.Equal(["legivel", "motivo", "total_centimos", "linhas"], root.GetProperty("required").EnumerateArray().Select(e => e.GetString()));
        var linha = root.GetProperty("properties").GetProperty("linhas").GetProperty("items");
        Assert.Equal(["no_recibo", "nome", "valor_centimos", "item"], linha.GetProperty("required").EnumerateArray().Select(e => e.GetString()));
        Assert.False(linha.GetProperty("additionalProperties").GetBoolean());
    }

    [Fact]
    public void O_schema_descreve_o_que_o_parser_aceita()
    {
        // O exemplo completo do contrato tem de ter exatamente as propriedades que o schema declara.
        using var schema = JsonDocument.Parse(ContratoDoRecibo.Schema);
        using var exemplo = JsonDocument.Parse(Completo);

        var declaradas = schema.RootElement.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order();
        var usadas = exemplo.RootElement.EnumerateObject().Select(p => p.Name).Order();

        Assert.Equal(declaradas, usadas);
    }

    [Fact]
    public void O_pedido_numera_os_pendentes_a_partir_de_zero()
    {
        var pedido = ContratoDoRecibo.PedidoDosPendentes(["arroz", "leite meio gordo", "café"]);

        Assert.Contains("0: arroz", pedido);
        Assert.Contains("1: leite meio gordo", pedido);
        Assert.Contains("2: café", pedido);
        Assert.DoesNotContain("3:", pedido);
    }

    [Fact]
    public void O_pedido_sem_pendentes_diz_que_a_lista_esta_vazia()
    {
        var pedido = ContratoDoRecibo.PedidoDosPendentes([]);

        Assert.Contains("nenhum", pedido, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void As_instrucoes_pedem_cêntimos_e_item_nulo_para_o_que_nao_esta_na_lista()
    {
        Assert.Contains("cêntimos", ContratoDoRecibo.Instrucoes);
        Assert.Contains("null", ContratoDoRecibo.Instrucoes);
        Assert.Contains("legivel", ContratoDoRecibo.Instrucoes);
    }
}
