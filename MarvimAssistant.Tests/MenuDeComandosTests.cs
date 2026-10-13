namespace MarvimAssistant.Tests;

public sealed class MenuDeComandosTests
{
    [Fact]
    public void Menu_do_Telegram_tem_lembrete_compras_lista_feito_e_recibo_com_descricao()
    {
        var menu = MenuDeComandosWorker.Commands.Select(c => $"/{c.Command} - {c.Description}").ToArray();

        Assert.Equal(
            [
                "/lembrete - Agendar um lembrete",
                "/compras - Anotar na lista de compras",
                "/lista - Ver as listas de compras",
                "/feito - Concluir a lista de compras da semana",
                "/recibo - Conciliar um recibo com a lista de compras",
            ],
            menu);
    }

    [Fact]
    public void Comandos_do_menu_respeitam_os_limites_do_Telegram()
    {
        // O Telegram aceita comandos de 1 a 32 caracteres, só minúsculas, dígitos e _, e descrições de 3 a 256.
        Assert.All(MenuDeComandosWorker.Commands, c =>
        {
            Assert.InRange(c.Command.Length, 1, 32);
            Assert.Matches("^[a-z0-9_]+$", c.Command);
            Assert.InRange(c.Description.Length, 3, 256);
        });
    }
}
