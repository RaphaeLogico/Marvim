using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace MarvimAssistant;

/// <summary>
/// Um Item como está no arquivo da lista: a linha em que fica, se já foi marcado como comprado, o texto e, se um Recibo o conciliou,
/// o valor pago em cêntimos. O <paramref name="Texto"/> nunca inclui o sufixo de valor: é ele que identifica o Item.
/// </summary>
public sealed record ItemNoArquivo(int Linha, bool Marcado, string Texto, long? ValorCentimos = null);

/// <summary>
/// Os Itens de uma Lista de Compras: como o texto que o usuário manda vira Itens, como são comparados com os que já estão na
/// lista e como são lidos e acrescentados no texto do arquivo. Trabalha só sobre o texto: mexe nas linhas <c>- [ ] item</c> e deixa o resto como o usuário o deixou
/// (propriedades, texto solto, tipo de quebra de linha).
/// </summary>
public static partial class ChecklistDeCompras
{
    /// <summary>
    /// Separa o que o usuário mandou em Itens: quebra de linha e vírgula separam, espaços nas pontas e repetidos saem, um
    /// marcador de lista colado (<c>- [ ]</c>, <c>-</c>, <c>*</c>, <c>•</c>) sai, e Itens vazios são descartados.
    /// </summary>
    public static IReadOnlyList<string> Split(string text) =>
        text.Split(['\r', '\n', ','])
            .Select(piece => Spaces().Replace(LeadingMarker().Replace(piece.Trim(), ""), " ").Trim())
            .Where(item => item.Length > 0)
            .ToList();

    /// <summary>
    /// A forma de comparar Itens: sem diferenciar maiúsculas, acentos nem espaços repetidos ("Feijão" e "  feijao " são o mesmo Item).
    /// </summary>
    public static string Normalize(string item)
    {
        var decomposed = Spaces().Replace(item.Trim(), " ").Normalize(NormalizationForm.FormD);
        var withoutMarks = decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return new string(withoutMarks.ToArray()).Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }

    /// <summary>O texto dos Itens que ainda não foram comprados, na ordem do arquivo.</summary>
    public static List<string> PendingTexts(IEnumerable<ItemNoArquivo> items) =>
        items.Where(item => !item.Marcado).Select(item => item.Texto).ToList();

