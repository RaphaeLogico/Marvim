using System.Text.Json;

namespace MarvimAssistant;

/// <summary>O que os contratos com a IA têm em comum: achar o objeto JSON dentro da resposta e falhar do mesmo jeito quando ela foge do contrato.</summary>
internal static class JsonDaIA
{
    /// <summary>
    /// O objeto JSON da resposta: do primeiro <c>{</c> ao último <c>}</c>, o que tira cercas de markdown e texto em volta. Aceita vírgula
    /// sobrando e comentários, que os modelos deixam escapar.
    /// </summary>
    /// <param name="contrato">O nome do contrato, para a mensagem de erro ("do recibo", "da fala").</param>
    /// <exception cref="RespostaDaIAInvalidaException">Não há um objeto JSON, ou ele é malformado (truncado, por exemplo).</exception>
    public static JsonDocument Parse(string resposta, string contrato)
    {
        var start = resposta.IndexOf('{');
        var end = resposta.LastIndexOf('}');
        if (start < 0 || end < start)
            throw Invalida(contrato, "não há um objeto JSON na resposta");

        try
        {
            return JsonDocument.Parse(
                resposta[start..(end + 1)],
                new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        }
        catch (JsonException ex)
        {
            throw Invalida(contrato, $"JSON malformado ({ex.Message})", ex);
        }
    }

    public static RespostaDaIAInvalidaException Invalida(string contrato, string detail, Exception? inner = null) =>
        new($"Resposta fora do contrato {contrato}: {detail}", inner);
}
