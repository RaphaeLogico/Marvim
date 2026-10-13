using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant;

/// <summary>
/// O que o adaptador do Telegram deve fazer em resposta a um update. Descreve a intenção, sem ids de chat
/// ou de mensagem: o worker os tira do próprio update. Cada parte é opcional e pode vir combinada
/// (por exemplo, editar a mensagem dos botões e responder ao callback).
/// </summary>
/// <param name="Envio">Texto novo, enviado como resposta à mensagem que chegou (ou, no toque num botão, à mensagem em que o botão estava).</param>
/// <param name="SegundoEnvio">Outro texto, enviado logo depois do primeiro: um teclado inline e um teclado de resposta não cabem na mesma mensagem.</param>
/// <param name="Edicao">Novo texto da mensagem em que o usuário tocou num botão.</param>
/// <param name="Callback">Resposta ao toque num botão; o Telegram mostra o "carregando" até recebê-la.</param>
/// <param name="EdicaoDeOutra">Novo texto de uma mensagem do bot que não é a do toque: a prévia que o usuário acabou de corrigir respondendo a ela.</param>
public sealed record Resposta(
    EnvioDeTexto? Envio = null,
    EdicaoDeMensagem? Edicao = null,
    RespostaDeCallback? Callback = null,
    EnvioDeTexto? SegundoEnvio = null,
    EdicaoDeOutraMensagem? EdicaoDeOutra = null)
{
    public static Resposta Nenhuma { get; } = new();

    public static Resposta Texto(string texto) => new(new EnvioDeTexto(texto));
}

/// <param name="Teclado">Teclado inline, teclado de resposta ou <see cref="ReplyKeyboardRemove"/> (tira o teclado de resposta da tela).</param>
public sealed record EnvioDeTexto(string Texto, ReplyMarkup? Teclado = null);

public sealed record EdicaoDeMensagem(string Texto, InlineKeyboardMarkup? Teclado = null);

/// <summary>Edita uma mensagem do bot pelo id, no chat da mensagem que chegou. Tira os botões dela.</summary>
public sealed record EdicaoDeOutraMensagem(int MessageId, string Texto);

/// <param name="Toast">Aviso curto mostrado ao usuário, ou null para só encerrar o "carregando".</param>
public sealed record RespostaDeCallback(string? Toast = null);
