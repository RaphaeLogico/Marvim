# 02: O toque num botão pode enviar uma mensagem nova

**What to build:** hoje `Resposta.Envio` só vale para updates de mensagem; o toque num botão só edita a mensagem ou mostra um aviso. Para o botão "➕ Adicionar" perguntar o que anotar, o toque precisa poder enviar uma mensagem nova (a pergunta, com resposta forçada). Ver `../spec.md`, "Compras, toque no botão".

**Blocked by:** nenhum

**Status:** ready-for-agent

- [x] No `TelegramPollingWorker`, `Resposta.Envio` e `SegundoEnvio` também são enviados quando o update é um toque num botão, como resposta à mensagem em que o botão foi tocado, no chat dela
- [x] A ordem fica: edição (se houver), envios, resposta ao callback (a resposta ao callback continua por último, para uma falha dela não impedir o resto)
- [x] Um toque sobre uma mensagem inacessível (sem `Message`) descarta o envio com aviso no log, como a edição já faz
- [x] O comentário de `Resposta.Envio` deixa de dizer "só para updates de mensagem, não de callback"
- [x] Sem teste automatizado neste ticket; coberto de ponta a ponta no ticket 03 (`TelegramPollingWorkerTests`) e validado à mão

## Comments

Concluída: sem testes novos aqui (540 continuam passando). O roteamento dos envios no worker será coberto de ponta a ponta no ticket 03, com um cliente falso do Telegram, pelo toque no botão "➕ Adicionar"; só a aparência no app fica para validar à mão.
- **O que mudou:** `AplicarRespostaAsync` envia `Envio` e `SegundoEnvio` como resposta à mensagem que chegou ou, no toque num botão, à mensagem em que o botão estava (`update.Message ?? update.CallbackQuery?.Message`). Sem nenhuma das duas, o envio é descartado com aviso no log, como a edição já fazia. A ordem é edição, envios, resposta ao callback (por último). O comentário de `Resposta.Envio` foi atualizado.
- **Falha no envio:** se o `SendMessage` falhar, a exceção sobe para o laço do worker (que registra e segue) e o "carregando" do botão fica sem resposta até expirar. Já era assim no caminho de mensagem, e o aviso é secundário; um `try/finally` ao redor ficaria para uma necessidade real.
