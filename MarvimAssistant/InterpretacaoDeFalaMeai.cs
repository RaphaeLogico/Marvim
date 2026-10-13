using System.Text.Json;
using Microsoft.Extensions.AI;

namespace MarvimAssistant;

/// <summary>
/// A interpretação do que o usuário falou por uma IA de texto, via Microsoft.Extensions.AI (<see cref="IChatClient"/>, ADR 0002). Pede a
/// saída no JSON Schema do <see cref="ContratoDaFala"/> e valida a resposta com ele.
/// </summary>
public sealed class InterpretacaoDeFalaMeai(IChatClient chat) : IInterpretacaoDeFala
{
    private static readonly ChatResponseFormat Formato = ChatResponseFormat.ForJsonSchema(
        JsonDocument.Parse(ContratoDaFala.Schema).RootElement.Clone(),
        schemaName: "intencao_da_fala",
        schemaDescription: "O que o usuário quis dizer numa mensagem de voz");

    public async Task<Intencao> InterpretarAsync(string fala, string? falaAnterior, DateTimeOffset agoraEmLisboa, CancellationToken ct)
    {
        List<ChatMessage> messages =
        [
            new(ChatRole.System, ContratoDaFala.Instrucoes),
            new(ChatRole.User, ContratoDaFala.Pedido(fala, falaAnterior, agoraEmLisboa)),
        ];

        var response = await chat.GetResponseAsync(messages, new ChatOptions { ResponseFormat = Formato }, ct);
        return ContratoDaFala.Ler(response.Text);
    }
}
