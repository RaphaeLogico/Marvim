# 01: Primeira Nota de ponta a ponta

**What to build:** Eu mando uma mensagem de texto ao bot pelo Telegram e ela aparece como uma Nota na Inbox do Vault, e o bot responde "✅ Nota criada". O bot roda localmente como Worker (.NET 10, Generic Host) usando Long Polling. Mensagens de outros usuários e de chats que não são privados são ignoradas em silêncio, com registro no log. É a fatia mínima que passa por todo o caminho; a base de testes do handler nasce aqui. Ver `../spec.md`.

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [x] Worker com Generic Host e `BackgroundService` fazendo Long Polling via `Telegram.Bot`; o offset avança depois que o handler processa cada update
- [x] Configuração tipada: token e user_id por user-secrets, caminho do Vault por appsettings (variáveis de ambiente também funcionam)
- [x] O handler recebe um `Update` e devolve a resposta a enviar, ou nenhuma
- [x] Usuário diferente do autorizado: sem resposta, sem Nota, com aviso no log
- [x] Chat que não é privado: sem resposta, sem Nota
- [x] Texto do usuário autorizado: grava `<Vault>/inbox/yyyy-MM-dd HHmm - <3 primeiras palavras>.md` e cria a Inbox se não existir
- [x] As 3 primeiras palavras são separadas por qualquer espaço em branco e unidas por um espaço simples
- [x] A Nota tem frontmatter com `created` (data da mensagem em `Europe/Lisbon`, ISO 8601 com offset), `source: telegram` e `telegram_message_id`, uma linha em branco e o texto sem alteração; UTF-8 sem BOM
- [x] Data e hora do nome do arquivo também vêm da mensagem, em hora de Lisboa
- [x] Resposta `✅ Nota criada`
- [x] Projeto xUnit com testes do handler num Vault temporário real, inclusive inverno (`+00:00`) e verão (`+01:00`) em Lisboa

## Comments

Implementada. Handler `TelegramUpdateHandler` com 6 testes num Vault temporário real. Pontos da revisão que ficam para as tickets seguintes:
- Uma falha de gravação hoje só gera log e o offset avança mesmo assim; a resposta `❌ Erro ao salvar nota` e as retentativas são da ticket 05.
- `EditedMessage` não é assinado no polling; volta na ticket 04.
- O log de usuário não autorizado não tem teste (os testes usam `NullLogger`).
