using System.Globalization;
using Microsoft.Extensions.Logging;

namespace MarvimAssistant;

/// <summary>O que uma adição de Itens fez na lista: o que entrou, o que já estava lá e o que voltou a ficar pendente.</summary>
/// <param name="ListaCriada">A lista não existia (ou não estava ativa) e foi criada com esta adição.</param>
/// <param name="Adicionados">Os Itens novos, como o usuário os escreveu.</param>
/// <param name="JaEstavam">Os Itens que já estavam pendentes na lista e por isso não foram acrescentados.</param>
/// <param name="Voltaram">Os Itens que estavam marcados como comprados e voltaram a ficar pendentes.</param>
public sealed record ResultadoDaAdicao(
    bool ListaCriada, IReadOnlyList<string> Adicionados, IReadOnlyList<string> JaEstavam, IReadOnlyList<string> Voltaram)
{
    /// <summary>Se a adição mudou algum arquivo (senão todos os Itens já estavam pendentes).</summary>
    public bool Mudou => ListaCriada || Adicionados.Count > 0 || Voltaram.Count > 0;
}

/// <summary>
/// Guarda as Listas de Compras em <c>Compras/</c> no Vault, um arquivo por lista, mais o Painel de Compras. O arquivo é a fonte
/// da verdade: cada operação relê o disco, então o que o usuário editou à mão no Obsidian vale. As gravações são atômicas.
/// Os updates do Telegram chegam um de cada vez e nenhum outro processo do Marvim mexe na pasta, então não há lock.
/// </summary>
public sealed class ListaDeComprasStore(string vaultPath, ILogger logger, TimeSpan? retryDelay = null)
{
    private const string TipoKey = "tipo";
    private const string StatusKey = "status";
    private const string CriadaEmKey = "criada_em";

    /// <summary>
    /// Acrescenta os Itens à lista ativa do tipo, criando a lista se não houver uma. Um Item que já está pendente não entra de novo
    /// e um que estava marcado volta a ficar pendente. Tenta até <see cref="Retentativa.MaxAttempts"/> vezes e devolve null se todas
    /// falharem. O Painel é refeito em seguida, de melhor esforço.
    /// <see cref="OperationCanceledException"/> é a única exceção deixada passar (o bot está sendo desligado).
    /// </summary>
    public async Task<ResultadoDaAdicao?> AddAsync(TipoDeLista tipo, IReadOnlyList<string> itens, DateTimeOffset now, CancellationToken ct)
    {
        ResultadoDaAdicao? result = null;
        var saved = await Retentativa.TryAsync(
            async () => result = await AddOnceAsync(tipo, itens, now, ct), logger, $"anotar na lista {tipo.ComArtigo()}", retryDelay, ct);
        if (!saved)
            return null;

        if (result!.Mudou)
            await RebuildPainelAsync(ct);

        return result;
    }

    private async Task<ResultadoDaAdicao> AddOnceAsync(TipoDeLista tipo, IReadOnlyList<string> itens, DateTimeOffset now, CancellationToken ct)
    {
        if (!Directory.Exists(vaultPath))
            throw new DirectoryNotFoundException($"Vault não encontrado: {vaultPath}");

        var folder = Directory.CreateDirectory(Path.Combine(vaultPath, VaultFiles.ComprasFolder)).FullName;
        var (listas, unreadable) = ReadLists(folder);
        var ativa = ActiveOf(listas, tipo);

        // Um arquivo que não pôde ser lido (o Obsidian pode estar segurando-o) pode ser justamente a lista ativa: criar outra a duplicaria.
        if (ativa is null && unreadable)
            throw new IOException($"Não foi possível ler todas as listas; a lista ativa {tipo.ComArtigo()} pode estar entre as ilegíveis");

        if (ativa is null)
        {
            var stem = $"{tipo.NomeDoArquivo()} {now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
            // Numa lista nova todo Item é novo; a classificação só tira os repetidos da própria mensagem.
            var novos = ChecklistDeCompras.Classify([], itens, out _);
            await VaultFiles.WriteNewFileAsync(folder, stem, ChecklistDeCompras.Render(tipo, now, novos.Adicionados), ct);
            return novos with { ListaCriada = true };
        }

        var text = await File.ReadAllTextAsync(ativa.Path, ct);
        var result = ChecklistDeCompras.Classify(ChecklistDeCompras.Items(text), itens, out var reativar);
        if (result.Mudou)
            await VaultFiles.ReplaceAtomicallyAsync(ativa.Path, ChecklistDeCompras.Apply(text, reativar, result.Adicionados), ct);

        return result;
    }