    /// <summary>
    /// Uma assinatura curta do Item (8 caracteres hexadecimais do texto normalizado), para o botão do Telegram achar o mesmo Item
    /// mesmo que o usuário tenha mexido na lista no Obsidian.
    /// </summary>
    public static string HashOf(string item) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(item))).AsSpan(0, HashLength / 2));

    /// <summary>Quantos caracteres hexadecimais tem a assinatura de <see cref="HashOf"/>.</summary>
    public const int HashLength = 8;

    /// <summary>
    /// O Item que um botão aponta: o da posição <paramref name="index"/> se ele ainda tem a assinatura, senão o primeiro Item com
    /// ela (o usuário mexeu na lista); null se o Item sumiu.
    /// </summary>
    public static ItemNoArquivo? FindItem(IReadOnlyList<ItemNoArquivo> items, int index, string hash) =>
        index < items.Count && HashOf(items[index].Texto).Equals(hash, StringComparison.OrdinalIgnoreCase)
            ? items[index]
            : items.FirstOrDefault(item => HashOf(item.Texto).Equals(hash, StringComparison.OrdinalIgnoreCase));

    /// <summary>O texto da lista com o Item da linha <paramref name="linha"/> marcado, se estava pendente, ou pendente, se estava marcado.</summary>
    public static string Toggle(string text, int linha)
    {
        var lines = VaultFiles.SplitLines(text, out var crlf);
        lines[linha] = Box().Replace(lines[linha], match => match.Groups[1].Value + (match.Groups[2].Value == " " ? "x" : " ") + match.Groups[3].Value);
        return string.Join(crlf ? "\r\n" : "\n", lines);
    }

    /// <summary>Os Itens do arquivo, na ordem: as linhas <c>- [ ] texto</c> e <c>- [x] texto</c> depois do frontmatter.</summary>
    public static IReadOnlyList<ItemNoArquivo> Items(string text)
    {
        var lines = VaultFiles.SplitLines(text, out _);
        var items = new List<ItemNoArquivo>();
        for (var i = FirstLineAfterFrontmatter(lines); i < lines.Count; i++)
        {
            var match = ItemLine().Match(lines[i]);
            if (match.Success)
            {
                var (texto, valor) = Dinheiro.SepararSufixo(match.Groups[2].Value);
                items.Add(new ItemNoArquivo(i, match.Groups[1].Value != " ", texto, valor));
            }
        }

        return items;
    }

    /// <summary>O título do bloco de Recibos no fim da lista: os Itens novos entram antes dele.</summary>
    public const string RecibosHeading = "## Recibos";

    /// <summary>
    /// O texto da lista com os Itens novos no fim (ou logo antes do bloco <see cref="RecibosHeading"/>, se a lista tem um), cada um
    /// pendente, e as linhas de <paramref name="reativar"/> (Itens que estavam marcados) de volta a pendente, sem o valor que um
    /// Recibo tinha posto: é uma compra nova. O resto do arquivo e o padrão de quebra de linha (CRLF ou LF) ficam como estavam.
    /// </summary>
    public static string Apply(string text, IReadOnlyCollection<int> reativar, IReadOnlyList<string> novos)
    {
        var lines = VaultFiles.SplitLines(text, out var crlf);
        foreach (var line in reativar)
        {
            var reactivated = Box().Replace(lines[line], "$1 $3");
            var (withoutValue, valor) = Dinheiro.SepararSufixo(reactivated.TrimEnd());
            lines[line] = valor is null ? reactivated : withoutValue;
        }

        if (novos.Count > 0)
        {
            var firstBody = FirstLineAfterFrontmatter(lines);
            var heading = lines.FindIndex(firstBody, line => line.TrimEnd() == RecibosHeading);
            if (heading >= 0)
                InsertBeforeRecibos(lines, firstBody, heading, novos);
            else
                AppendAtEnd(lines, firstBody, novos);
        }

        return string.Join(crlf ? "\r\n" : "\n", lines);
    }

    private static void AppendAtEnd(List<string> lines, int firstBody, IReadOnlyList<string> novos)
    {
        while (lines.Count > firstBody && lines[^1].Trim().Length == 0)
            lines.RemoveAt(lines.Count - 1);

        // Sem nada depois do frontmatter (o usuário apagou os Itens), a linha em branco que separa os dois volta.
        if (lines.Count == firstBody && firstBody > 0)
            lines.Add("");

        lines.AddRange(novos.Select(item => $"- [ ] {item}"));
        lines.Add("");
    }

    /// <summary>Põe os Itens novos logo depois do último Item, antes das linhas em branco que separam o bloco de Recibos.</summary>
    private static void InsertBeforeRecibos(List<string> lines, int firstBody, int heading, IReadOnlyList<string> novos)
    {
        var at = heading;
        while (at > firstBody && lines[at - 1].Trim().Length == 0)
            at--;

        // Sem linha em branco entre o último Item e o título, uma volta para separá-los.
        var separator = at == heading ? [""] : Array.Empty<string>();
        lines.InsertRange(at, novos.Select(item => $"- [ ] {item}").Concat(separator));
    }

    /// <summary>
    /// Separa o que o usuário mandou entre Itens novos, os que já estão pendentes e os que estavam marcados (e voltam), comparando
    /// com <see cref="Normalize"/>. Um Item repetido na própria mensagem conta uma vez. <paramref name="reativar"/> recebe as linhas
    /// do arquivo dos Itens marcados que voltam.
    /// </summary>
    public static ResultadoDaAdicao Classify(IReadOnlyList<ItemNoArquivo> existentes, IReadOnlyList<string> itens, out List<int> reativar)
    {
        var pendentes = existentes.Where(i => !i.Marcado).Select(i => Normalize(i.Texto)).ToHashSet();
        var marcados = existentes.Where(i => i.Marcado).ToLookup(i => Normalize(i.Texto), i => i.Linha);
        var vistos = new HashSet<string>();

        List<string> adicionados = [], jaEstavam = [], voltaram = [];
        reativar = [];
        foreach (var item in itens)
        {
            var key = Normalize(item);
            if (!vistos.Add(key))
                continue;

            if (pendentes.Contains(key))
            {
                jaEstavam.Add(item);
            }
            else if (marcados[key].Any())
            {
                voltaram.Add(item);
                reativar.AddRange(marcados[key]);
            }
            else
            {
                adicionados.Add(item);
            }
        }

        return new ResultadoDaAdicao(false, adicionados, jaEstavam, voltaram);
    }

    /// <summary>O texto de uma lista nova: o frontmatter, uma linha em branco e os Itens.</summary>
    public static string Render(TipoDeLista tipo, DateTimeOffset criadaEm, IReadOnlyList<string> items) =>
        $"{VaultFiles.FrontmatterDelimiter}\n" +
        $"tipo: {tipo.ToText()}\n" +
        $"status: {StatusDaLista.Ativa.ToText()}\n" +
        $"criada_em: {FusoLisboa.Iso(criadaEm)}\n" +
        $"{VaultFiles.FrontmatterDelimiter}\n\n" +
        string.Concat(items.Select(item => $"- [ ] {item}\n"));

    /// <summary>O índice da primeira linha depois do frontmatter; 0 se o arquivo não tem um frontmatter fechado.</summary>
    private static int FirstLineAfterFrontmatter(List<string> lines)
    {
        if (lines.Count == 0 || lines[0].TrimEnd() != VaultFiles.FrontmatterDelimiter)
            return 0;

        for (var i = 1; i < lines.Count; i++)
        {
            if (lines[i].TrimEnd() == VaultFiles.FrontmatterDelimiter)
                return i + 1;
        }

        return 0;
    }

    [GeneratedRegex(@"^(?:[-*•](?:\s+|$))?(?:\[[ xX]\]\s*)?")]
    private static partial Regex LeadingMarker();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^\s*- \[([ xX])\][ \t]+(\S.*?)\s*$")]
    private static partial Regex ItemLine();

    [GeneratedRegex(@"^(\s*- \[)([ xX])(\])")]
    private static partial Regex Box();
}
