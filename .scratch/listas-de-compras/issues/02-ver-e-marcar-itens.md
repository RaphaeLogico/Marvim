# 02: Ver a lista e marcar Itens pelo Telegram

**What to build:** `/compras` mostra a lista da Semana e a do Mês, cada uma numa mensagem com um botão por Item; `/compras /mes` mostra só a do Mês. Tocar num Item o marca ou desmarca no arquivo e edita a própria mensagem. Ver `../spec.md`, "Ver a lista" e "Marcar pelo botão".

**Blocked by:** 01

**Status:** ready-for-agent

- [ ] `/compras` responde com `Envio` (Semana) e `SegundoEnvio` (Mês); `/compras /mes` só com a do Mês
- [ ] Texto "🛒 Lista da Semana (desde dd/MM): N pendentes, M comprados" e teclado com um botão por linha: pendentes primeiro (`⬜ …`, na ordem do arquivo), depois marcados (`✅ …`)
- [ ] Sem lista ativa: "Não há lista da Semana ativa. Use /compras <itens> para começar", sem botões
- [ ] Mais de 99 Itens: só os 99 primeiros (pela ordem dos botões) e "(+N no Obsidian)" no texto
- [ ] `callback_data` `cmp:t:<criada_em em segundos Unix>:<índice>:<hash de 8 hex>`, com no máximo 64 bytes (testado com Item longo e acentuado)
- [ ] O toque inverte `[ ]`/`[x]` só naquela linha (gravação atômica, preservando o resto e CRLF), edita a mensagem com a lista atualizada e responde ao callback; o Painel é refeito
- [ ] Item mudado no Obsidian: se o índice não bate com o hash, procura pelo hash; se não achar, toast "A lista mudou" e a mensagem é refeita com a lista atual
- [ ] Lista do botão concluída: toast "Essa lista já foi concluída"; lista inexistente: "Essa lista não existe mais"; nada muda
- [ ] Falha de gravação: toast "❌ Erro ao salvar lista", mensagem intacta
- [ ] Testes do handler cobrindo os itens acima
