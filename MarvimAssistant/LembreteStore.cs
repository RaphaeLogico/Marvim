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

/// <summary>Resultado de tentar cancelar um Lembrete.</summary>
public enum ResultadoDoCancelamento
{
    Cancelado,
    NaoEncontrado,
    JaEnviado,
    JaCancelado,
    JaFalhou,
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
    private const string AttemptsKey = "tentativas";
    private const string NextAttemptKey = "proxima_tentativa";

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
            return new Lembrete(messageId, LembreteStatus.AguardandoHorario, null, path, text);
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

    /// <summary>
    /// Cancela o Lembrete enquanto ele ainda não foi enviado (<see cref="LembreteStatus.AguardandoHorario"/> ou
    /// <see cref="LembreteStatus.Pendente"/>). O arquivo fica no Vault, com o estado <see cref="LembreteStatus.Cancelado"/>.
    /// </summary>
    public async Task<ResultadoDoCancelamento> CancelAsync(int messageId, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var folder = Path.Combine(vaultPath, VaultFiles.LembretesFolder);
            if (!Directory.Exists(folder) || FindIn(folder, messageId) is not { } lembrete)
                return ResultadoDoCancelamento.NaoEncontrado;

            switch (lembrete.Status)
            {
                case LembreteStatus.Enviado:
                    return ResultadoDoCancelamento.JaEnviado;
                case LembreteStatus.Cancelado:
                    return ResultadoDoCancelamento.JaCancelado;
                case LembreteStatus.Falhou:
                    return ResultadoDoCancelamento.JaFalhou;
                case LembreteStatus.AguardandoHorario or LembreteStatus.Pendente:
                    break;
                default:
                    throw new InvalidOperationException($"Estado de Lembrete sem regra de cancelamento: {lembrete.Status}");
            }

            await RewriteFrontmatterAsync(lembrete.Path, new Dictionary<string, string>
            {
                [StatusKey] = LembreteStatus.Cancelado.ToText(),
            }, ct);
            return ResultadoDoCancelamento.Cancelado;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Os Lembretes <see cref="LembreteStatus.Pendente"/> cujo horário já chegou, do mais antigo para o mais novo.
    /// Um arquivo ilegível ou inválido é ignorado, com aviso: não pode travar o disparo dos outros.
    /// </summary>
    public async Task<IReadOnlyList<Lembrete>> ListDueAsync(DateTimeOffset now, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var folder = Path.Combine(vaultPath, VaultFiles.LembretesFolder);
            if (!Directory.Exists(folder))
                return [];

            var due = new List<Lembrete>();
            foreach (var file in Directory.EnumerateFiles(folder, "*.md"))
            {
                try
                {
                    if (TryRead(file) is { } lembrete && lembrete.IsDue(now))
                        due.Add(lembrete);
                }
                catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
                {
                    logger.LogWarning(ex, "Não foi possível ler o Lembrete {File}; fica para o próximo ciclo", file);
                }
            }

            return due.OrderBy(l => l.RemindAt).ThenBy(l => l.MessageId).ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Relê o Lembrete no disco, logo antes de enviá-lo: devolve o que está no arquivo agora se ele ainda é
    /// <see cref="LembreteStatus.Pendente"/> e está na hora de tentar, ou null se o usuário o cancelou, adiou ou apagou.
    /// </summary>
    public async Task<Lembrete?> ReloadDueAsync(Lembrete lembrete, DateTimeOffset now, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            return File.Exists(lembrete.Path) && TryRead(lembrete.Path) is { } current && current.IsDue(now) ? current : null;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Marca como <see cref="LembreteStatus.Enviado"/> um Lembrete que acabou de ser enviado. Ver <see cref="ChangeIfPendingAsync"/>.</summary>
    public Task<bool> MarkSentAsync(Lembrete lembrete, CancellationToken ct) =>
        ChangeIfPendingAsync(lembrete, new Dictionary<string, string> { [StatusKey] = LembreteStatus.Enviado.ToText() }, ct);

    /// <summary>Marca como <see cref="LembreteStatus.Falhou"/> um Lembrete que o Telegram recusou de vez. Ver <see cref="ChangeIfPendingAsync"/>.</summary>
    public Task<bool> MarkFailedAsync(Lembrete lembrete, CancellationToken ct) =>
        ChangeIfPendingAsync(lembrete, new Dictionary<string, string> { [StatusKey] = LembreteStatus.Falhou.ToText() }, ct);

    /// <summary>
    /// Registra uma tentativa de envio que falhou mas pode dar certo depois: o Lembrete continua pendente, com a
    /// contagem de tentativas e a hora a partir da qual o disparo volta a tentar. Ver <see cref="ChangeIfPendingAsync"/>.
    /// </summary>
    public Task<bool> RegisterFailureAsync(Lembrete lembrete, int tentativas, DateTimeOffset proximaTentativa, CancellationToken ct) =>
        ChangeIfPendingAsync(lembrete, new Dictionary<string, string>
        {
            [AttemptsKey] = tentativas.ToString(CultureInfo.InvariantCulture),
            [NextAttemptKey] = FusoLisboa.Iso(FusoLisboa.ToLisbon(proximaTentativa)),
        }, ct);

    /// <summary>
    /// Troca propriedades de um Lembrete só se no arquivo ele ainda está <see cref="LembreteStatus.Pendente"/>. Se o
    /// usuário o cancelou enquanto o envio acontecia, o arquivo fica como o usuário deixou e o resultado é false.
    /// </summary>
    private async Task<bool> ChangeIfPendingAsync(Lembrete lembrete, Dictionary<string, string> changes, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            if (TryRead(lembrete.Path) is not { Status: LembreteStatus.Pendente })
                return false;

            await RewriteFrontmatterAsync(lembrete.Path, changes, ct);
            return true;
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
        if (ReadFile(file) is not { } parts)
            return null; // Não começa com frontmatter: nota qualquer na pasta.

        var (properties, body) = parts;

        if (!properties.TryGetValue(MessageIdKey, out var rawId) || !int.TryParse(rawId, CultureInfo.InvariantCulture, out var messageId))
            return null; // Não é um Lembrete do Marvim: nota qualquer na pasta.

        if (!properties.TryGetValue(StatusKey, out var rawStatus) || !LembreteStatusText.TryParse(rawStatus, out var status))
        {
            logger.LogWarning("Lembrete ignorado, status inválido em {File}: {Status}", file, rawStatus);
            return null;
        }

        DateTimeOffset? remindAt = null;
        if (properties.TryGetValue(RemindAtKey, out var rawRemindAt) && rawRemindAt.Length > 0)
        {
            if (!FusoLisboa.TryParse(rawRemindAt, out var parsed))
            {
                logger.LogWarning("Lembrete ignorado, remind_at inválido em {File}: {RemindAt}", file, rawRemindAt);
                return null;
            }

            remindAt = parsed;
        }

        var attempts = 0;
        if (properties.TryGetValue(AttemptsKey, out var rawAttempts) && rawAttempts.Length > 0
            && !(int.TryParse(rawAttempts, CultureInfo.InvariantCulture, out attempts) && attempts >= 0))
        {
            logger.LogWarning("tentativas ignorada, inválida em {File}: {Attempts}", file, rawAttempts);
            attempts = 0;
        }

        // Uma proxima_tentativa ilegível não pode esconder o Lembrete: é ignorada, e ele é tentado já.
        DateTimeOffset? nextAttempt = null;
        if (properties.TryGetValue(NextAttemptKey, out var rawNextAttempt) && rawNextAttempt.Length > 0)
        {
            if (FusoLisboa.TryParse(rawNextAttempt, out var parsedNextAttempt))
                nextAttempt = parsedNextAttempt;
            else
                logger.LogWarning("proxima_tentativa ignorada, inválida em {File}: {NextAttempt}", file, rawNextAttempt);
        }

        return new Lembrete(messageId, status, remindAt, file, body, attempts, nextAttempt);
    }

    /// <summary>
    /// As propriedades do frontmatter (<c>chave: valor</c>) e o texto que vem depois dele, ou null se o arquivo
    /// não começa com um frontmatter fechado.
    /// </summary>
    private static (Dictionary<string, string> Properties, string Body)? ReadFile(string file)
    {
        var lines = File.ReadAllText(file).Split('\n');
        if (lines[0].TrimEnd() != VaultFiles.FrontmatterDelimiter)
            return null;

        var properties = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.TrimEnd() == VaultFiles.FrontmatterDelimiter)
                return (properties, string.Join('\n', lines[(i + 1)..]).Trim());

            if (line.IndexOf(':') is var colon and > 0)
                properties[line[..colon].Trim()] = line[(colon + 1)..].Trim();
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
