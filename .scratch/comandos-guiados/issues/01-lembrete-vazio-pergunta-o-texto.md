# 01: `/lembrete` vazio pergunta o que lembrar

**What to build:** `/lembrete` sem texto responde "⏰ O que devo lembrar?" com resposta forçada; a resposta do usuário vira o Lembrete e segue para os botões de horário, como se tivesse vindo em `/lembrete <texto>`. Ver `../spec.md`, "Reconhecer a resposta", "Resposta forçada", "Resposta que é comando" e "Lembrete".

**Blocked by:** nenhum

**Status:** ready-for-agent

- [x] `/lembrete`, `/lembrete@bot` e `/lembrete   ` respondem "⏰ O que devo lembrar?" com `ForceReply` (placeholder "Ligar pro banco") e não gravam nada
- [x] Uma mensagem de texto do usuário autorizado que responde a uma mensagem do bot com exatamente esse texto cria o Lembrete `aguardando_horario` com o texto da resposta e o `telegram_message_id` da resposta, e devolve os botões de horário (e o seletor, se houver Mini App), igual ao `/lembrete <texto>`
- [x] Uma resposta reprocessada (mesmo `telegram_message_id`) não cria outro Lembrete
- [x] Uma resposta a outra mensagem do bot, a uma mensagem do usuário com o mesmo texto, ou uma mensagem que não é resposta continua virando Nota
- [x] Uma resposta que começa com `/` executa o comando e não vira Lembrete
- [x] Uma resposta que não é texto (foto, sticker) segue o fluxo normal
- [x] Os testes do `/lembrete` vazio que esperavam "Use /lembrete <texto>" passam a esperar a pergunta
- [x] Testes do handler cobrindo os itens acima (o `Update` de resposta leva `ReplyToMessage` com `From.IsBot`)

## Comments

Concluída: 540 testes passam (11 novos, em `TelegramUpdateHandlerTests.ComandosGuiados.cs`; o teste de "`/lembrete` vazio explica o uso" saiu de `TelegramUpdateHandlerTests.Lembretes.cs` e virou o da pergunta). Decisões e pontos que a revisão levantou:
- **`PerguntasGuiadas`** (novo) guarda o texto da pergunta ("⏰ O que devo lembrar?"), monta o envio com `ForceReplyMarkup` (o tipo se chama assim no Telegram.Bot 22, com `InputFieldPlaceholder` "Ligar pro banco") e diz se uma mensagem responde à pergunta: a mensagem respondida tem de ser do próprio bot (`From.IsBot`) e ter exatamente o texto da pergunta. Os tickets 02 e 03 vão acrescentar as perguntas de compras aqui.
- **Posição da checagem em `HandleAsync`:** depois do filtro de não texto e do fluxo de comandos, antes da Nota. Por isso uma resposta que começa com `/` é comando, uma foto ou sticker em resposta segue o fluxo deles, e uma mensagem que não responde à pergunta continua virando Nota.
- **A resposta é tratada como `/lembrete <resposta>`:** o texto é aparado, o `telegram_message_id` do Lembrete é o da mensagem de resposta (então o aviso na hora marcada responde a ela), um reprocessamento não cria outro Lembrete, e com o Mini App configurado o seletor de data também aparece (testado).
- **Texto com espaço antes do `/` (" /feito")** não conta como comando, igual ao fluxo de Nota, e vira o texto do Lembrete.
- **Sem estado:** a pergunta funciona mesmo se o bot reiniciar entre ela e a resposta. Duas perguntas pendentes do mesmo tipo valem as duas (não há como distinguir, nem precisa).
- **Validar à mão no Telegram:** tocar em `/lembrete` no menu "/" do celular, ver o campo de texto abrir já como resposta à pergunta, escrever "Ligar pro banco", ver os botões de horário; repetir tocando em `/lembrete` e depois apagando a resposta pelo "x" do campo (nada é gravado).
