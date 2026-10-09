using Telegram.Bot.Types;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private static Update CallbackUpdate(long fromUserId = AllowedUserId, string data = "qualquer:coisa") => new()
    {
        Id = 2,
        CallbackQuery = new CallbackQuery
        {
            Id = "cb-1",
            Data = data,
            From = new User { Id = fromUserId, FirstName = "Rapha" },
            ChatInstance = "ci",
        },
    };

    [Fact]
    public async Task Callback_do_usuario_autorizado_sem_tratamento_so_encerra_o_carregando()
    {
        var reply = await _handler.HandleAsync(CallbackUpdate(), CancellationToken.None);

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback()), reply);
    }

    [Fact]
    public async Task Callback_de_outro_usuario_e_ignorado()
    {
        var reply = await _handler.HandleAsync(CallbackUpdate(fromUserId: 999), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
    }

    [Fact]
    public async Task Callback_nao_cria_Nota()
    {
        await _handler.HandleAsync(CallbackUpdate(), CancellationToken.None);

        Assert.Empty(InboxFiles());
    }
}
