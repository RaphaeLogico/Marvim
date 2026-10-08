namespace MarvimAssistant;

/// <summary>
/// Uma Nota pronta para ser gravada na Inbox: o nome-base do arquivo, o conteúdo completo
/// e os nomes dos Hubs das suas Categorias.
/// </summary>
public sealed record Nota(int MessageId, string FileStem, string Content, IReadOnlyList<string> Categorias)
{
    /// <summary>
    /// Linha do frontmatter que identifica a mensagem de origem; gravada na montagem da Nota
    /// e procurada pela Inbox para detectar duplicatas.
    /// </summary>
    public static string MessageIdLine(int messageId) => $"telegram_message_id: {messageId}";
}
