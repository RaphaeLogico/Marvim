# 06: Descoberta do comando /lembrete

**What to build:** Tornar o `/lembrete` visível: o `/start` passa a mencioná-lo, e o comando é registrado no menu "/" do Telegram na partida. Ver `../spec.md`, "Descoberta".

**Blocked by:** 02

**Status:** ready-for-agent

- [ ] `/start` responde "Marvim pronto. Mande um texto para criar uma nota ou use /lembrete <texto> para agendar um lembrete"
- [ ] Na partida, o bot chama `SetMyCommands` com `lembrete` e uma descrição curta. Se falhar, registra um aviso no log e o bot inicia mesmo assim
- [ ] `/lembretes` e outros comandos continuam respondendo "Comando desconhecido"
- [ ] Teste do handler: texto novo do `/start` e `/lembretes` desconhecido. O `SetMyCommands` é validado à mão, no celular e no Desktop
