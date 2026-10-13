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

/// <summary>O que o toque num botão de Item fez.</summary>
public enum ResultadoDoToque
{
    /// <summary>O Item foi marcado ou desmarcado.</summary>
    Alternado,

    /// <summary>O Item do botão não está mais na lista (o usuário a editou no Obsidian); nada foi gravado.</summary>
    ItemMudou,

    /// <summary>A lista do botão já foi concluída; nada foi gravado.</summary>
    ListaConcluida,

    /// <summary>Nenhuma lista tem o <c>criada_em</c> do botão.</summary>
    ListaInexistente,
}

/// <param name="Lista">A lista como ficou (ou como está, se nada foi gravado); null quando ela não existe ou já foi concluída.</param>
public sealed record ToqueNoItem(ResultadoDoToque Resultado, ListaComItens? Lista);

/// <summary>O que concluir a lista fez.</summary>
/// <param name="Lista">A lista que foi concluída; null se não havia lista ativa do tipo (e nada foi gravado).</param>
/// <param name="Comprados">Quantos Itens estavam marcados como comprados.</param>
/// <param name="Pendentes">Os Itens que não foram comprados, como estão no arquivo.</param>
public sealed record ConclusaoDaLista(ListaDeCompras? Lista, int Comprados, IReadOnlyList<string> Pendentes);

