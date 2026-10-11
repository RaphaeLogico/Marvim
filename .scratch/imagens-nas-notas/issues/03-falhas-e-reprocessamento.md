# 03: Falhas no download e mensagem reprocessada

**What to build:** Uma falha passageira ao baixar a imagem é tentada de novo; uma falha que persiste responde "❌ Erro ao salvar nota" sem deixar Anexo para trás; uma imagem acima de 20 MB responde "❌ Imagem grande demais (máximo 20 MB)"; e uma mensagem com imagem reprocessada depois de uma queda não baixa nem grava de novo. Ver `../spec.md`, "Download", "Ordem e atomicidade" e "Duplicatas".

**Blocked by:** 01

**Status:** ready-for-agent

- [ ] Download e gravação do Anexo em até 3 tentativas, com o mesmo intervalo da Nota; depois disso, "❌ Erro ao salvar nota"
- [ ] Nenhuma tentativa que falhou deixa arquivo parcial ou órfão em `Anexos/`
- [ ] Imagem com `FileSize` acima de 20 MB, ou recusada pelo Telegram por tamanho, responde "❌ Imagem grande demais (máximo 20 MB)" sem tentar de novo e sem gravar nada
- [ ] Uma mensagem com imagem cuja Nota já existe na Inbox (mesmo `telegram_message_id`) não chama o download e responde como da primeira vez
- [ ] `OperationCanceledException` com o token de desligamento continua passando (o worker não avança o offset)
- [ ] Testes do handler com o download falso: falha 2 vezes e depois dá certo; falha sempre (sem Anexo órfão); grande demais (sem chamar o download); reprocessamento (download não chamado, um Anexo só)
