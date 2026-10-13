# 04: `/compras` vazio pergunta o que anotar e `/lista` mostra as listas

**What to build:** no celular, tocar em `/compras` no menu "/" devolve a lista, e não a pergunta de que o botão "➕ Adicionar" já sabe fazer. Separar os dois usos: o comando novo `/lista` mostra as listas (o que o `/compras` vazio fazia), e o `/compras` vazio pergunta "🛒 O que anoto na lista da Semana?" (ou "do Mês?" com `/compras /mes`). Ver `../spec.md`, "`/lista` e o `/compras` vazio".

**Blocked by:** 03 (as perguntas e o tratamento da resposta já existem lá)

**Status:** ready-for-agent

- [ ] `/lista` (e `/lista@bot`) mostra as duas listas ativas, e `/lista /mes` só a do Mês, com a mesma mensagem, os mesmos botões de Item e o "➕ Adicionar" que o `/compras` vazio e o `/compras /mes` mostravam
- [ ] `/lista` com qualquer outro argumento (`/lista arroz`, `/lista /feito`, `/lista /xyz`) responde "Use /lista ou /lista /mes" e não grava nada
- [ ] `/compras`, `/compras@bot` e `/compras   ` respondem "🛒 O que anoto na lista da Semana?" com `ForceReply` (placeholder "arroz, feijão"), e `/compras /mes` responde "🛒 O que anoto na lista do Mês?", igual ao toque em "➕ Adicionar"; não gravam nada
- [ ] A resposta a essa pergunta é anotada na lista do tipo, como no ticket 03 (nenhum código novo para isso: só conferir pelo caminho do comando)
- [ ] Não mudam: `/compras <itens>`, `/compras /mes <itens>`, `/compras /feito`, `/compras /mes /feito`, `/feito`; `/compras /xyz` continua respondendo o texto de uso do `/compras`
- [ ] O menu "/" registrado pelo worker ganha `lista` ("Ver as listas de compras"), e a mensagem de `/start` cita o `/lista`
- [ ] Os testes de `TelegramUpdateHandlerTests.ComprasVer.cs` e os demais que mandavam `/compras` vazio ou `/compras /mes` para ver a lista passam a mandar `/lista`; os testes do menu (`MenuDeComandosTests`) e do `/start` esperam o comando novo
- [ ] Testes do handler cobrindo os itens acima

## Comments

Aberto a pedido do usuário depois de usar o ticket 03 no celular: o `/lembrete` vazio ficou bom, mas o `/compras` vazio continuava devolvendo a lista. Só spec e ticket por enquanto, sem código.
- **Nome:** `/lista` é uma proposta (alternativas: `/ver`, `/mercado`); trocar custa só a constante e a descrição do menu.
- **Lista do Mês:** continua só pelo `/compras /mes` digitado ou pelo "➕ Adicionar" da mensagem de `/lista` (o menu só manda o primeiro token).
- **Texto "Não há lista … ativa. Use /compras <itens> para começar":** continua certo e não muda.
- **Validar à mão no Telegram:** tocar em `/compras` no menu e ver o campo de resposta abrir com "O que anoto na lista da Semana?"; tocar em `/lista` e ver as listas; no "➕ Adicionar" da lista do Mês, responder e ver "🛒 Lista do Mês: …".
