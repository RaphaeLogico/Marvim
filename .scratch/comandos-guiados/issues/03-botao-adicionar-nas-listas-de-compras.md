# 03: Botão "➕ Adicionar" nas listas de compras

**What to build:** as mensagens de lista do `/compras` ganham um botão "➕ Adicionar". Tocar nele pergunta "O que anoto na lista da Semana?" (ou "do Mês?") com resposta forçada, e a resposta é anotada como em `/compras <itens>`. Ver `../spec.md`, "Compras, botão", "Compras, toque no botão" e "Compras, a resposta".

**Blocked by:** 01, 02

**Status:** ready-for-agent

- [ ] Toda mensagem de lista (com Itens, sem Itens e "Não há lista … ativa") termina com um botão "➕ Adicionar" com `callback_data` `cmp:a:s` (Semana) ou `cmp:a:m` (Mês), depois dos botões de Item
- [ ] Com 99 ou mais Itens o teclado tem 99 botões de Item mais o "➕ Adicionar" (100 no total), e o texto continua dizendo "(+N no Obsidian)"
- [ ] A mensagem editada depois de marcar ou desmarcar um Item, e a refeita depois de "A lista mudou", continuam com o botão
- [ ] Tocar em "➕ Adicionar" devolve uma mensagem nova com a pergunta "🛒 O que anoto na lista da Semana?" ou "…do Mês?", com `ForceReply` (placeholder "arroz, feijão"), sem editar a lista, e encerra o "carregando"
- [ ] Uma mensagem de texto do usuário autorizado que responde a uma mensagem do bot com uma dessas perguntas é anotada na lista do tipo da pergunta, criando-a se preciso, com as regras de `/compras <itens>` (mesma gravação, duplicatas, resposta e Painel)
- [ ] Uma resposta sem nenhum Item (`,,`) responde o texto de uso; uma que começa com `/` executa o comando; uma resposta a outra mensagem continua virando Nota
- [ ] Um `callback_data` `cmp:a:` mal formado só encerra o "carregando"; toque de usuário não autorizado é ignorado
- [ ] Testes do handler cobrindo os itens acima
