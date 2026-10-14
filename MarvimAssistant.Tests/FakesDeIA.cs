namespace MarvimAssistant.Tests;

/// <summary>A leitura de Recibos nos testes: devolve uma leitura pronta (ou lança de propósito) e guarda o que recebeu. Seguro entre threads.</summary>
internal sealed class FakeLeitorDeRecibos : ILeitorDeRecibos
{
    private readonly object _gate = new();
    private readonly List<ChamadaDeLeitura> _calls = [];

    public bool AceitaPdf { get; set; } = true;

    /// <summary>A leitura devolvida. Nula, a chamada lança <see cref="IANaoConfiguradaException"/> (para um teste esquecido de configurá-la).</summary>
    public LeituraDoRecibo? Leitura { get; set; }

    /// <summary>Decide, a cada chamada (número da chamada, a partir de 1), se ela lança.</summary>
    public Func<int, Exception?>? Failure { get; set; }

    public List<ChamadaDeLeitura> Calls
    {
        get
        {
            lock (_gate)
                return [.. _calls];
        }
    }

    public Task<LeituraDoRecibo> LerAsync(Stream imagem, string mimeType, IReadOnlyList<string> pendentes, CancellationToken ct)
    {
        using var copy = new MemoryStream();
        imagem.CopyTo(copy);
        int attempt;
        lock (_gate)
        {
            _calls.Add(new ChamadaDeLeitura(copy.ToArray(), mimeType, [.. pendentes]));
            attempt = _calls.Count;
        }

        ct.ThrowIfCancellationRequested();
        if (Failure?.Invoke(attempt) is { } failure)
            throw failure;

        return Task.FromResult(Leitura ?? throw new IANaoConfiguradaException());
    }
}

internal sealed record ChamadaDeLeitura(byte[] Imagem, string MimeType, IReadOnlyList<string> Pendentes);

/// <summary>A transcrição de áudio nos testes: devolve um texto pronto (ou lança de propósito) e guarda o que recebeu. Seguro entre threads.</summary>
internal sealed class FakeTranscricaoDeAudio : ITranscricaoDeAudio
{
    private readonly object _gate = new();
    private readonly List<(byte[] Audio, string MimeType)> _calls = [];

    public string Texto { get; set; } = "";

    /// <summary>Decide, a cada chamada (número da chamada, a partir de 1), se ela lança.</summary>
    public Func<int, Exception?>? Failure { get; set; }

    public List<(byte[] Audio, string MimeType)> Calls
    {
        get
        {
            lock (_gate)
                return [.. _calls];
        }
    }

    public Task<string> TranscreverAsync(Stream audio, string mimeType, CancellationToken ct)
    {
        using var copy = new MemoryStream();
        audio.CopyTo(copy);
        int attempt;
        lock (_gate)
        {
            _calls.Add((copy.ToArray(), mimeType));
            attempt = _calls.Count;
        }

        ct.ThrowIfCancellationRequested();
        if (Failure?.Invoke(attempt) is { } failure)
            throw failure;

        return Task.FromResult(Texto);
    }
}

/// <summary>A interpretação de fala nos testes: devolve uma Intenção pronta (por fala, ou uma padrão) e guarda o que recebeu. Seguro entre threads.</summary>
internal sealed class FakeInterpretacaoDeFala : IInterpretacaoDeFala
{
    private readonly object _gate = new();
    private readonly List<ChamadaDeInterpretacao> _calls = [];

    /// <summary>A Intenção devolvida quando <see cref="PorFala"/> não tem uma para a fala.</summary>
    public Intencao? Intencao { get; set; }

    /// <summary>A Intenção de cada fala (a transcrição ou o texto da correção).</summary>
    public Dictionary<string, Intencao> PorFala { get; } = [];

    /// <summary>Decide, a cada chamada (número da chamada, a partir de 1), se ela lança.</summary>
    public Func<int, Exception?>? Failure { get; set; }

    public List<ChamadaDeInterpretacao> Calls
    {
        get
        {
            lock (_gate)
                return [.. _calls];
        }
    }

    public Task<Intencao> InterpretarAsync(string fala, string? falaAnterior, DateTimeOffset agoraEmLisboa, CancellationToken ct)
    {
        int attempt;
        lock (_gate)
        {
            _calls.Add(new ChamadaDeInterpretacao(fala, falaAnterior, agoraEmLisboa));
            attempt = _calls.Count;
        }

        ct.ThrowIfCancellationRequested();
        if (Failure?.Invoke(attempt) is { } failure)
            throw failure;

        return Task.FromResult(PorFala.TryGetValue(fala, out var porFala) ? porFala : Intencao ?? throw new IANaoConfiguradaException());
    }
}

internal sealed record ChamadaDeInterpretacao(string Fala, string? FalaAnterior, DateTimeOffset AgoraEmLisboa);

/// <summary>O "digitando…" nos testes: só conta quantas vezes foi pedido.</summary>
internal sealed class FakeIndicadorDeDigitacao : IIndicadorDeDigitacao
{
    private int _count;

    public int Vezes => Volatile.Read(ref _count);

    public Task DigitandoAsync(CancellationToken ct)
    {
        Interlocked.Increment(ref _count);
        return Task.CompletedTask;
    }
}
