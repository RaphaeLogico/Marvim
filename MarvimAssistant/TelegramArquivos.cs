using Telegram.Bot;

namespace MarvimAssistant;

/// <summary>Baixa os arquivos do Telegram pelo Bot API: pede o caminho do arquivo (<c>getFile</c>) e baixa o conteúdo.</summary>
public sealed class TelegramArquivos(ITelegramBotClient bot) : IArquivosDoTelegram
{
    public async Task DownloadAsync(string fileId, Stream destination, CancellationToken ct)
    {
        var file = await bot.GetFile(fileId, ct);
        var path = file.FilePath ?? throw new InvalidOperationException($"O Telegram não informou o caminho do arquivo {fileId}");
        await bot.DownloadFile(path, destination, ct);
    }
}
