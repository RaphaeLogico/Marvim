using System.Text.Json;
using Microsoft.Extensions.AI;

namespace MarvimAssistant;

/// <summary>
/// A leitura de Recibos por uma IA de visão, via Microsoft.Extensions.AI (<see cref="IChatClient"/>, ADR 0002). Pede a saída no
/// JSON Schema do <see cref="ContratoDoRecibo"/> e valida a resposta com ele: o texto da resposta é lido por
/// <see cref="ContratoDoRecibo.Ler"/>, que é tolerante com o formato e estrito com os valores.
/// </summary>
public sealed class LeitorDeRecibosMeai(IChatClient chat) : ILeitorDeRecibos
{
    private static readonly ChatResponseFormat Formato = ChatResponseFormat.ForJsonSchema(
        JsonDocument.Parse(ContratoDoRecibo.Schema).RootElement.Clone(),
        schemaName: "leitura_do_recibo",
        schemaDescription: "A leitura de um recibo de supermercado");

    /// <summary>O adaptador da OpenAI usado aqui só manda imagem; PDF fica para o Gemini.</summary>
    public bool AceitaPdf => false;

    public async Task<LeituraDoRecibo> LerAsync(Stream imagem, string mimeType, IReadOnlyList<string> pendentes, CancellationToken ct)
    {
        using var memory = new MemoryStream();
        await imagem.CopyToAsync(memory, ct);

        List<ChatMessage> messages =
        [
            new(ChatRole.System, ContratoDoRecibo.Instrucoes),
            new(ChatRole.User, [new TextContent(ContratoDoRecibo.PedidoDosPendentes(pendentes)), new DataContent(memory.ToArray(), mimeType)]),
        ];

        var response = await chat.GetResponseAsync(messages, new ChatOptions { ResponseFormat = Formato }, ct);
        return ContratoDoRecibo.Ler(response.Text, pendentes.Count);
    }
}
