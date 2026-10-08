# 05: Entrega confiável

**What to build:** Nenhuma mensagem se perde e nenhuma vira Nota duplicada, mesmo que o bot caia ou o disco falhe. Um erro permanente não trava as mensagens seguintes. Ver `../spec.md`.

**Blocked by:** 01

**Status:** ready-for-agent

- [ ] Antes de gravar, o handler procura na Inbox uma Nota com o mesmo `telegram_message_id`; se encontrar, não grava de novo e responde `✅ Nota criada`
- [ ] A gravação é tentada 3 vezes, com um intervalo curto, antes de desistir
- [ ] Uma falha definitiva responde `❌ Erro ao salvar nota` e fica registrada no log
- [ ] O handler nunca lança exceção; o offset sempre avança depois do processamento
- [ ] Testes do handler: duplicata e falha de gravação provocada de forma realista (arquivo bloqueado ou caminho inválido)
