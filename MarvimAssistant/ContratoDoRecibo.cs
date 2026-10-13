using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MarvimAssistant;

/// <summary>
/// O contrato entre o Marvim e a IA de visão que lê o Recibo: o que se pede (<see cref="Instrucoes"/>, <see cref="PedidoDosPendentes"/>
/// e <see cref="Schema"/>) e como a resposta é lida e validada (<see cref="Ler"/>). A leitura é tolerante ao que os modelos fazem de
/// verdade (cerca de markdown, texto em volta, vírgula sobrando, <c>249.0</c> por <c>249</c>) e estrita no que muda o dinheiro:
/// um valor ausente ou com o tipo errado derruba a leitura inteira, em vez de gravar um valor chutado.
/// </summary>
public static partial class ContratoDoRecibo
{
    /// <summary>Acima disto (10 milhões de euros) um valor é lixo da IA, e somar vários poderia estourar o <c>long</c>.</summary>
    private const long MaxCentimos = 1_000_000_000;

    private const string MotivoPadrao = "sem motivo informado";
    private const string MotivoSemProdutos = "nenhum produto encontrado";

    /// <summary>As instruções fixas da leitura (mensagem de sistema).</summary>
    public const string Instrucoes = """
        Você lê recibos (cupões fiscais) de supermercado de Portugal a partir de uma foto e responde SOMENTE com o JSON do schema, sem texto em volta.

        Regras:
        - Todos os valores em cêntimos inteiros: 2,49 € é 249.
        - Uma linha para cada produto impresso no recibo. "no_recibo" é o texto como está impresso. "nome" é um nome curto e legível em português (por exemplo "leite" em vez de "LTE MG UHT 1L"). "valor_centimos" é o total pago por aquela linha, já multiplicado pela quantidade.
        - "item" é o número do item pendente da lista de compras que o produto é, conforme a numeração do pedido. Se o produto não corresponde a nenhum item pendente, use null. Na dúvida, use null: é melhor um produto a mais como extra do que casar com o item errado.
        - Descontos e abatimentos são linhas com valor negativo e "item" null.
        - "total_centimos" é o total pago impresso no recibo, ou null se não estiver visível. Não calcule nem invente valores.
        - Se a foto estiver ilegível, cortada demais ou não for um recibo, responda "legivel": false, um "motivo" curto em português, "total_centimos": null e "linhas": [].
        - Quando o recibo é legível, "legivel": true e "motivo": null.
        """;

    /// <summary>
    /// O JSON Schema da resposta, no subconjunto que a saída estruturada dos provedores aceita: todo campo é obrigatório e os que
    /// podem faltar são nulos. É a versão em texto do que <see cref="Ler"/> valida.
    /// </summary>
    public const string Schema = """
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["legivel", "motivo", "total_centimos", "linhas"],
          "properties": {
            "legivel": { "type": "boolean" },
            "motivo": { "type": ["string", "null"] },
            "total_centimos": { "type": ["integer", "null"] },
            "linhas": {
              "type": "array",
              "items": {
                "type": "object",
                "additionalProperties": false,
                "required": ["no_recibo", "nome", "valor_centimos", "item"],
                "properties": {
                  "no_recibo": { "type": "string" },
                  "nome": { "type": "string" },
                  "valor_centimos": { "type": "integer" },
                  "item": { "type": ["integer", "null"] }
                }
              }
            }
          }
        }
        """;

    /// <summary>O texto que acompanha a foto: os Itens pendentes da lista numerados a partir de zero (o <c>item</c> da resposta é esse número).</summary>
    public static string PedidoDosPendentes(IReadOnlyList<string> pendentes)
    {
        var builder = new StringBuilder("Leia o recibo da foto.\n\n");
        if (pendentes.Count == 0)
        {
            builder.Append("Itens pendentes da lista: nenhum (use \"item\": null em todas as linhas).");
            return builder.ToString();
        }

        builder.Append("Itens pendentes da lista de compras (use o número no campo \"item\"):\n");
        for (var i = 0; i < pendentes.Count; i++)
            builder.Append(CultureInfo.InvariantCulture, $"{i}: {pendentes[i]}\n");

        return builder.ToString().TrimEnd();
    }

