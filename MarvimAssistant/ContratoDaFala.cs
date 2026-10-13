using System.Globalization;
using System.Text;
using System.Text.Json;

namespace MarvimAssistant;

/// <summary>
/// O contrato entre o Marvim e a IA que entende o que o usuário falou: o que se pede (<see cref="Instrucoes"/>, <see cref="Pedido"/> e
/// <see cref="Schema"/>) e como a resposta é lida e validada (<see cref="Ler"/>). A ação é obrigatória e precisa ser uma das três; os
/// outros campos são tolerantes (um <c>item</c> que não é texto é ignorado, uma lista desconhecida é a da Semana), porque um erro
/// neles não grava nada de errado: o usuário vê a prévia e confirma. Quem valida o horário de um Lembrete é o <see cref="HorarioFalado"/>.
/// </summary>
public static class ContratoDaFala
{
    private const string Contrato = "da fala";

    /// <summary>O separador entre uma fala e a correção dela, nas falas encadeadas que a prévia mostra e a IA recebe.</summary>
    public const string SeparadorDeCorrecao = " ➜ ";

    private static readonly string[] DiasDaSemana =
        ["domingo", "segunda-feira", "terça-feira", "quarta-feira", "quinta-feira", "sexta-feira", "sábado"];

    /// <summary>As instruções fixas da interpretação (mensagem de sistema).</summary>
    public const string Instrucoes = """
        Você interpreta mensagens de voz (já transcritas) de um assistente pessoal no Telegram, em português de Portugal, e responde SOMENTE com o JSON do schema, sem texto em volta.

        Escolha UMA ação para a fala:
        - "compras": o usuário quer anotar coisas para comprar. "itens" são os produtos, curtos, como foram ditos ("leite", "pão", "papel higiénico"), sem inventar quantidades. "lista" é "mes" se ele disse que é do mês, pro mês ou compra grande; senão "semana".
        - "lembrete": o usuário quer ser avisado de algo numa data ou hora. "texto" é o que lembrar, curto e sem "me lembra" (por exemplo "ligar pro banco"). "quando" é a data e a hora que ele disse, já resolvidas a partir do "Agora" do pedido, sem fuso: "2026-10-14T10:00" (data e hora), "2026-10-14" (só o dia) ou "10:00" (só a hora). Resolva "amanhã", "sexta" ou "daqui a 2 horas" a partir de "Agora". Se ele não disse a hora mas disse manhã, tarde ou noite, use "periodo" ("manha", "tarde" ou "noite") e não invente a hora. Se não disse quando, "quando" e "periodo" são null. Nunca invente um horário.
        - "nota": qualquer outra coisa, como um pensamento, uma ideia ou um recado para guardar. "texto" é o que o usuário disse, sem as muletas ("hum", "então") e sem resumir. Se ele disse "hashtag finanças" (ou "hash tag finanças"), escreva #financas: minúsculas, sem acentos e sem espaços. Não invente hashtags.

        Uma mensagem é uma só ação: se misturar, escolha a principal. Os campos que não valem para a ação ficam assim: "itens": [], "lista": "semana", "texto": null, "quando": null, "periodo": null.
        Se a fala tiver ➜, são correções em sequência: vale a última, sobre o que veio antes.
        """;

    /// <summary>O JSON Schema da resposta, no subconjunto que a saída estruturada dos provedores aceita (todo campo obrigatório, os que podem faltar são nulos).</summary>
    public const string Schema = """
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["acao", "itens", "lista", "texto", "quando", "periodo"],
          "properties": {
            "acao": { "type": "string", "enum": ["compras", "lembrete", "nota"] },
            "itens": { "type": "array", "items": { "type": "string" } },
            "lista": { "type": "string", "enum": ["semana", "mes"] },
            "texto": { "type": ["string", "null"] },
            "quando": { "type": ["string", "null"] },
            "periodo": { "type": ["string", "null"], "enum": ["manha", "tarde", "noite", null] }
          }
        }
        """;

    /// <summary>
    /// O pedido da interpretação: agora em Lisboa, com o dia da semana (a IA resolve "sexta" a partir dele), e a fala. Numa correção, a fala
    /// anterior vai junto, e a IA devolve a intenção final.
    /// </summary>
    public static string Pedido(string fala, string? falaAnterior, DateTimeOffset agoraEmLisboa)
    {
        var now = FusoLisboa.ToLisbon(agoraEmLisboa);
        var builder = new StringBuilder();
        builder.Append(CultureInfo.InvariantCulture, $"Agora: {DiasDaSemana[(int)now.DayOfWeek]}, {now:dd'/'MM'/'yyyy HH:mm} (hora de Lisboa).\n\n");
        if (string.IsNullOrWhiteSpace(falaAnterior))
            return builder.Append($"Fala: \"{fala}\"").ToString();

        return builder
            .Append($"Fala anterior: \"{falaAnterior}\"\n")
            .Append($"Correção: \"{fala}\"\n")
            .Append("Combine as duas e devolva a intenção final.")
            .ToString();
    }

    /// <summary>Lê e valida a resposta da IA.</summary>
    /// <exception cref="RespostaDaIAInvalidaException">A resposta não é um JSON com uma ação válida.</exception>
    public static Intencao Ler(string resposta)
    {
        using var document = JsonDaIA.Parse(resposta, Contrato);
        var root = document.RootElement;

        var acao = Text(root, "acao")?.Trim().ToLowerInvariant() switch
        {
            "compras" => AcaoDaFala.Compras,
            "lembrete" => AcaoDaFala.Lembrete,
            "nota" => AcaoDaFala.Nota,
            _ => (AcaoDaFala?)null,
        } ?? throw JsonDaIA.Invalida(Contrato, "falta \"acao\" (compras, lembrete ou nota)");

        var lista = Text(root, "lista")?.Trim().ToLowerInvariant() is "mes" or "mês" ? TipoDeLista.Mes : TipoDeLista.Semana;
        var periodo = Text(root, "periodo")?.Trim().ToLowerInvariant() switch
        {
            "manha" or "manhã" => PeriodoDoDia.Manha,
            "tarde" => PeriodoDoDia.Tarde,
            "noite" => PeriodoDoDia.Noite,
            _ => (PeriodoDoDia?)null,
        };

        return new Intencao(acao, Itens(root), lista, Blank(Text(root, "texto")), Blank(Text(root, "quando")), periodo);
    }

    /// <summary>Os itens do jeito que o usuário os digitaria no <c>/compras</c>: o que não é texto é ignorado e cada texto passa pela mesma separação e limpeza.</summary>
    private static IReadOnlyList<string> Itens(JsonElement root)
    {
        if (!root.TryGetProperty("itens", out var itens) || itens.ValueKind != JsonValueKind.Array)
            return [];

        var texts = itens.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!);
        return ChecklistDeCompras.Split(string.Join('\n', texts));
    }

    /// <summary>O texto de uma propriedade, ou null se ela falta ou não é texto.</summary>
    private static string? Text(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.String ? element.GetString() : null;

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
