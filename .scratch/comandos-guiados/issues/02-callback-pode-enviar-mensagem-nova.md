# 02: O toque num botão pode enviar uma mensagem nova

**What to build:** hoje `Resposta.Envio` só vale para updates de mensagem; o toque num botão só edita a mensagem ou mostra um aviso. Para o botão "➕ Adicionar" perguntar o que anotar, o toque precisa poder enviar uma mensagem nova (a pergunta, com resposta forçada). Ver `../spec.md`, "Compras, toque no botão".

**Blocked by:** nenhum

**Status:** ready-for-agent

- [ ] No `TelegramPollingWorker`, `Resposta.Envio` e `SegundoEnvio` também são enviados quando o update é um toque num botão, como resposta à mensagem em que o botão foi tocado, no chat dela
- [ ] A ordem fica: edição (se houver), envios, resposta ao callback (a resposta ao callback continua por último, para uma falha dela não impedir o resto)
- [ ] Um toque sobre uma mensagem inacessível (sem `Message`) descarta o envio com aviso no log, como a edição já faz
- [ ] O comentário de `Resposta.Envio` deixa de dizer "só para updates de mensagem, não de callback"
- [ ] Sem teste automatizado (o worker está fora dos testes); validado à mão junto com o ticket 03

## Comments

Este ticket é uma mudança pequena de infraestrutura e só tem efeito visível com o ticket 03. Pode ser feito junto com ele.
