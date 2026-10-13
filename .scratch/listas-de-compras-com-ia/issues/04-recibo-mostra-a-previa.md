# 04: `/recibo` lê a foto e mostra a prévia da Conciliação

**What to build:** uma foto com a legenda `/recibo` (ou `/recibo /mes`) é guardada como Anexo, lida pela `ILeitorDeRecibos` com os pendentes da lista ativa e respondida com a prévia e os botões Confirmar / Trocar / Descartar. Nesta fatia, Confirmar ainda não grava (ticket 05). Também nasce o armazém de Confirmações em memória. Ver `../spec.md`, "Recibo" (até "Prévia"), e o ADR 0003.

**Blocked by:** 01, 02

**Status:** needs-triage

- [ ] Legenda `/recibo`, `/recibo /mes` ou `/recibo /mês` (sem espaços nas pontas) em foto ou imagem como arquivo dispara o Recibo; outras legendas continuam virando Nota
- [ ] `/recibo` em texto pergunta pela foto (resposta forçada, com a lista no texto da pergunta); uma foto respondendo à pergunta é um Recibo daquela lista
- [ ] Álbum com `/recibo` responde "Manda um Recibo por vez" e não grava nada
- [ ] Sem lista ativa do tipo: "Não há lista da Semana ativa", sem chamar a LLM e sem Anexo
- [ ] Anexo `Anexos/Recibo yyyy-MM-dd.jpg` (Lisboa, ` (2)` em colisão), gravado antes da leitura
- [ ] "digitando…" antes da chamada à LLM
- [ ] Prévia no formato da spec (partes vazias omitidas, aviso de soma divergente e de total calculado) com `rec:c:`, `rec:t:` e `rec:d:` + id da mensagem
- [ ] Armazém de Confirmações singleton, chaveado pelo id da mensagem, expira em 24 h pelo `TimeProvider`; botão sem Confirmação → toast "Essa confirmação expirou"
- [ ] Trocar: lê de novo com os pendentes da outra lista e edita a prévia; sem lista ativa do outro tipo → toast "Não há lista do Mês ativa"
- [ ] Descartar: apaga o Anexo, edita para "🗑️ Descartado" e tira a Confirmação
- [ ] Sem chave configurada: "Leitura de recibos não configurada", sem gravar Anexo
- [ ] Testes do handler com `FakeLeitorDeRecibos`, Vault temporário e `FakeTimeProvider` para cada item acima

## Comments
