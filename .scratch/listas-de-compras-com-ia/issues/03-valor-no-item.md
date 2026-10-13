# 03: Valor pago no Item sem mudar a identidade dele

**What to build:** o `ChecklistDeCompras` passa a entender o sufixo ` · 2,49 €` no fim de uma linha de Item. O valor é separado do texto, e tudo que identifica o Item (comparação, hash dos botões, duplicatas, Painel) usa só o texto. Ver `../spec.md`, "Valor no Item".

**Blocked by:** nenhum

**Status:** needs-triage

- [ ] `ItemNoArquivo` ganha o valor (opcional); `Items` separa o sufixo com o regex estrito `\s·\s-?\d+,\d{2}\s€$`; um texto que só parece valor (`· 2 €`, `· 2.49 €`) fica no texto
- [ ] `Normalize`/`HashOf` de `arroz · 2,49 €` iguais aos de `arroz`; botões antigos (sem valor) continuam achando o Item depois que ele ganha valor
- [ ] `/compras arroz` com `- [x] arroz · 2,49 €` na lista: volta a `- [ ] arroz` ("Voltaram para a lista"), **sem** o valor (é uma compra nova; o valor antigo fica no histórico do bloco `## Recibos`)
- [ ] O toggle pelo botão preserva o sufixo de valor
- [ ] Os botões da lista mostram `✅ arroz · 2,49 €`; o contador do texto da lista não muda
- [ ] `Apply` insere Itens novos logo antes de uma linha `## Recibos`, se existir; senão no fim, como hoje (CRLF/LF preservados)
- [ ] Testes diretos do `ChecklistDeCompras` e testes do handler (`ComprasVer`, `Compras`) para os casos acima

## Comments
