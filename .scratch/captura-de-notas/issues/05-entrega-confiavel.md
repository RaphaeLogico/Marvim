# 05: Entrega confiável

**What to build:** Nenhuma mensagem se perde e nenhuma vira Nota duplicada, mesmo que o bot caia ou o disco falhe. Um erro permanente não trava as mensagens seguintes. Ver `../spec.md`.

**Blocked by:** 01

**Status:** ready-for-agent

- [x] Antes de gravar, o handler procura na Inbox uma Nota com o mesmo `telegram_message_id`; se encontrar, não grava de novo e responde `✅ Nota criada`
- [x] A gravação é tentada 3 vezes, com um intervalo curto, antes de desistir
- [x] Uma falha definitiva responde `❌ Erro ao salvar nota` e fica registrada no log
- [x] O handler nunca lança exceção; o offset sempre avança depois do processamento
- [x] Testes do handler: duplicata e falha de gravação provocada de forma realista (arquivo bloqueado ou caminho inválido)

## Comments

Implementada no `TelegramUpdateHandler`, com testes num Vault temporário real (falhas provocadas com um arquivo no lugar da pasta `inbox/` e com um arquivo travado, sem mocks). Decisões e pontos que a revisão levantou:
- **Cancelamento:** `OperationCanceledException` é a única exceção que o handler deixa passar (o bot está sendo desligado). O worker então não avança o offset, a mensagem é reprocessada na próxima partida e a detecção de duplicata evita uma segunda Nota. Um arquivo parcial deixado por uma gravação interrompida é apagado, para a nova tentativa não tomá-lo por colisão.
- **Duplicata:** procura a linha exata `telegram_message_id: N` nas 5 primeiras linhas dos `.md` da Inbox. Se você editar essa linha no Obsidian ou mover a Nota para fora da Inbox, uma reentrega vira Nota nova (aceito no spec). Um arquivo travado ou ilegível é ignorado.
- **Tentativas:** 3, com 500 ms entre elas. Erros permanentes (como Vault inexistente) também são tentados 3 vezes, o que só custa cerca de 1 s.
- **Confirmação perdida:** se o envio da resposta ao Telegram falhar depois de a Nota ser gravada, o offset avança mesmo assim e você fica sem a confirmação (só há o log).
- **Teste com tempo real:** `Falha_passageira_de_gravacao_e_superada_pelas_tentativas` usa atrasos reais (150 ms contra 400 ms); passou em 5 rodadas seguidas.
- **Refatoração recomendada, não feita:** `TelegramUpdateHandler` já concentra autorização, comandos, título, nome de arquivo, duplicata, tentativas e gravação. Uma divisão natural seria um módulo que guarda a Nota na Inbox (gravação, duplicata e tentativas) e outro que monta o título, o nome e o conteúdo, deixando o handler só com autorização e comandos. Os testes já estão na seam do handler e sobreviveriam à divisão.
