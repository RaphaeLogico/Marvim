using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant;

/// <summary>
/// O que o adaptador do Telegram deve fazer em resposta a um update. Descreve a intenção, sem ids de chat
/// ou de mensagem: o worker os tira do próprio update. Cada parte é opcional e pode vir combinada
/// (por exemplo, editar a mensagem dos botões e responder ao callback).
/// </summary>
/// <param name="Envio">Texto novo, enviado como resposta à mensagem que chegou (só para updates de mensagem, não de callback).</param>
/// <param name="Edicao">Novo texto da mensagem em que o usuário tocou num botão.</param>
/// <param name="Callback">Resposta ao toque num botão; o Telegram mostra o "carregando" até recebê-la.</param>
public sealed record Resposta(
    EnvioDeTexto? Envio = null,
    EdicaoDeMensagem? Edicao = null,
    RespostaDeCallback? Callback = null)
{
    public static Resposta Nenhuma { get; } = new();

    public static Resposta Texto(string texto) => new(new EnvioDeTexto(texto));
}

public sealed record EnvioDeTexto(string Texto, InlineKeyboardMarkup? Teclado = null);

public sealed record EdicaoDeMensagem(string Texto, InlineKeyboardMarkup? Teclado = null);

/// <param name="Toast">Aviso curto mostrado ao usuário, ou null para só encerrar o "carregando".</param>
public sealed record RespostaDeCallback(string? Toast = null);
