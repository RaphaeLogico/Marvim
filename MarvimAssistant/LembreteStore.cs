using System.Globalization;
using Microsoft.Extensions.Logging;

namespace MarvimAssistant;

/// <summary>Resultado de tentar agendar um Lembrete.</summary>
public enum ResultadoDoAgendamento
{
    Agendado,
    NaoEncontrado,
    JaAgendado,
    HorarioPassou,
}

/// <summary>
/// Guarda os Lembretes em <c>Lembretes/</c> no Vault, um arquivo por Lembrete. O arquivo é a fonte da verdade:
/// cada operação relê o disco, então o que o usuário editou à mão no Obsidian vale. As trocas de estado
/// são serializadas por um lock (o bot é um processo só) e gravadas de forma atômica.
/// </summary>
public sealed class LembreteStore(string vaultPath, ILogger logger)
{
    private const string StatusKey = "status";
    private const string RemindAtKey = "remind_at";
    private const string MessageIdKey = "telegram_message_id";

    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>
    /// Grava um Lembrete <see cref="LembreteStatus.AguardandoHorario"/> para a mensagem, ou devolve o que já existe
    /// para ela (uma mensagem reprocessada depois de uma queda não gera um segundo Lembrete).
    /// </summary>
    public async Task<Lembrete> CreateOrGetAsync(int messageId, DateTime utcDate, string text, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            if (!Directory.Exists(vaultPath))
                throw new DirectoryNotFoundException($"Vault não encontrado: {vaultPath}");

            var folder = Directory.CreateDirectory(Path.Combine(vaultPath, VaultFiles.LembretesFolder)).FullName;
            if (FindIn(folder, messageId) is { } existing)
                return existing;

            var created = FusoLisboa.ToLisbon(utcDate);
            var title = NotaComposer.TitleFrom(text);
            var datePrefix = $"{created:yyyy-MM-dd HHmm}";
            var fileStem = title.Length > 0 ? $"{datePrefix} - {title}" : datePrefix;

            var path = await VaultFiles.WriteNewFileAsync(folder, fileStem, Render(messageId, created, text), ct);
            return new Lembrete(messageId, LembreteStatus.AguardandoHorario, null, path);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Marca o Lembrete como <see cref="LembreteStatus.Pendente"/> para o horário, se ele ainda aguarda um e o horário
    /// ainda não passou. O estado do Lembrete é conferido primeiro: um toque velho num Lembrete já agendado deve
    /// dizer isso, e não que o horário passou.
    /// </summary>
    public async Task<ResultadoDoAgendamento> ScheduleAsync(int messageId, DateTimeOffset remindAt, DateTimeOffset now, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var folder = Path.Combine(vaultPath, VaultFiles.LembretesFolder);
            if (!Directory.Exists(folder) || FindIn(folder, messageId) is not { } lembrete)
                return ResultadoDoAgendamento.NaoEncontrado;

            if (lembrete.Status != LembreteStatus.AguardandoHorario)
                return ResultadoDoAgendamento.JaAgendado;

            if (remindAt <= now)
                return ResultadoDoAgendamento.HorarioPassou;

            await RewriteFrontmatterAsync(lembrete.Path, new Dictionary<string, string>
            {
                [StatusKey] = LembreteStatus.Pendente.ToText(),
                [RemindAtKey] = FusoLisboa.Iso(remindAt),
            }, ct);
            return ResultadoDoAgendamento.Agendado;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static string Render(int messageId, DateTimeOffset created, string text) =>
        $"{VaultFiles.FrontmatterDelimiter}\n" +
        $"created: {FusoLisboa.Iso(created)}\n" +
        "source: telegram\n" +
        $"{Nota.MessageIdLine(messageId)}\n" +
        $"{StatusKey}: {LembreteStatus.AguardandoHorario.ToText()}\n" +
        $"{RemindAtKey}:\n" +
        "tentativas: 0\n" +
        "proxima_tentativa:\n" +
        $"{VaultFiles.FrontmatterDelimiter}\n\n{text}";

    /// <summary>
    /// Procura na pasta o Lembrete da mensagem. Arquivos com frontmatter inválido são ignorados, com aviso. Um arquivo
    /// que não pôde ser lido (o Obsidian pode estar segurando-o) também, mas, se o Lembrete não aparece entre os outros,
    /// a busca falha em vez de dizer "não existe": ele pode ser justamente o arquivo ilegível, e criar outro duplicaria.
    /// </summary>
    private Lembrete? FindIn(string folder, int messageId)
    {
        Exception? unreadable = null;
        foreach (var file in Directory.EnumerateFiles(folder, "*.md"))
        {
            try
            {
                if (TryRead(file) is { } lembrete && lembrete.MessageId == messageId)
                    return lembrete;
            }
            catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
            {
                logger.LogWarning(ex, "Não foi possível ler o Lembrete {File}", file);
                unreadable ??= ex;
            }
        }

        if (unreadable is not null)
            throw new IOException($"Não foi possível ler todos os Lembretes; o da mensagem {messageId} pode estar entre os ilegíveis", unreadable);

        return null;
    }

    private Lembrete? TryRead(string file)
    {
        var properties = ReadFrontmatter(file);
        if (properties is null
            || !properties.TryGetValue(MessageIdKey, out var rawId) || !int.TryParse(rawId, CultureInfo.InvariantCulture, out var messageId))
            return null; // Não é um Lembrete do Marvim: nota qualquer na pasta.

        if (!properties.TryGetValue(StatusKey, out var rawStatus) || !LembreteStatusText.TryParse(rawStatus, out var status))
        {
            logger.LogWarning("Lembrete ignorado, status inválido em {File}: {Status}", file, rawStatus);
            return null;
        }

        DateTimeOffset? remindAt = null;
        if (properties.TryGetValue(RemindAtKey, out var rawRemindAt) && rawRemindAt.Length > 0)
        {
            if (!DateTimeOffset.TryParse(rawRemindAt, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            {
                logger.LogWarning("Lembrete ignorado, remind_at inválido em {File}: {RemindAt}", file, rawRemindAt);
                return null;
            }

            remindAt = parsed;
        }

        return new Lembrete(messageId, status, remindAt, file);
    }

    /// <summary>As propriedades do frontmatter (<c>chave: valor</c>), ou null se o arquivo não começa com um.</summary>
    private static Dictionary<string, string>? ReadFrontmatter(string file)
    {
        var properties = new Dictionary<string, string>(StringComparer.Ordinal);
        var insideFrontmatter = false;
        foreach (var line in File.ReadLines(file))
        {
            if (!insideFrontmatter)
            {
                if (line.TrimEnd() != VaultFiles.FrontmatterDelimiter)
                    return null;

                insideFrontmatter = true;
            }
            else if (line.TrimEnd() == VaultFiles.FrontmatterDelimiter)
            {
                return properties;
            }
            else if (line.IndexOf(':') is var colon and > 0)
            {
                properties[line[..colon].Trim()] = line[(colon + 1)..].Trim();
            }
        }

        return null; // Frontmatter nunca fechado.
    }

    /// <summary>
    /// Troca o valor de algumas propriedades do frontmatter (e acrescenta as que o usuário apagou) e mantém o resto do
    /// arquivo como está: outras propriedades, ordem, quebras de linha e o texto. Grava num arquivo temporário e o põe
    /// no lugar com <see cref="File.Replace(string, string, string?)"/>, para nunca deixar um Lembrete pela metade.
    /// </summary>
    private static async Task RewriteFrontmatterAsync(string path, IReadOnlyDictionary<string, string> changes, CancellationToken ct)
    {
        var lines = (await File.ReadAllTextAsync(path, ct)).Split('\n').ToList();
        var pending = new Dictionary<string, string>(changes);
        var opened = false;
        var closing = -1;
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i].TrimEnd();
            if (line == VaultFiles.FrontmatterDelimiter)
            {
                if (opened)
                {
                    closing = i;
                    break;
                }

                opened = true;
            }
            else if (opened && line.IndexOf(':') is var colon and > 0 && pending.Remove(line[..colon].Trim(), out var value))
            {
                lines[i] = $"{line[..colon].Trim()}: {value}{LineEnding(lines[i])}";
            }
        }

        if (closing < 0)
            throw new IOException($"O frontmatter de {path} não fecha; o Lembrete não foi alterado");

        var ending = LineEnding(lines[closing]);
        foreach (var (key, value) in pending)
            lines.Insert(closing++, $"{key}: {value}{ending}");

        var temp = path + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temp, string.Join('\n', lines), VaultFiles.Utf8NoBom, ct);
            File.Replace(temp, path, destinationBackupFileName: null);
        }
        catch
        {
            VaultFiles.DeleteQuietly(temp);
            throw;
        }
    }

    /// <summary>O <c>\r</c> que sobra no fim da linha quando o arquivo usa CRLF, para a linha reescrita manter o padrão.</summary>
    private static string LineEnding(string line) => line.EndsWith('\r') ? "\r" : "";
}
