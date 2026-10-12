# 02: Ver a lista e marcar Itens pelo Telegram

**What to build:** `/compras` mostra a lista da Semana e a do Mês, cada uma numa mensagem com um botão por Item; `/compras /mes` mostra só a do Mês. Tocar num Item o marca ou desmarca no arquivo e edita a própria mensagem. Ver `../spec.md`, "Ver a lista" e "Marcar pelo botão".

**Blocked by:** 01

**Status:** ready-for-agent

- [x] `/compras` responde com `Envio` (Semana) e `SegundoEnvio` (Mês); `/compras /mes` só com a do Mês
- [x] Texto "🛒 Lista da Semana (desde dd/MM): N pendentes, M comprados" e teclado com um botão por linha: pendentes primeiro (`⬜ …`, na ordem do arquivo), depois marcados (`✅ …`)
- [x] Sem lista ativa: "Não há lista da Semana ativa. Use /compras <itens> para começar", sem botões
- [x] Mais de 99 Itens: só os 99 primeiros (pela ordem dos botões) e "(+N no Obsidian)" no texto
- [x] `callback_data` `cmp:t:<lista>:<índice>:<hash de 8 hex>`, em que `<lista>` é `s` ou `m` seguido do `criada_em` em segundos Unix, com no máximo 64 bytes (testado com Item longo e acentuado)
- [x] O toque inverte `[ ]`/`[x]` só naquela linha (gravação atômica, preservando o resto e CRLF), edita a mensagem com a lista atualizada e responde ao callback; o Painel é refeito
- [x] Item mudado no Obsidian: se o índice não bate com o hash, procura pelo hash; se não achar, toast "A lista mudou" e a mensagem é refeita com a lista atual
- [x] Lista do botão concluída: toast "Essa lista já foi concluída"; lista inexistente: "Essa lista não existe mais"; nada muda
- [x] Falha de gravação: toast "❌ Erro ao salvar lista", mensagem intacta
- [x] Testes do handler cobrindo os itens acima

## Comments

Concluída: 478 testes passam (31 novos, em `TelegramUpdateHandlerTests.ComprasVer.cs`). Decisões e pontos que a revisão levantou:
- **`<lista>` do `callback_data` leva a letra do tipo** (`s1791466325`, `m1791466325`): sem ela, uma lista da Semana e uma do Mês criadas no mesmo segundo (acontece nos testes, e na vida real se alguém adicionar às duas em sequência rápida) seriam indistinguíveis. Custa 1 byte; o formato cabe nos 64 mesmo com o índice 99. A spec e o ticket 03 foram atualizados (`Passar`/`Deixar` usam o mesmo formato).
- **`BotaoDeItem`** (tipo, `criada_em`, posição, assinatura) é lido e escrito em `ComprasMensagens`; a assinatura é `ChecklistDeCompras.HashOf` (8 hex do SHA-256 do texto normalizado, então mudar só maiúsculas ou acentos no Obsidian não perde o Item).
- **Texto do botão cortado em 60 caracteres** (com `…`, sem partir um emoji): não estava na spec, mas os Itens são editáveis no Obsidian e o Telegram recusa um teclado grande demais (99 botões com Itens de milhares de caracteres). O arquivo continua com o texto inteiro.
- **Worker: "message is not modified" não é mais falha.** Se a edição da mensagem pede exatamente o que já está na tela (ex.: "A lista mudou" com a lista igual à mostrada, ou duas mensagens `/compras` da mesma lista), o `EditMessageText` lança, e antes disso o callback nunca era respondido (o "carregando" ficava preso). Agora esse erro específico é ignorado e o callback responde. Sem teste automatizado (o worker está fora dos testes, como na spec).
- **Textos que a spec não definia:** "❌ Erro ao ler lista" (leitura falhou), "Não há lista do Mês ativa. Use /compras /mes <itens> para começar", lista ativa sem Itens ("0 pendentes, 0 comprados", sem botões). O plural é o literal da spec ("1 pendentes").
- **Arquivo preso:** com um arquivo ilegível que pode ser a lista, ver a lista responde "❌ Erro ao ler lista" e o toque responde o toast de erro de gravação (nunca "a lista não existe mais"). A busca de lista é uma só (`FindList`) para adicionar, ver e marcar.
- **Itens repetidos no arquivo (só por edição manual):** o botão aponta primeiro pela posição; se as posições mudarem, cai no primeiro Item com a mesma assinatura. Uma lista da Semana concluída e outra nascida no mesmo segundo: o botão velho vale para a ativa.
- **Não tratado:** o toque relê e regrava o arquivo (uma edição do Obsidian entre as duas se perde, janela de milissegundos); a mensagem de lista antiga continua na conversa e só muda quando tocada.
- **Validar à mão no Telegram:** `/compras` com a Semana e o Mês; tocar num Item (some de cima e aparece com ✅ embaixo); abrir o arquivo no Obsidian e ver `- [x]`; no Obsidian, apagar um Item e tocar o botão dele ("A lista mudou"); mandar `/compras` duas vezes e tocar em itens nas duas mensagens.
