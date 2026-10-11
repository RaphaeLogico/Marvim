namespace MarvimAssistant;

/// <summary>
/// Como o bot baixa um arquivo que o usuário mandou (uma imagem, por exemplo). A porta esconde o Telegram: nos testes é um
/// download falso. Lança exceção se não conseguiu baixar.
/// </summary>
public interface IArquivosDoTelegram
{
    /// <summary>Escreve em <paramref name="destination"/> o conteúdo do arquivo de <paramref name="fileId"/>.</summary>
    Task DownloadAsync(string fileId, Stream destination, CancellationToken ct);
}
