# 03: Valor pago no Item sem mudar a identidade dele

**What to build:** o `ChecklistDeCompras` passa a entender o sufixo ` · 2,49 €` no fim de uma linha de Item. O valor é separado do texto, e tudo que identifica o Item (comparação, hash dos botões, duplicatas, Painel) usa só o texto. Ver `../spec.md`, "Valor no Item".

**Blocked by:** nenhum

**Status:** needs-triage

- [x] `ItemNoArquivo` ganha o valor (opcional); `Items` separa o sufixo com o regex estrito `\s·\s-?\d+,\d{2}\s€$`; um texto que só parece valor (`· 2 €`, `· 2.49 €`) fica no texto
- [x] `Normalize`/`HashOf` de `arroz · 2,49 €` iguais aos de `arroz`; botões antigos (sem valor) continuam achando o Item depois que ele ganha valor
- [x] `/compras arroz` com `- [x] arroz · 2,49 €` na lista: volta a `- [ ] arroz` ("Voltaram para a lista"), **sem** o valor (é uma compra nova; o valor antigo fica no histórico do bloco `## Recibos`)
- [x] O toggle pelo botão preserva o sufixo de valor
- [x] Os botões da lista mostram `✅ arroz · 2,49 €`; o contador do texto da lista não muda
- [x] `Apply` insere Itens novos logo antes de uma linha `## Recibos`, se existir; senão no fim, como hoje (CRLF/LF preservados)
- [x] Testes diretos do `ChecklistDeCompras` e testes do handler (`ComprasVer`, `Compras`) para os casos acima

## Comments

Concluída: 645 testes passam (39 novos: `DinheiroTests`, `ChecklistDeComprasValorTests` e `TelegramUpdateHandlerTests.ComprasValor.cs`). Decisões e pontos que valem registro:
- **Peça nova:** `Dinheiro` (formata cêntimos em `2,49 €`, sem separador de milhar, e separa o sufixo ` · 2,49 €` do fim de uma linha). É a "formatação de valor num lugar só" que o ticket 02 pedia; o 02 só a reaproveita.
- **`ItemNoArquivo.Texto` nunca tem o sufixo:** o valor vai num campo próprio (`ValorCentimos`). Assim `Normalize`, `HashOf`, `FindItem`, `Classify` e `PendingTexts` não mudaram, e o `/feito` lista pendentes sem o valor.
- **Formato estrito, um pouco mais tolerante em espaços que o regex da spec:** aceita espaços repetidos em volta do `·` e do `€`, mas `2.49`, `2,4`, `2,499`, `EUR` e um `· 2,49 €` sem texto antes ficam no texto do Item. Um número com tantos dígitos que estoura `long` também fica no texto.
- **Reativar tira o valor** (`/compras arroz` com `- [x] arroz · 2,49 €` vira `- [ ] arroz`). O `Toggle` mantém.
- **Inserção antes de `## Recibos`:** o título é achado depois do frontmatter (comparando sem espaços no fim). Os Itens novos entram depois do último Item e antes das linhas em branco que o separam do bloco; sem linha em branco, uma é acrescentada. CRLF/LF preservados. Linhas `- [ ]` soltas dentro do bloco continuam sendo Itens (o usuário pode escrever ali).
- **Não tratado:** nada grava valor ainda (isso é o ticket 05).
