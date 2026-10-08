# 04: Mensagens que não são texto, edições e comandos

**What to build:** O bot responde de forma útil a tudo que não deve virar Nota e não suja a Inbox. Ver `../spec.md`.

**Blocked by:** 01

**Status:** ready-for-agent

- [x] Foto, áudio, sticker, arquivo e mídia com legenda respondem "Por enquanto só aceito texto" e não criam Nota
- [x] Mensagens editadas são ignoradas: sem resposta e sem mudança na Inbox
- [x] Texto encaminhado de outra conversa vira Nota normalmente
- [x] `/start` responde "Marvim pronto. Mande um texto para criar uma nota" e não cria Nota
- [x] Outros textos começando com `/` respondem "Comando desconhecido" e não criam Nota
- [x] Testes do handler cobrindo cada caso

## Comments

Implementada no `TelegramUpdateHandler`, com testes num Vault temporário real. Pontos que a revisão levantou e que ficaram como estão:
- O polling só assina `Message`, então mensagens editadas nem chegam ao handler; o teste de edição cobre o handler caso isso mude. Uma edição de estranho, se chegasse, seria descartada sem log.
- Mensagens de serviço do Telegram em chat privado (fixar mensagem, entrada de membro) não têm texto e recebem "Por enquanto só aceito texto". É raro em chat privado e segue a regra literal do spec.
- `/start` aceita sufixo de bot (`/start@qualquer_bot`) e argumentos (`/start abc`) e responde a boas-vindas; o nome do bot não é conferido.
- Texto vazio (`""`) vira Nota só com data e hora, mas o Telegram não envia texto vazio.
- Comandos são sensíveis a maiúsculas: `/START` responde "Comando desconhecido".
