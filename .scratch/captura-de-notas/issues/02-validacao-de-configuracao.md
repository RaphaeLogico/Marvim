# 02: Validação de configuração ao iniciar

**What to build:** O bot se recusa a iniciar, com uma mensagem clara que diz qual valor falta ou está errado, quando a configuração está incompleta ou inválida. Assim descubro problemas de configuração na hora, e um erro de digitação não cria um Vault fantasma. Ver `../spec.md`.

**Blocked by:** 01

**Status:** ready-for-agent

- [ ] Sem token do bot: a partida falha e a mensagem cita o token
- [ ] user_id ausente ou não numérico: a partida falha e a mensagem cita o user_id
- [ ] Caminho do Vault inexistente: a partida falha e a mensagem cita o caminho; a pasta do Vault nunca é criada
- [ ] Configuração válida: a partida segue normalmente
- [ ] Testes pequenos de validação cobrindo cada caso
