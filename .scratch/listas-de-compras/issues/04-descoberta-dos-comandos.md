# 04: Descoberta dos comandos de compras

**What to build:** `/compras` e `/feito` aparecem no menu "/" do Telegram e o `/start` os menciona. Ver `../spec.md`, "Descoberta".

**Blocked by:** 01, 03

**Status:** ready-for-agent

- [ ] `MenuDeComandosWorker` registra `compras` ("Anotar ou ver a lista de compras") e `feito` ("Concluir a lista de compras da semana"), além de `lembrete`
- [ ] A resposta do `/start` cita `/compras` e `/feito`
- [ ] Teste do `/start`; o menu é validado à mão no celular e no Desktop
