# 06: Descoberta do comando /lembrete

**What to build:** Tornar o `/lembrete` visível: o `/start` passa a mencioná-lo, e o comando é registrado no menu "/" do Telegram na partida. Ver `../spec.md`, "Descoberta".

**Blocked by:** 02

**Status:** ready-for-agent

- [x] `/start` responde "Marvim pronto. Mande um texto para criar uma nota ou use /lembrete <texto> para agendar um lembrete"
- [x] Na partida, o bot chama `SetMyCommands` com `lembrete` e uma descrição curta. Se falhar, registra um aviso no log e o bot inicia mesmo assim
- [x] `/lembretes` e outros comandos continuam respondendo "Comando desconhecido"
- [x] Teste do handler: texto novo do `/start` e `/lembretes` desconhecido. O `SetMyCommands` é validado à mão, no celular e no Desktop

## Comments

Concluída: 242 testes passam (os 2 de `/start` agora esperam o texto novo; `/lembretes`, `/lembretes Ligar pro banco` e `/lembretes@marvim_bot` entraram como comandos desconhecidos). Decisões e pontos que a revisão levantou:
- **Menu:** o `MenuDeComandosWorker` (um `BackgroundService` de execução única, com `Task.Yield` para a chamada de rede não segurar a partida do host) registra `lembrete` — "Agendar um lembrete" — com o escopo padrão (vale para todos os chats, inclusive o privado) e sem idioma específico. Só o `/lembrete` entra; o `/start` não foi pedido. Se o registro falhar (sem rede, token recusado, timeout), vira aviso no log e o bot segue. Um desligamento no meio é silencioso.
- **Nome do comando em um lugar só:** `LembreteMensagens.CommandName` ("lembrete") alimenta o handler (`"/" + CommandName`) e o menu. Os textos em prosa ("Use /lembrete <texto>", o `/start`) continuam literais, e nos testes também, de propósito: protegem o texto contra mudança acidental.
- **Verificado subindo o bot de verdade:** com um token falso e um Vault temporário (nada do seu bot nem das suas credenciais), todos os serviços iniciaram, o `MenuDeComandosWorker` registrou o aviso com o 401 do Telegram e o bot seguiu rodando. O registro bem-sucedido do menu só se confirma com o token real.
- **Maiúsculas:** os comandos distinguem maiúsculas, como o `/start` já fazia: `/Lembrete ...` responde "Comando desconhecido". É anterior a este ticket e não foi pedido mudar; se o teclado do celular capitalizar o comando, vale tornar a comparação insensível a maiúsculas.
- **Validar à mão no Telegram (celular e Desktop):** reiniciar o bot e digitar `/` no chat deve listar `/lembrete — Agendar um lembrete` (o Telegram pode demorar um pouco ou pedir para reabrir o chat); `/start` deve mostrar o texto novo.
