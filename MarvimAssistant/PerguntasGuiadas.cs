using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant;

/// <summary>
/// As perguntas que o bot faz quando um comando chega sem o texto de que precisa (no celular, tocar num comando do menu "/" o
/// envia vazio). A pergunta vai com resposta forçada: o Telegram abre o campo de texto já como resposta a ela. O bot não guarda
/// estado: reconhece a resposta pela mensagem do próprio bot a que ela responde, cujo texto é a chave.
/// </summary>
public static class PerguntasGuiadas
{
    public const string Lembrete = "⏰ O que devo lembrar?";

    /// <summary>A pergunta de <c>/lembrete</c> sem texto.</summary>
    public static EnvioDeTexto DoLembrete() => new(Lembrete, new ForceReplyMarkup { InputFieldPlaceholder = "Ligar pro banco" });

    /// <summary>Diz se a mensagem do usuário responde a <paramref name="pergunta"/>, enviada pelo próprio bot (não por alguém com o mesmo texto).</summary>
    public static bool Respondida(Message message, string pergunta) =>
        message.ReplyToMessage is { From.IsBot: true } replied && replied.Text == pergunta;
}