/// <summary>O que passar os pendentes de uma lista concluída fez.</summary>
/// <param name="ListaInexistente">Nenhuma lista tem o <c>criada_em</c> do botão; nada foi gravado.</param>
/// <param name="Passaram">Quantos Itens ainda estavam pendentes na lista concluída (todos estão, agora, na lista ativa).</param>
/// <param name="Mudou">A lista ativa foi criada ou recebeu Itens.</param>
public sealed record PassagemDosPendentes(bool ListaInexistente, int Passaram, bool Mudou);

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
    private const string ConcluidaEmKey = "concluida_em";

    /// <summary>O que o nome do arquivo ganha no fim quando a lista é concluída.</summary>
    private const string ConcluidaSuffix = " ✅";

    /// <summary>
    /// Acrescenta os Itens à lista ativa do tipo, criando a lista se não houver uma. Um Item que já está pendente não entra de novo
    /// e um que estava marcado volta a ficar pendente. Tenta até <see cref="Retentativa.MaxAttempts"/> vezes e devolve null se todas
    /// falharem. O Painel é refeito em seguida, de melhor esforço.
    /// <see cref="OperationCanceledException"/> é a única exceção deixada passar (o bot está sendo desligado).
    /// </summary>
    public async Task<ResultadoDaAdicao?> AddAsync(TipoDeLista tipo, IReadOnlyList<string> itens, DateTimeOffset now, CancellationToken ct)
    {
        return await RunAsync(() => AddOnceAsync(tipo, itens, now, ct), $"anotar na lista {tipo.ComArtigo()}", result => result.Mudou, ct);
    }

    private async Task<ResultadoDaAdicao> AddOnceAsync(TipoDeLista tipo, IReadOnlyList<string> itens, DateTimeOffset now, CancellationToken ct)
    {
        if (!Directory.Exists(vaultPath))
            throw new DirectoryNotFoundException($"Vault não encontrado: {vaultPath}");

        var folder = Directory.CreateDirectory(Path.Combine(vaultPath, VaultFiles.ComprasFolder)).FullName;
        var ativa = FindList(listas => ActiveOf(listas, tipo));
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

    /// <summary>A lista ativa do tipo com os Itens que o arquivo tem agora; null se não há lista ativa.</summary>
    /// <exception cref="IOException">Algum arquivo de <c>Compras/</c> não pôde ser lido e a lista ativa não apareceu entre os outros.</exception>
    public ListaComItens? ReadActive(TipoDeLista tipo) =>
        FindList(listas => ActiveOf(listas, tipo)) is { } ativa
            ? new ListaComItens(ativa, ChecklistDeCompras.Items(File.ReadAllText(ativa.Path)))
            : null;

    /// <summary>
    /// Marca como comprado o Item que o botão aponta, ou o desmarca. Se a posição do botão não bate (o usuário mexeu na lista no
    /// Obsidian), o Item é procurado pela assinatura. Tenta até <see cref="Retentativa.MaxAttempts"/> vezes e devolve null se
    /// todas falharem.
    /// <see cref="OperationCanceledException"/> é a única exceção deixada passar (o bot está sendo desligado).
    /// </summary>
    public async Task<ToqueNoItem?> ToggleAsync(BotaoDeItem botao, CancellationToken ct)
    {
        return await RunAsync(() => ToggleOnceAsync(botao, ct), "marcar o Item da lista", result => result.Resultado == ResultadoDoToque.Alternado, ct);
    }

    /// <summary>
    /// Grava a Conciliação de um Recibo na lista ativa do tipo (ver <see cref="ChecklistDeCompras.Reconcile"/>), numa reescrita atômica.
    /// Se não sobrou nenhum Item pendente, a lista é concluída na mesma gravação (como o <c>/feito</c>, com o check no nome). Só vale se
    /// a lista ativa é a que o Recibo viu (o mesmo <c>criada_em</c>): senão nada é gravado e o resultado diz que a lista não está
    /// disponível. Tenta até <see cref="Retentativa.MaxAttempts"/> vezes e devolve null se todas falharem; o Painel é refeito em seguida.
    /// <see cref="OperationCanceledException"/> é a única exceção deixada passar (o bot está sendo desligado).
    /// </summary>
    /// <param name="listaCriadaEm">O <c>criada_em</c> da lista que o Recibo viu, em segundos Unix.</param>
    public async Task<ResultadoDaConciliacao?> ReconcileAsync(
        TipoDeLista tipo, long listaCriadaEm, IReadOnlyList<string> pendentes, LeituraDoRecibo leitura, string anexo, DateTimeOffset now, CancellationToken ct)
    {
        return await RunAsync(
            () => ReconcileOnceAsync(tipo, listaCriadaEm, pendentes, leitura, anexo, now, ct), $"conciliar o Recibo na lista {tipo.ComArtigo()}", result => result.ListaDisponivel, ct);
    }

    private async Task<ResultadoDaConciliacao> ReconcileOnceAsync(
        TipoDeLista tipo, long listaCriadaEm, IReadOnlyList<string> pendentes, LeituraDoRecibo leitura, string anexo, DateTimeOffset now, CancellationToken ct)
    {
        if (FindList(listas => ActiveOf(listas, tipo)) is not { } ativa || ativa.CriadaEm.ToUnixTimeSeconds() != listaCriadaEm)
            return ResultadoDaConciliacao.ListaIndisponivel;

        var (text, resultado) = ChecklistDeCompras.Reconcile(await File.ReadAllTextAsync(ativa.Path, ct), pendentes, leitura, anexo, now);
        if (resultado.ListaConcluida)
        {
            text = VaultFiles.WithFrontmatterProperties(text, new Dictionary<string, string>
            {
                [StatusKey] = StatusDaLista.Concluida.ToText(),
                [ConcluidaEmKey] = FusoLisboa.Iso(now),
            });
        }

        await VaultFiles.ReplaceAtomicallyAsync(ativa.Path, text, ct);
        if (resultado.ListaConcluida)
            MarkTitleAsConcluded(ativa);

        return resultado;
    }

    /// <summary>
    /// Dá a lista ativa do tipo por concluída: o <c>status</c> vira <c>concluida</c> e entra o <c>concluida_em</c>. Os Itens ficam
    /// como estão (os pendentes continuam <c>- [ ]</c>, como registro do que faltou). Tenta até <see cref="Retentativa.MaxAttempts"/>
    /// vezes e devolve null se todas falharem; sem lista ativa devolve uma conclusão sem lista.
    /// <see cref="OperationCanceledException"/> é a única exceção deixada passar (o bot está sendo desligado).
    /// </summary>
    public async Task<ConclusaoDaLista?> ConcludeAsync(TipoDeLista tipo, DateTimeOffset now, CancellationToken ct)
    {
        return await RunAsync(() => ConcludeOnceAsync(tipo, now, ct), $"concluir a lista {tipo.ComArtigo()}", result => result.Lista is not null, ct);
    }

    private async Task<ConclusaoDaLista> ConcludeOnceAsync(TipoDeLista tipo, DateTimeOffset now, CancellationToken ct)
    {
        if (FindList(listas => ActiveOf(listas, tipo)) is not { } ativa)
            return new ConclusaoDaLista(null, 0, []);

        var text = await File.ReadAllTextAsync(ativa.Path, ct);
        var items = ChecklistDeCompras.Items(text);
        var updated = VaultFiles.WithFrontmatterProperties(text, new Dictionary<string, string>
        {
            [StatusKey] = StatusDaLista.Concluida.ToText(),
            [ConcluidaEmKey] = FusoLisboa.Iso(now),
        });
        await VaultFiles.ReplaceAtomicallyAsync(ativa.Path, updated, ct);
        return new ConclusaoDaLista(MarkTitleAsConcluded(ativa), items.Count(i => i.Marcado), ChecklistDeCompras.PendingTexts(items));
    }

    /// <summary>
    /// Põe <see cref="ConcluidaSuffix"/> no fim do nome do arquivo da lista concluída, que é o título dela no Obsidian. Se o nome com o
    /// sufixo já existe, tenta " (2)", " (3)"… depois dele, sem sobrescrever nada. De melhor esforço: a lista já está concluída pelo
    /// frontmatter, então, se o arquivo não pôde ser renomeado (o Obsidian o segura, por exemplo), ela fica com o nome antigo e a falha só vai para o log.
    /// </summary>
    private ListaDeCompras MarkTitleAsConcluded(ListaDeCompras lista)
    {
        var stem = Path.GetFileNameWithoutExtension(lista.Path);
        if (stem.Contains(ConcluidaSuffix, StringComparison.Ordinal))
            return lista;

        var folder = Path.GetDirectoryName(lista.Path)!;
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                var name = attempt == 1 ? $"{stem}{ConcluidaSuffix}" : $"{stem}{ConcluidaSuffix} ({attempt})";
                var target = Path.Combine(folder, name + ".md");
                try
                {
                    File.Move(lista.Path, target);
                    return lista with { Path = target };
                }
                catch (IOException) when (File.Exists(target))
                {
                    // O nome já está em uso: tenta o próximo.
                }
            }
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogWarning(ex, "A lista {File} foi concluída, mas não pôde ser renomeada", lista.Path);
            return lista;
        }
    }

    /// <summary>
    /// Leva os Itens que ainda estão pendentes na lista concluída do botão para a lista ativa do mesmo tipo no momento (criando-a se
    /// não houver), com as regras de duplicata de <see cref="AddAsync"/>. Os Itens continuam pendentes na lista concluída. Tenta até
    /// <see cref="Retentativa.MaxAttempts"/> vezes e devolve null se todas falharem.
    /// <see cref="OperationCanceledException"/> é a única exceção deixada passar (o bot está sendo desligado).
    /// </summary>
    public async Task<PassagemDosPendentes?> PassPendingAsync(BotaoDeConclusao botao, DateTimeOffset now, CancellationToken ct)
    {
        return await RunAsync(
            () => PassPendingOnceAsync(botao, now, ct), $"passar os pendentes da lista {botao.Tipo.ComArtigo()}", result => result.Mudou, ct);
    }

    private async Task<PassagemDosPendentes> PassPendingOnceAsync(BotaoDeConclusao botao, DateTimeOffset now, CancellationToken ct)
    {
        // Passar é da lista concluída, não da que já começou depois dela.
        if (FindByButton(botao.Tipo, botao.CriadaEm, StatusDaLista.Concluida) is not { } origem)
            return new PassagemDosPendentes(ListaInexistente: true, 0, Mudou: false);

        var pendentes = ChecklistDeCompras.PendingTexts(ChecklistDeCompras.Items(await File.ReadAllTextAsync(origem.Path, ct)));
        if (pendentes.Count == 0)
            return new PassagemDosPendentes(ListaInexistente: false, 0, Mudou: false);

        var adicao = await AddOnceAsync(botao.Tipo, pendentes, now, ct);
        return new PassagemDosPendentes(ListaInexistente: false, pendentes.Count, adicao.Mudou);
    }

    /// <summary>
    /// A lista a que um botão se refere (tipo e <c>criada_em</c> em segundos Unix). Duas listas do mesmo tipo podem ter nascido no
    /// mesmo segundo (uma foi concluída e a outra começou logo em seguida): <paramref name="status"/> diz de qual o botão é. Se
    /// nenhuma tem esse estado (o usuário mexeu no arquivo), vale a outra.
    /// </summary>
    private ListaDeCompras? FindByButton(TipoDeLista tipo, long criadaEm, StatusDaLista status) =>
        FindList(listas => listas
            .Where(l => l.Tipo == tipo && l.CriadaEm.ToUnixTimeSeconds() == criadaEm)
            .OrderBy(l => l.Status == status ? 0 : 1)
            .FirstOrDefault());

    private async Task<ToqueNoItem> ToggleOnceAsync(BotaoDeItem botao, CancellationToken ct)
    {
        // O botão de Item é da lista que o usuário vê: a ativa.
        var lista = FindByButton(botao.Tipo, botao.CriadaEm, StatusDaLista.Ativa);
        if (lista is null)
            return new ToqueNoItem(ResultadoDoToque.ListaInexistente, null);

        if (lista.Status == StatusDaLista.Concluida)
            return new ToqueNoItem(ResultadoDoToque.ListaConcluida, null);

        var text = await File.ReadAllTextAsync(lista.Path, ct);
        var items = ChecklistDeCompras.Items(text);
        if (ChecklistDeCompras.FindItem(items, botao.Index, botao.Hash) is not { } item)
            return new ToqueNoItem(ResultadoDoToque.ItemMudou, new ListaComItens(lista, items));

        var updated = ChecklistDeCompras.Toggle(text, item.Linha);
        await VaultFiles.ReplaceAtomicallyAsync(lista.Path, updated, ct);
        return new ToqueNoItem(ResultadoDoToque.Alternado, new ListaComItens(lista, ChecklistDeCompras.Items(updated)));
    }

    /// <summary>
    /// Roda uma operação do store com a retentativa de sempre e, se ela mudou alguma lista, refaz o Painel (de melhor esforço).
    /// Devolve null se todas as tentativas falharem.
    /// </summary>
    /// <param name="description">O que a operação faz, no infinitivo, para o log.</param>
    /// <param name="changedLists">Diz, pelo resultado, se alguma lista foi criada ou alterada e o Painel precisa ser refeito.</param>
    private async Task<T?> RunAsync<T>(Func<Task<T>> operation, string description, Func<T, bool> changedLists, CancellationToken ct)
        where T : class
    {
        T? result = null;
        var saved = await Retentativa.TryAsync(async () => result = await operation(), logger, description, retryDelay, ct);
        if (!saved)
            return null;

        if (changedLists(result!))
            await RebuildPainelAsync(ct);

        return result;
    }

    /// <summary>
    /// A lista que <paramref name="choose"/> escolhe entre as Listas de Compras do Vault, ou null se nenhuma (inclusive se a pasta
    /// não existe). Um arquivo que não pôde ser lido (o Obsidian pode estar segurando-o) pode ser justamente a lista procurada, então,
    /// se ela não aparece entre os outros, a busca falha: concluir que não existe levaria a criar outra, ou a dizer que sumiu.
    /// </summary>
    private ListaDeCompras? FindList(Func<List<ListaDeCompras>, ListaDeCompras?> choose)
    {
        var folder = Path.Combine(vaultPath, VaultFiles.ComprasFolder);
        if (!Directory.Exists(folder))
            return null;

        var (listas, unreadable) = ReadLists(folder);
        var found = choose(listas);
        if (found is null && unreadable)
            throw new IOException("Não foi possível ler todas as listas; a procurada pode estar entre as ilegíveis");

        return found;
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

        // Um concluida_em ausente ou ilegível não esconde a lista: ela só fica sem data no Histórico.
        DateTimeOffset? concluidaEm = FusoLisboa.TryParse(Unquoted(properties, ConcluidaEmKey) ?? "", out var concluida) ? concluida : null;
        return new ListaDeCompras(tipo, status, criadaEm, file, concluidaEm);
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

            var content = PainelDeCompras.Render(
                ActiveOf(listas, TipoDeLista.Semana), ActiveOf(listas, TipoDeLista.Mes), listas.Where(l => l.Status == StatusDaLista.Concluida));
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
