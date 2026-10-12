# 04: Descoberta dos comandos de compras

**What to build:** `/compras` e `/feito` aparecem no menu "/" do Telegram e o `/start` os menciona. Ver `../spec.md`, "Descoberta".

**Blocked by:** 01, 03

**Status:** ready-for-agent

- [x] `MenuDeComandosWorker` registra `compras` ("Anotar ou ver a lista de compras") e `feito` ("Concluir a lista de compras da semana"), além de `lembrete`
- [x] A resposta do `/start` cita `/compras` e `/feito`
- [x] Teste do `/start`; o menu é validado à mão no celular e no Desktop

## Comments

Concluída: 530 testes passam (2 novos, em `MenuDeComandosTests.cs`, mais o teste do `/start` atualizado). Decisões e pontos que a revisão levantou:
- **Menu "/":** `lembrete`, `compras` ("Anotar ou ver a lista de compras") e `feito` ("Concluir a lista de compras da semana"), nessa ordem. Os nomes vêm das constantes dos comandos (`LembreteMensagens.CommandName`, `ComprasMensagens.CommandName`, `ComprasMensagens.FinishCommandName`), as mesmas que o handler usa.
- **`/start`:** "Marvim pronto. Mande um texto para criar uma nota, use /lembrete <texto> para agendar um lembrete ou /compras <itens> para anotar na lista de compras (e /feito quando terminar a compra)".
- **O worker do menu continua sem teste de chamada ao Telegram** (como na spec), mas a lista de comandos virou pública (`MenuDeComandosWorker.Commands`) para um teste conferir os nomes, as descrições e os limites do Telegram (comando de 1 a 32 caracteres em minúsculas, dígitos e `_`; descrição de 3 a 256), que a API usa para rejeitar o registro inteiro.
- **`/feito` do menu só conclui a lista da Semana.** Para o Mês é `/compras /mes /feito`, que não aparece no menu (o Telegram só lista o primeiro token do comando); por isso a descrição diz "da semana".
- **Validar à mão:** reiniciar o bot, abrir o menu "/" no celular e no Desktop e ver os três comandos (o Telegram guarda o menu em cache: se não aparecer, feche e abra a conversa); mandar `/start` e conferir o texto.
