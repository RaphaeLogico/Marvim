# 04: `/compras` vazio pergunta o que anotar e `/lista` mostra as listas

**What to build:** no celular, tocar em `/compras` no menu "/" devolve a lista, e não a pergunta de que o botão "➕ Adicionar" já sabe fazer. Separar os dois usos: o comando novo `/lista` mostra as listas (o que o `/compras` vazio fazia), e o `/compras` vazio pergunta "🛒 O que anoto na lista da Semana?" (ou "do Mês?" com `/compras /mes`). Ver `../spec.md`, "`/lista` e o `/compras` vazio".

**Blocked by:** 03 (as perguntas e o tratamento da resposta já existem lá)

**Status:** ready-for-agent

- [x] `/lista` (e `/lista@bot`) mostra as duas listas ativas, e `/lista /mes` só a do Mês, com a mesma mensagem, os mesmos botões de Item e o "➕ Adicionar" que o `/compras` vazio e o `/compras /mes` mostravam
- [x] `/lista` com qualquer outro argumento (`/lista arroz`, `/lista /feito`, `/lista /xyz`) responde "Use /lista ou /lista /mes" e não grava nada
- [x] `/compras`, `/compras@bot` e `/compras   ` respondem "🛒 O que anoto na lista da Semana?" com `ForceReply` (placeholder "arroz, feijão"), e `/compras /mes` responde "🛒 O que anoto na lista do Mês?", igual ao toque em "➕ Adicionar"; não gravam nada
- [x] A resposta a essa pergunta é anotada na lista do tipo, como no ticket 03 (nenhum código novo para isso: só conferir pelo caminho do comando)
- [x] Não mudam: `/compras <itens>`, `/compras /mes <itens>`, `/compras /feito`, `/compras /mes /feito`, `/feito`; `/compras /xyz` continua respondendo o texto de uso do `/compras`
- [x] O menu "/" registrado pelo worker ganha `lista` ("Ver as listas de compras"), e a mensagem de `/start` cita o `/lista`
- [x] Os testes de `TelegramUpdateHandlerTests.ComprasVer.cs` e os demais que mandavam `/compras` vazio ou `/compras /mes` para ver a lista passam a mandar `/lista`; os testes do menu (`MenuDeComandosTests`) e do `/start` esperam o comando novo
- [x] Testes do handler cobrindo os itens acima

## Comments

Aberto a pedido do usuário depois de usar o ticket 03 no celular: o `/lembrete` vazio ficou bom, mas o `/compras` vazio continuava devolvendo a lista. Implementada depois: 580 testes passam (14 novos; os de `ComprasVer` agora mandam `/lista`).
- **Nome:** `/lista` é uma proposta (alternativas: `/ver`, `/mercado`); trocar custa só a constante e a descrição do menu.
- **Lista do Mês:** continua só pelo `/compras /mes` digitado ou pelo "➕ Adicionar" da mensagem de `/lista` (o menu só manda o primeiro token).
- **Texto "Não há lista … ativa. Use /compras <itens> para começar":** continua certo e não muda.
- **Validar à mão no Telegram:** tocar em `/compras` no menu e ver o campo de resposta abrir com "O que anoto na lista da Semana?"; tocar em `/lista` e ver as listas; no "➕ Adicionar" da lista do Mês, responder e ver "🛒 Lista do Mês: …".
- **Menu:** a descrição do `/compras` passou de "Anotar ou ver a lista de compras" para "Anotar na lista de compras" (a spec só pedia a do `/lista`, mas manter o "ver" passaria a mentir). O `/lista` ficou "Ver as listas de compras", logo depois do `/compras`.
- **`/start`:** "…, /compras <itens> para anotar na lista de compras e /lista para ver as listas (e /feito quando terminar a compra)".
- **Código:** `TryParseVer` virou `TryParseSemItens` (serve aos dois comandos: `/lista` mostra, `/compras` pergunta); `/lista` tem o próprio `HandleShoppingList`, e os argumentos do comando são lidos uma vez só em `HandleCommandAsync`. Só o `/compras` vazio ganhou pergunta; `/compras /xyz` continua respondendo o uso do `/compras`.
- **Não tratado:** a documentação histórica de `.scratch/listas-de-compras/` ainda fala em `/compras` para ver a lista (é histórico). Falta um teste de `/compras` vazio com a lista do Mês já existente (a pergunta não lê nada, então é inofensivo).
