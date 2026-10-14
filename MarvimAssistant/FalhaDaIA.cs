using System.Net;

namespace MarvimAssistant;

/// <summary>Como o bot distingue as falhas de uma chamada à IA: o que vale repetir, e o que dizer ao usuário.</summary>
public static class FalhaDaIA
{
    /// <summary>A IA recusou o pedido (chave, modelo ou formato): repetir não adianta, só atrasa a resposta.</summary>
    public static bool Recusada(Exception? ex) =>
        ex is HttpRequestException { StatusCode: HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound };

    /// <summary>A IA está sobrecarregada ou sem cota agora (429 e 5xx): vale tentar de novo daqui a pouco.</summary>
    public static bool Sobrecarregada(Exception? ex) =>
        ex is HttpRequestException { StatusCode: { } status } && ((int)status == 429 || (int)status >= 500);
}
