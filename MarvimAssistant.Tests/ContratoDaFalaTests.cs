using System.Text.Json;

namespace MarvimAssistant.Tests;

public sealed class ContratoDaFalaTests
{
    private static Intencao Ler(string json) => ContratoDaFala.Ler(json);

    private static string Json(string acao, string itens = "[]", string lista = "\"semana\"", string texto = "null", string quando = "null", string periodo = "null") =>
        $$"""{ "acao": "{{acao}}", "itens": {{itens}}, "lista": {{lista}}, "texto": {{texto}}, "quando": {{quando}}, "periodo": {{periodo}} }""";

    // ----- As três ações -----

    [Fact]
    public void Compras_com_itens_e_lista()
    {
        var intencao = Ler(Json("compras", itens: """["leite", "pão"]""", lista: "\"mes\""));

        Assert.Equal(AcaoDaFala.Compras, intencao.Acao);
        Assert.Equal(["leite", "pão"], intencao.Itens);
        Assert.Equal(TipoDeLista.Mes, intencao.Lista);
        Assert.Null(intencao.Texto);
        Assert.Null(intencao.Quando);
        Assert.Null(intencao.Periodo);
    }

    [Fact]
    public void Nota_com_o_texto()
    {
        var intencao = Ler(Json("nota", texto: "\"ideia para o projeto #trabalho\""));

        Assert.Equal(AcaoDaFala.Nota, intencao.Acao);
        Assert.Equal("ideia para o projeto #trabalho", intencao.Texto);
        Assert.Empty(intencao.Itens);
    }

    [Fact]
    public void Lembrete_com_o_texto_o_quando_e_o_periodo()
    {
        var intencao = Ler(Json("lembrete", texto: "\"ligar pro banco\"", quando: "\"2026-10-14\"", periodo: "\"manha\""));

        Assert.Equal(AcaoDaFala.Lembrete, intencao.Acao);
        Assert.Equal("ligar pro banco", intencao.Texto);
        Assert.Equal("2026-10-14", intencao.Quando);
        Assert.Equal(PeriodoDoDia.Manha, intencao.Periodo);
    }

    // ----- Tolerância -----

    [Fact]
    public void Aceita_cerca_de_markdown_texto_em_volta_e_virgula_sobrando()
    {
        var intencao = Ler($"Claro!\n```json\n{{ \"acao\": \"nota\", \"texto\": \"oi\", }}\n```\nEspero ter ajudado.");

        Assert.Equal(AcaoDaFala.Nota, intencao.Acao);
        Assert.Equal("oi", intencao.Texto);
    }

    [Theory]
    [InlineData("COMPRAS", AcaoDaFala.Compras)]
    [InlineData(" Nota ", AcaoDaFala.Nota)]
    [InlineData("Lembrete", AcaoDaFala.Lembrete)]
    public void A_acao_aceita_maiusculas_e_espacos(string acao, AcaoDaFala esperada)
    {
        Assert.Equal(esperada, Ler(Json(acao)).Acao);
    }

    [Theory]
    [InlineData("\"mes\"", TipoDeLista.Mes)]
    [InlineData("\"mês\"", TipoDeLista.Mes)]
    [InlineData("\"MÊS\"", TipoDeLista.Mes)]
    [InlineData("\"semana\"", TipoDeLista.Semana)]
    [InlineData("\"quinzena\"", TipoDeLista.Semana)]
    [InlineData("null", TipoDeLista.Semana)]
    [InlineData("3", TipoDeLista.Semana)]
    public void A_lista_e_o_Mes_so_quando_a_IA_diz_mes(string lista, TipoDeLista esperada)
    {
        Assert.Equal(esperada, Ler(Json("compras", itens: """["leite"]""", lista: lista)).Lista);
    }

    [Fact]
    public void Lista_ausente_e_a_Semana()
    {
        Assert.Equal(TipoDeLista.Semana, Ler("""{ "acao": "compras", "itens": ["leite"] }""").Lista);
    }

    [Theory]
    [InlineData("\"manha\"", PeriodoDoDia.Manha)]
    [InlineData("\"manhã\"", PeriodoDoDia.Manha)]
    [InlineData("\"TARDE\"", PeriodoDoDia.Tarde)]
    [InlineData("\"noite\"", PeriodoDoDia.Noite)]
    [InlineData("\"madrugada\"", null)]
    [InlineData("null", null)]
    [InlineData("1", null)]
    public void O_periodo_so_vale_se_for_manha_tarde_ou_noite(string periodo, PeriodoDoDia? esperado)
    {
        Assert.Equal(esperado, Ler(Json("lembrete", texto: "\"x\"", periodo: periodo)).Periodo);
    }

    // ----- Itens -----

    [Fact]
    public void Itens_passam_pela_mesma_limpeza_do_texto_digitado()
    {
        var intencao = Ler(Json("compras", itens: """["  leite ", "- pão, manteiga", "", "  ", "• sal", "leite"]"""));

        // "leite" repetido continua repetido aqui: quem tira duplicatas é a lista (Classify), como no /compras.
        Assert.Equal(["leite", "pão", "manteiga", "sal", "leite"], intencao.Itens);
    }

    [Fact]
    public void Itens_que_nao_sao_texto_sao_ignorados()
    {
        var intencao = Ler(Json("compras", itens: """["leite", 5, null, {"a": 1}, "pão"]"""));

        Assert.Equal(["leite", "pão"], intencao.Itens);
    }

