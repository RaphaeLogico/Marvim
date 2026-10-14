using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MarvimAssistant;

/// <summary>
/// O cliente mínimo da API do Gemini (<c>generateContent</c>), por HTTP. Uma só chamada serve a imagem, o áudio e o texto: o Gemini aceita
/// os três como partes da mesma mensagem (ADR 0002). A chave vai no cabeçalho <c>x-goog-api-key</c>, nunca na URL, para não aparecer em log.
/// </summary>
public sealed class GeminiCliente(HttpClient http, string apiKey)
{
    public static readonly Uri Base = new("https://generativelanguage.googleapis.com/v1beta/");

    public static JsonObject Texto(string texto) => new() { ["text"] = texto };

    public static JsonObject Dados(string mimeType, byte[] bytes) =>
        new() { ["inlineData"] = new JsonObject { ["mimeType"] = mimeType, ["data"] = Convert.ToBase64String(bytes) } };

    /// <summary>Manda as partes ao modelo e devolve o texto da resposta (vazio se o modelo não disse nada).</summary>
    /// <param name="schema">Um JSON Schema: o modelo é obrigado a responder JSON nesse formato. Sem ele, a resposta é texto livre.</param>
    /// <exception cref="HttpRequestException">O Gemini recusou a chamada (chave inválida, cota, modelo inexistente…); a mensagem traz o motivo dele.</exception>
    /// <exception cref="RespostaDaIAInvalidaException">O Gemini bloqueou ou não devolveu resposta.</exception>
    public async Task<string> GerarAsync(string modelo, string? instrucoes, IEnumerable<JsonNode> partes, string? schema, CancellationToken ct)
    {
        var generation = new JsonObject { ["temperature"] = 0 };
        if (schema is not null)
        {
            generation["responseMimeType"] = "application/json";
            generation["responseJsonSchema"] = JsonNode.Parse(schema);
        }

        var body = new JsonObject
        {
            ["contents"] = new JsonArray(new JsonObject { ["role"] = "user", ["parts"] = new JsonArray(partes.ToArray()) }),
            ["generationConfig"] = generation,
        };
        if (instrucoes is not null)
            body["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(Texto(instrucoes)) };

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(Base, $"models/{Uri.EscapeDataString(modelo)}:generateContent"))
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("x-goog-api-key", apiKey);

        using var response = await http.SendAsync(request, ct);
        var json = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"O Gemini respondeu {(int)response.StatusCode} {response.StatusCode}: {MotivoDoErro(json)}", null, response.StatusCode);

        return LerTexto(json);
    }

    /// <summary>O texto das partes da primeira candidata (os "pensamentos" do modelo ficam de fora).</summary>
    internal static string LerTexto(string json)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new RespostaDaIAInvalidaException($"O Gemini devolveu algo que não é JSON ({ex.Message})", ex);
        }

        var candidata = root?["candidates"]?.AsArray().FirstOrDefault();
        if (candidata is null)
        {
            var bloqueio = root?["promptFeedback"]?["blockReason"]?.GetValue<string>();
            throw new RespostaDaIAInvalidaException(bloqueio is null ? "O Gemini não devolveu nenhuma resposta" : $"O Gemini bloqueou o pedido ({bloqueio})");
        }

        var texto = new StringBuilder();
        foreach (var parte in candidata["content"]?["parts"]?.AsArray() ?? [])
        {
            if (parte?["thought"]?.GetValue<bool>() == true)
                continue;

            texto.Append(parte?["text"]?.GetValue<string>());
        }

        if (texto.Length == 0 && candidata["finishReason"]?.GetValue<string>() is { } motivo and not "STOP")
            throw new RespostaDaIAInvalidaException($"O Gemini parou sem responder ({motivo})");

        return texto.ToString();
    }

    private static string MotivoDoErro(string json)
    {
        try
        {
            return JsonNode.Parse(json)?["error"]?["message"]?.GetValue<string>() ?? "sem detalhes";
        }
        catch (JsonException)
        {
            return "sem detalhes";
        }
    }
}
