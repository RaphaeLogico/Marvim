using Telegram.Bot;
using Telegram.Bot.Exceptions;

namespace MarvimAssistant;

/// <summary>Baixa os arquivos do Telegram pelo Bot API: pede o caminho do arquivo (<c>getFile</c>) e baixa o conteúdo.</summary>
public sealed class TelegramArquivos(ITelegramBotClient bot) : IArquivosDoTelegram
{
    public async Task DownloadAsync(string fileId, Stream destination, CancellationToken ct)
    {
        try
        {
            var file = await bot.GetFile(fileId, ct);
            var path = file.FilePath ?? throw new InvalidOperationException($"O Telegram não informou o caminho do arquivo {fileId}");
            await bot.DownloadFile(path, destination, ct);
        }
        catch (ApiRequestException ex) when (ex.ErrorCode == 400 && ex.Message.Contains("too big", StringComparison.OrdinalIgnoreCase))
        {
            // "Bad Request: file is too big": o getFile recusa arquivos acima de 20 MB.
            throw new ArquivoGrandeDemaisException(ex.Message, ex);
        }
    }
}