    /// <summary>
    /// Lê e valida a resposta da IA. <paramref name="quantidadeDePendentes"/> é quantos Itens pendentes foram enviados: um <c>item</c>
    /// fora de <c>0..quantidade-1</c> vira extra.
    /// </summary>
    /// <exception cref="RespostaDaIAInvalidaException">A resposta não segue o contrato.</exception>
    public static LeituraDoRecibo Ler(string resposta, int quantidadeDePendentes)
    {
        using var document = Parse(resposta);
        var root = document.RootElement;

        if (!root.TryGetProperty("legivel", out var legivelElement) || legivelElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw Invalida("falta \"legivel\" (verdadeiro ou falso)");

        if (!legivelElement.GetBoolean())
            return LeituraDoRecibo.Ilegivel(Optional(root, "motivo") ?? MotivoPadrao);

        if (!root.TryGetProperty("linhas", out var linhasElement) || linhasElement.ValueKind != JsonValueKind.Array)
            throw Invalida("falta \"linhas\" (uma lista)");

        var porItem = new SortedDictionary<int, long>();
        var extras = new List<CompraExtra>();
        long descontos = 0, soma = 0;
        var index = 0;
        foreach (var linha in linhasElement.EnumerateArray())
        {
            var (nome, valor, item) = LerLinha(linha, index++, quantidadeDePendentes);
            soma += valor;
            if (valor < 0)
                descontos += valor;
            else if (item is { } casado)
                porItem[casado] = porItem.GetValueOrDefault(casado) + valor;
            else
                extras.Add(new CompraExtra(nome, valor));
        }

        if (porItem.Count == 0 && extras.Count == 0)
            return LeituraDoRecibo.Ilegivel(MotivoSemProdutos);

        var totalLido = root.TryGetProperty("total_centimos", out var totalElement) && TryGetCentimos(totalElement, out var t) && t >= 0 ? t : (long?)null;
        return new LeituraDoRecibo(
            true, null, porItem.Select(p => new CompraCasada(p.Key, p.Value)).ToList(), extras, descontos, soma, totalLido ?? soma, totalLido is null);
    }

    private static (string Nome, long Valor, int? Item) LerLinha(JsonElement linha, int index, int quantidadeDePendentes)
    {
        if (linha.ValueKind != JsonValueKind.Object)
            throw Invalida($"a linha {index + 1} não é um objeto");

        if (!linha.TryGetProperty("valor_centimos", out var valorElement) || !TryGetCentimos(valorElement, out var valor))
            throw Invalida($"a linha {index + 1} não tem \"valor_centimos\" como um número inteiro de cêntimos");

        var noRecibo = Collapse(Optional(linha, "no_recibo", index + 1));
        var nome = Collapse(Optional(linha, "nome", index + 1));
        if (nome.Length == 0)
            nome = noRecibo;
        if (nome.Length == 0)
            throw Invalida($"a linha {index + 1} não tem \"nome\" nem \"no_recibo\"");

        int? item = linha.TryGetProperty("item", out var itemElement)
                    && TryGetCentimos(itemElement, out var rawItem)
                    && rawItem >= 0 && rawItem < quantidadeDePendentes
            ? (int)rawItem
            : null;
        return (nome, valor, item);
    }

    /// <summary>O objeto JSON da resposta: do primeiro <c>{</c> ao último <c>}</c>, o que tira cercas de markdown e texto em volta.</summary>
    private static JsonDocument Parse(string resposta)
    {
        var start = resposta.IndexOf('{');
        var end = resposta.LastIndexOf('}');
        if (start < 0 || end < start)
            throw Invalida("não há um objeto JSON na resposta");

        try
        {
            return JsonDocument.Parse(
                resposta[start..(end + 1)],
                new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        }
        catch (JsonException ex)
        {
            throw Invalida($"JSON malformado ({ex.Message})", ex);
        }
    }

    /// <summary>Um texto opcional: ausente ou nulo é null; de outro tipo é um erro do contrato.</summary>
    private static string? Optional(JsonElement parent, string name, int? linha = null)
    {
        if (!parent.TryGetProperty(name, out var element) || element.ValueKind == JsonValueKind.Null)
            return null;

        return element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : throw Invalida($"{(linha is null ? "" : $"na linha {linha} ")}\"{name}\" deveria ser texto");
    }

    /// <summary>Um número inteiro dentro do limite razoável; <c>249.0</c> vale, <c>249.5</c> não.</summary>
    private static bool TryGetCentimos(JsonElement element, out long value)
    {
        value = 0;
        if (element.ValueKind != JsonValueKind.Number)
            return false;

        if (!element.TryGetInt64(out value))
        {
            if (!element.TryGetDecimal(out var decimalValue) || decimalValue != decimal.Truncate(decimalValue)
                || decimalValue < -MaxCentimos || decimalValue > MaxCentimos)
                return false;

            value = (long)decimalValue;
        }

        return Math.Abs(value) <= MaxCentimos;
    }

    private static string Collapse(string? text) => text is null ? "" : Spaces().Replace(text, " ").Trim();

    private static RespostaDaIAInvalidaException Invalida(string detail, Exception? inner = null) =>
        new($"Resposta fora do contrato do recibo: {detail}", inner);

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