    /// <summary>
    /// As Listas de Compras de <c>Compras/</c> e se algum arquivo não pôde ser lido. Arquivos sem frontmatter e o Painel são
    /// ignorados; um frontmatter sem <c>tipo</c>, <c>status</c> ou <c>criada_em</c> válidos também, com aviso.
    /// </summary>
    private (List<ListaDeCompras> Listas, bool Unreadable) ReadLists(string folder)
    {
        var listas = new List<ListaDeCompras>();
        var unreadable = false;
        foreach (var file in Directory.EnumerateFiles(folder, "*.md"))
        {
            if (Path.GetFileName(file).Equals(PainelDeCompras.FileName, StringComparison.OrdinalIgnoreCase))
                continue;

            try
            {
                if (TryRead(file) is { } lista)
                    listas.Add(lista);
            }
            catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
            {
                logger.LogWarning(ex, "Não foi possível ler a lista {File}", file);
                unreadable = true;
            }
        }

        return (listas, unreadable);
    }

    private ListaDeCompras? TryRead(string file)
    {
        if (VaultFiles.ParseFrontmatter(File.ReadAllText(file)) is not { } parts)
            return null; // Nota qualquer na pasta.

        var properties = parts.Properties;
        if (!TipoDeListaTexto.TryParse(Unquoted(properties, TipoKey), out var tipo)
            || !StatusDaListaTexto.TryParse(Unquoted(properties, StatusKey), out var status)
            || !FusoLisboa.TryParse(Unquoted(properties, CriadaEmKey) ?? "", out var criadaEm))
        {
            logger.LogWarning("Lista ignorada, tipo, status ou criada_em inválido em {File}", file);
            return null;
        }

        return new ListaDeCompras(tipo, status, criadaEm, file);
    }

    private static string? Unquoted(Dictionary<string, string> properties, string key) =>
        properties.TryGetValue(key, out var value) ? value.Trim('"', '\'') : null;

    /// <summary>
    /// A lista ativa do tipo. Só deve haver uma; se o usuário copiou um arquivo e há duas, vale a de <c>criada_em</c> mais recente.
    /// </summary>
    private ListaDeCompras? ActiveOf(IEnumerable<ListaDeCompras> listas, TipoDeLista tipo)
    {
        var ativas = listas
            .Where(l => l.Tipo == tipo && l.Status == StatusDaLista.Ativa)
            .OrderByDescending(l => l.CriadaEm).ThenByDescending(l => l.Path, StringComparer.Ordinal)
            .ToList();
        if (ativas.Count > 1)
            logger.LogWarning("Há {Count} listas ativas {Tipo}; vale a mais recente, {File}", ativas.Count, tipo.ComArtigo(), ativas[0].Path);

        return ativas.FirstOrDefault();
    }

    /// <summary>
    /// Refaz o Painel a partir dos arquivos das listas. De melhor esforço: ele é derivado e se corrige na próxima operação, então
    /// uma falha (ou um arquivo ilegível, que o deixaria incompleto) só vai para o log.
    /// </summary>
    private async Task RebuildPainelAsync(CancellationToken ct)
    {
        try
        {
            var folder = Path.Combine(vaultPath, VaultFiles.ComprasFolder);
            var (listas, unreadable) = ReadLists(folder);
            if (unreadable)
            {
                logger.LogWarning("O Painel de Compras não foi atualizado: alguma lista não pôde ser lida");
                return;
            }

            var content = PainelDeCompras.Render(ActiveOf(listas, TipoDeLista.Semana), ActiveOf(listas, TipoDeLista.Mes));
            var path = Path.Combine(folder, PainelDeCompras.FileName);
            if (!File.Exists(path))
                await File.WriteAllTextAsync(path, content, VaultFiles.Utf8NoBom, ct);
            else if (await File.ReadAllTextAsync(path, ct) != content)
                await VaultFiles.ReplaceAtomicallyAsync(path, content, ct);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogWarning(ex, "Não foi possível atualizar o Painel de Compras");
        }
    }
}
