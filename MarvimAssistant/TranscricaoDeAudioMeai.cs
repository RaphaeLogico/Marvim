#pragma warning disable MEAI001 // ISpeechToTextClient ainda é experimental no Microsoft.Extensions.AI (ADR 0002): o aviso fica só neste arquivo.

using Microsoft.Extensions.AI;

namespace MarvimAssistant;

/// <summary>
/// A transcrição de mensagens de voz por Microsoft.Extensions.AI (<see cref="ISpeechToTextClient"/>, ADR 0002). A API da OpenAI
/// descobre o formato do áudio pelo nome do arquivo, e o adaptador só usa o nome real quando recebe um <see cref="FileStream"/>
/// (senão presume <c>audio.mp3</c>): por isso o áudio vai por um arquivo temporário com a extensão certa, apagado ao fim.
/// </summary>
public sealed class TranscricaoDeAudioMeai(ISpeechToTextClient fala, string? idioma = "pt") : ITranscricaoDeAudio
{
    public async Task<string> TranscreverAsync(Stream audio, string mimeType, CancellationToken ct)
    {
        var path = Path.Combine(Path.GetTempPath(), $"marvim-voz-{Guid.NewGuid():N}{ExtensaoDoAudio(mimeType)}");
        await using var file = new FileStream(
            path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        await audio.CopyToAsync(file, ct);
        file.Position = 0;

        var response = await fala.GetTextAsync(file, new SpeechToTextOptions { SpeechLanguage = idioma }, ct);
        return response.Text.Trim();
    }

    /// <summary>A extensão do arquivo para o tipo do áudio; uma mensagem de voz do Telegram é OGG/Opus.</summary>
    public static string ExtensaoDoAudio(string mimeType) => mimeType.ToLowerInvariant() switch
    {
        "audio/mpeg" or "audio/mp3" => ".mp3",
        "audio/mp4" or "audio/x-m4a" or "audio/m4a" => ".m4a",
        "audio/wav" or "audio/x-wav" => ".wav",
        "audio/webm" => ".webm",
        "audio/flac" => ".flac",
        _ => ".ogg",
    };
}