    [Fact]
    public void Itens_ausentes_ou_nao_lista_ficam_vazios()
    {
        Assert.Empty(Ler("""{ "acao": "compras" }""").Itens);
        Assert.Empty(Ler("""{ "acao": "compras", "itens": "leite" }""").Itens);
        Assert.Empty(Ler("""{ "acao": "compras", "itens": null }""").Itens);
    }

    // ----- Texto e quando -----

    [Theory]
    [InlineData("\"  oi  \"", "oi")]
    [InlineData("\"\"", null)]
    [InlineData("\"   \"", null)]
    [InlineData("null", null)]
    [InlineData("5", null)]
    public void O_texto_e_aparado_e_vazio_vira_nulo(string texto, string? esperado)
    {
        Assert.Equal(esperado, Ler(Json("nota", texto: texto)).Texto);
    }

    [Theory]
    [InlineData("\"2026-10-14T10:00\"", "2026-10-14T10:00")]
    [InlineData("\"  10:00 \"", "10:00")]
    [InlineData("\"\"", null)]
    [InlineData("null", null)]
    [InlineData("1791466325", null)]
    public void O_quando_e_so_repassado_aparado(string quando, string? esperado)
    {
        Assert.Equal(esperado, Ler(Json("lembrete", texto: "\"x\"", quando: quando)).Quando);
    }

    // ----- Respostas inválidas -----

    [Theory]
    [InlineData("")]
    [InlineData("não entendi")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{ "acao": null }""")]
    [InlineData("""{ "acao": 3 }""")]
    [InlineData("""{ "acao": "tarefa" }""")]
    [InlineData("""{ "acao": "" }""")]
    [InlineData("""{ "acao": "nota", "texto": "oi" """)] // truncado
    public void Resposta_fora_do_contrato_lanca(string json)
    {
        Assert.Throws<RespostaDaIAInvalidaException>(() => Ler(json));
    }

    [Fact]
    public void A_excecao_diz_o_que_estava_errado()
    {
        var ex = Assert.Throws<RespostaDaIAInvalidaException>(() => Ler("""{ "acao": "tarefa" }"""));

        Assert.Contains("acao", ex.Message);
        Assert.Contains("da fala", ex.Message);
    }

    // ----- O que vai para o provedor -----

    [Fact]
    public void O_schema_e_um_JSON_valido_com_todos_os_campos_obrigatorios()
    {
        using var schema = JsonDocument.Parse(ContratoDaFala.Schema);
        var root = schema.RootElement;

        Assert.False(root.GetProperty("additionalProperties").GetBoolean());
        var required = root.GetProperty("required").EnumerateArray().Select(e => e.GetString()).Order().ToArray();
        var properties = root.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order().ToArray();
        Assert.Equal(["acao", "itens", "lista", "periodo", "quando", "texto"], properties);
        Assert.Equal(properties, required);
        Assert.Equal(["compras", "lembrete", "nota"], root.GetProperty("properties").GetProperty("acao").GetProperty("enum").EnumerateArray().Select(e => e.GetString()).Order());
    }

    [Fact]
    public void Um_exemplo_do_contrato_tem_exatamente_as_propriedades_do_schema()
    {
        using var schema = JsonDocument.Parse(ContratoDaFala.Schema);
        using var exemplo = JsonDocument.Parse(Json("compras", itens: """["leite"]"""));

        Assert.Equal(
            schema.RootElement.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order(),
            exemplo.RootElement.EnumerateObject().Select(p => p.Name).Order());
    }

    [Fact]
    public void O_pedido_leva_agora_com_o_dia_da_semana_e_a_fala()
    {
        var agora = new DateTimeOffset(2026, 10, 13, 10, 5, 0, TimeSpan.FromHours(1));

        var pedido = ContratoDaFala.Pedido("compra leite e pão", null, agora);

        Assert.Contains("Agora: terça-feira, 13/10/2026 10:05 (hora de Lisboa)", pedido);
        Assert.Contains("Fala: \"compra leite e pão\"", pedido);
        Assert.DoesNotContain("anterior", pedido);
    }

    [Fact]
    public void O_pedido_de_correcao_leva_a_fala_anterior_e_a_correcao()
    {
        var agora = new DateTimeOffset(2026, 10, 13, 10, 5, 0, TimeSpan.FromHours(1));

        var pedido = ContratoDaFala.Pedido("não, é pro mês", "compra leite e pão", agora);

        Assert.Contains("Fala anterior: \"compra leite e pão\"", pedido);
        Assert.Contains("Correção: \"não, é pro mês\"", pedido);
    }

    [Theory]
    [InlineData(DayOfWeek.Sunday, "domingo")]
    [InlineData(DayOfWeek.Monday, "segunda-feira")]
    [InlineData(DayOfWeek.Saturday, "sábado")]
    public void Os_dias_da_semana_sao_em_portugues_sem_depender_da_cultura(DayOfWeek dia, string nome)
    {
        var segunda = new DateTimeOffset(2026, 10, 12, 12, 0, 0, TimeSpan.FromHours(1));
        var data = segunda.AddDays(((int)dia - (int)DayOfWeek.Monday + 7) % 7);

        Assert.Contains($"Agora: {nome},", ContratoDaFala.Pedido("x", null, data));
    }

    [Fact]
    public void As_instrucoes_explicam_as_tres_acoes_e_as_correcoes()
    {
        Assert.Contains("compras", ContratoDaFala.Instrucoes);
        Assert.Contains("lembrete", ContratoDaFala.Instrucoes);
        Assert.Contains("nota", ContratoDaFala.Instrucoes);
        Assert.Contains("#financas", ContratoDaFala.Instrucoes);
        Assert.Contains("➜", ContratoDaFala.Instrucoes);
    }
}
