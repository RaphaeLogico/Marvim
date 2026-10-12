# 03: Botão "➕ Adicionar" nas listas de compras

**What to build:** as mensagens de lista do `/compras` ganham um botão "➕ Adicionar". Tocar nele pergunta "O que anoto na lista da Semana?" (ou "do Mês?") com resposta forçada, e a resposta é anotada como em `/compras <itens>`. Ver `../spec.md`, "Compras, botão", "Compras, toque no botão" e "Compras, a resposta".

**Blocked by:** 01, 02

**Status:** ready-for-agent

- [x] Toda mensagem de lista (com Itens, sem Itens e "Não há lista … ativa") termina com um botão "➕ Adicionar" com `callback_data` `cmp:a:s` (Semana) ou `cmp:a:m` (Mês), depois dos botões de Item
- [x] Com 99 ou mais Itens o teclado tem 99 botões de Item mais o "➕ Adicionar" (100 no total), e o texto continua dizendo "(+N no Obsidian)"
- [x] A mensagem editada depois de marcar ou desmarcar um Item, e a refeita depois de "A lista mudou", continuam com o botão
- [x] Tocar em "➕ Adicionar" devolve uma mensagem nova com a pergunta "🛒 O que anoto na lista da Semana?" ou "…do Mês?", com `ForceReply` (placeholder "arroz, feijão"), sem editar a lista, e encerra o "carregando"
- [x] Uma mensagem de texto do usuário autorizado que responde a uma mensagem do bot com uma dessas perguntas é anotada na lista do tipo da pergunta, criando-a se preciso, com as regras de `/compras <itens>` (mesma gravação, duplicatas, resposta e Painel)
- [x] Uma resposta sem nenhum Item (`,,`) responde o texto de uso; uma que começa com `/` executa o comando; uma resposta a outra mensagem continua virando Nota
- [x] Um `callback_data` `cmp:a:` mal formado só encerra o "carregando"; toque de usuário não autorizado é ignorado
- [x] Testes do handler cobrindo os itens acima

## Comments

Concluída: 566 testes passam (26 novos: 14 em `TelegramUpdateHandlerTests.ComandosGuiadosCompras.cs`, 6 em `TelegramPollingWorkerTests.cs` e os que mudaram em `TelegramUpdateHandlerTests.ComprasVer.cs`, que agora esperam o botão). Decisões e pontos que a revisão levantou:
- **O botão "➕ Adicionar"** é o último de toda mensagem de lista do `/compras` (com Itens, sem Itens e "Não há lista … ativa"), com `callback_data` `cmp:a:s` ou `cmp:a:m` (sem `criada_em`: a adição vai para a lista ativa no momento da resposta, então um botão de uma mensagem antiga também vale). A mensagem editada depois de marcar um Item e a refeita depois de "A lista mudou" mantêm o botão. A mensagem de conclusão (`/feito`, com Passar/Deixar) não leva o botão: não é uma lista.
- **Limite de botões:** 99 Itens mais o "➕ Adicionar" são os 100 botões que o Telegram aceita; com 99 Itens exatos não aparece "(+N no Obsidian)".
- **A resposta** é reconhecida como no ticket 01 (mensagem do próprio bot, texto exato da pergunta) e anotada com as regras de `/compras <itens>` (`AddShoppingItemsAsync`, compartilhado com o comando): cria a lista se não houver ativa, inclusive depois de a da Semana ser concluída (nasce uma nova, com ` (2)` no mesmo dia), cuida de duplicatas e marcadores, e uma hashtag é só texto do Item. Sem nenhum Item (`, ,`) responde o texto de uso; uma resposta que começa com `/` executa o comando.
- **Teste do worker de ponta a ponta (não previsto na spec):** `FakeTelegramBot` (um `ITelegramBotClient` falso, por `DispatchProxy`) entrega updates ao worker de verdade e guarda as requisições na ordem. Os testes provam que o toque no botão envia a pergunta como resposta à mensagem da lista (com `ForceReply`) e só depois responde ao toque, que um toque sem mensagem descarta o envio e responde ao toque, que um comando em mensagem continua respondendo à mensagem, e que "message is not modified" (e só ele) não impede a resposta ao toque. O `FakeTelegramBot` não é `sealed` porque o `DispatchProxy` gera uma subclasse dele.
- **Pergunta para uma mensagem inacessível:** um toque sobre uma mensagem que o Telegram já não entrega (`Message` nulo) só encerra o "carregando" e o usuário não vê a pergunta. É raro (mensagens muito antigas) e não está na spec.
- **Limpeza:** `PerguntasGuiadas.RespondidaDeCompras` virou um laço claro sobre os dois tipos; `DeCompras`/`DeComprasEnvio` ficaram `PerguntaDeCompras`/`EnvioDaPerguntaDeCompras`.
- **Não tratado:** o handler passou de 570 linhas; a extração de um `ComprasHandler` (recomendada na revisão do ticket 03 das compras) continua pendente. O teste do worker repete a montagem do handler de `TelegramUpdateHandlerTests` (2 usos).
- **Validar à mão no Telegram:** `/compras`, tocar em "➕ Adicionar" da Semana, ver o campo de resposta abrir com "O que anoto na lista da Semana?", responder "arroz, feijão" e ver "🛒 Lista da Semana: …"; repetir no Mês; marcar um Item e ver que o botão continua; tocar em `/lembrete` no menu "/" e responder.
