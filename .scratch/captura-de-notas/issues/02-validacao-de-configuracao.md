# 02: Validação de configuração ao iniciar

**What to build:** O bot se recusa a iniciar, com uma mensagem clara que diz qual valor falta ou está errado, quando a configuração está incompleta ou inválida. Assim descubro problemas de configuração na hora, e um erro de digitação não cria um Vault fantasma. Ver `../spec.md`.

**Blocked by:** 01

**Status:** ready-for-agent

- [x] Sem token do bot: a partida falha e a mensagem cita o token
- [x] user_id ausente ou não numérico: a partida falha e a mensagem cita o user_id
- [x] Caminho do Vault inexistente: a partida falha e a mensagem cita o caminho; a pasta do Vault nunca é criada
- [x] Configuração válida: a partida segue normalmente
- [x] Testes pequenos de validação cobrindo cada caso

## Comments

Implementada. A configuração inteira é validada antes de o host subir (`StartupConfigurationCheck`) e todas as falhas saem juntas, com exit code 1. Decisões que divergem da ticket original:
- A origem dos valores agora inclui o `.env`, então as mensagens citam `TELEGRAM_BOT_TOKEN`, `TELEGRAM_ALLOWED_USER_ID` e `OBSIDIAN_VAULT_PATH`.
- O token também é checado quanto ao formato (`números:letras`, sem aspas nem espaços), porque a causa mais comum do erro `Bot token invalid` foi um valor mal copiado.
- O `TelegramUpdateHandler` mantém a própria checagem do Vault, para o caso de a pasta sumir depois da partida.
