# 03: Mini App do seletor de horário só no PC

**What to build:** o seletor de data e hora (Mini App) do `/lembrete` não ficou bom no celular, e o usuário quer deixá-lo só como apoio no PC. Fica para triagem porque o bot não sabe em qual aparelho a mensagem vai ser aberta: o botão é o mesmo para todos os clientes do Telegram.

**Blocked by:** nenhum

**Status:** needs-info

Caminhos possíveis, a decidir:

- [ ] A página do Mini App detecta `Telegram.WebApp.platform` (`android`/`ios`) e, no celular, mostra só "Use os botões de horário" em vez do seletor
- [ ] Tirar o botão do Mini App do `/lembrete` e deixá-lo num comando separado (por exemplo `/lembrete /pc`)
- [ ] Desligar de vez (`TELEGRAM_MINIAPP_URL` vazio): o código atual já trata a ausência
- [ ] Antes de escolher: o que exatamente não ficou bom no celular? (layout, o bug do ticket `lembretes-agendados/08`, o teclado de resposta)

## Comments
