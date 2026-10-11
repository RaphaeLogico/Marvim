namespace MarvimAssistant.Tests;

/// <summary>O download de arquivos do Telegram nos testes: devolve bytes conhecidos por <c>file_id</c> e pode falhar de propósito. Seguro entre threads.</summary>
internal sealed class FakeArquivos : IArquivosDoTelegram
{
    private readonly object _gate = new();
    private readonly Dictionary<string, byte[]> _files = [];
    private readonly List<string> _downloads = [];

    /// <summary>Cada <c>file_id</c> que foi baixado (inclusive as tentativas que falharam), numa cópia.</summary>
    public List<string> Downloads
    {
        get
        {
            lock (_gate)
                return [.. _downloads];
        }
    }

    /// <summary>Decide, a cada tentativa (<c>file_id</c>, número da tentativa do mesmo arquivo, a partir de 1), se o download lança.</summary>
    public Func<string, int, Exception?>? Failure { get; set; }

    /// <summary>Roda depois de o conteúdo ser escrito no destino (o download deu certo): pode, por exemplo, desligar o bot.</summary>
    public Action<string>? AfterDownload { get; set; }

    /// <summary>Quando uma tentativa falha (<see cref="Failure"/>), escreve antes o primeiro byte: o download morreu no meio.</summary>
    public bool WriteBeforeFailing { get; set; }

    public FakeArquivos With(string fileId, params byte[] content)
    {
        lock (_gate)
            _files[fileId] = content;
        return this;
    }

    public async Task DownloadAsync(string fileId, Stream destination, CancellationToken ct)
    {
        byte[] content;
        int attempt;
        lock (_gate)
        {
            _downloads.Add(fileId);
            attempt = _downloads.Count(id => id == fileId);
            if (!_files.TryGetValue(fileId, out content!))
                throw new FileNotFoundException($"O Telegram não conhece o arquivo {fileId}");
        }

        if (Failure?.Invoke(fileId, attempt) is { } failure)
        {
            if (WriteBeforeFailing)
                await destination.WriteAsync(content.AsMemory(0, 1), ct);

            throw failure;
        }

        await destination.WriteAsync(content, ct);
        AfterDownload?.Invoke(fileId);
    }
}
