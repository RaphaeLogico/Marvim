namespace MarvimAssistant;

/// <summary>A política de retentativa das gravações do bot (a Nota e o download da imagem): quantas vezes e com que intervalo.</summary>
public static class Retentativa
{
    public const int MaxAttempts = 3;

    public static readonly TimeSpan DefaultDelay = TimeSpan.FromMilliseconds(500);
}
