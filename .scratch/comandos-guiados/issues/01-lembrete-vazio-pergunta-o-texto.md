# 01: `/lembrete` vazio pergunta o que lembrar

**What to build:** `/lembrete` sem texto responde "⏰ O que devo lembrar?" com resposta forçada; a resposta do usuário vira o Lembrete e segue para os botões de horário, como se tivesse vindo em `/lembrete <texto>`. Ver `../spec.md`, "Reconhecer a resposta", "Resposta forçada", "Resposta que é comando" e "Lembrete".

**Blocked by:** nenhum

**Status:** ready-for-agent

- [ ] `/lembrete`, `/lembrete@bot` e `/lembrete   ` respondem "⏰ O que devo lembrar?" com `ForceReply` (placeholder "Ligar pro banco") e não gravam nada
- [ ] Uma mensagem de texto do usuário autorizado que responde a uma mensagem do bot com exatamente esse texto cria o Lembrete `aguardando_horario` com o texto da resposta e o `telegram_message_id` da resposta, e devolve os botões de horário (e o seletor, se houver Mini App), igual ao `/lembrete <texto>`
- [ ] Uma resposta reprocessada (mesmo `telegram_message_id`) não cria outro Lembrete
- [ ] Uma resposta a outra mensagem do bot, a uma mensagem do usuário com o mesmo texto, ou uma mensagem que não é resposta continua virando Nota
- [ ] Uma resposta que começa com `/` executa o comando e não vira Lembrete
- [ ] Uma resposta que não é texto (foto, sticker) segue o fluxo normal
- [ ] Os testes do `/lembrete` vazio que esperavam "Use /lembrete <texto>" passam a esperar a pergunta
- [ ] Testes do handler cobrindo os itens acima (o `Update` de resposta leva `ReplyToMessage` com `From.IsBot`)
