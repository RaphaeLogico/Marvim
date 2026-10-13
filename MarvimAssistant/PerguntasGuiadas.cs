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

    /// <summary>A pergunta do botão "➕ Adicionar" da lista de compras do tipo: diz em qual lista o que for respondido será anotado.</summary>
    public static string PerguntaDeCompras(TipoDeLista tipo) => $"🛒 O que anoto na lista {tipo.ComArtigo()}?";

    /// <summary>O envio da pergunta de <see cref="PerguntaDeCompras"/>.</summary>
    public static EnvioDeTexto EnvioDaPerguntaDeCompras(TipoDeLista tipo) =>
        new(PerguntaDeCompras(tipo), new ForceReplyMarkup { InputFieldPlaceholder = "arroz, feijão" });

    /// <summary>Diz se a mensagem do usuário responde à pergunta de compras de algum tipo de lista; <paramref name="tipo"/> é o dessa pergunta.</summary>
    public static bool RespondidaDeCompras(Message message, out TipoDeLista tipo)
    {
        foreach (var candidate in new[] { TipoDeLista.Semana, TipoDeLista.Mes })
        {
            if (Respondida(message, PerguntaDeCompras(candidate)))
            {
                tipo = candidate;
                return true;
            }
        }

        tipo = default;
        return false;
    }

    /// <summary>O envio da pergunta do <c>/recibo</c> sem foto: pede a foto e diz em qual lista o Recibo será conciliado.</summary>
    public static EnvioDeTexto EnvioDaPerguntaDeRecibo(TipoDeLista tipo) =>
        new(ReciboMensagens.PerguntaDaFoto(tipo), new ForceReplyMarkup { InputFieldPlaceholder = "foto do recibo" });

    /// <summary>Diz se a mensagem do usuário responde à pergunta de foto do <c>/recibo</c> de algum tipo de lista; <paramref name="tipo"/> é o dessa pergunta.</summary>
    public static bool RespondidaDeRecibo(Message message, out TipoDeLista tipo)
    {
        foreach (var candidate in new[] { TipoDeLista.Semana, TipoDeLista.Mes })
        {
            if (Respondida(message, ReciboMensagens.PerguntaDaFoto(candidate)))
            {
                tipo = candidate;
                return true;
            }
        }

        tipo = default;
        return false;
    }

    /// <summary>Diz se a mensagem do usuário responde a <paramref name="pergunta"/>, enviada pelo próprio bot (não por alguém com o mesmo texto).</summary>
    public static bool Respondida(Message message, string pergunta) =>
        message.ReplyToMessage is { From.IsBot: true } replied && replied.Text == pergunta;
}
