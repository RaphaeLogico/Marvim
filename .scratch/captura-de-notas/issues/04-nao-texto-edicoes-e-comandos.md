# 04: Mensagens que não são texto, edições e comandos

**What to build:** O bot responde de forma útil a tudo que não deve virar Nota e não suja a Inbox. Ver `../spec.md`.

**Blocked by:** 01

**Status:** ready-for-agent

- [ ] Foto, áudio, sticker, arquivo e mídia com legenda respondem "Por enquanto só aceito texto" e não criam Nota
- [ ] Mensagens editadas são ignoradas: sem resposta e sem mudança na Inbox
- [ ] Texto encaminhado de outra conversa vira Nota normalmente
- [ ] `/start` responde "Marvim pronto. Mande um texto para criar uma nota" e não cria Nota
- [ ] Outros textos começando com `/` respondem "Comando desconhecido" e não criam Nota
- [ ] Testes do handler cobrindo cada caso
