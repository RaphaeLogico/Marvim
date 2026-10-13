# 05: Confirmar grava a Conciliação e conclui a lista quando não falta nada

**What to build:** o toque em `✅ Confirmar` da prévia do Recibo marca os Itens casados com o valor, acrescenta os extras já marcados e o bloco `## Recibos` (imagem + total), tudo numa reescrita atômica. Se não sobrar nenhum pendente, a lista é concluída pelo caminho do `/feito`. Ver `../spec.md`, de "Confirmar grava a Conciliação" a "Conclusão automática".

**Blocked by:** 03, 04

**Status:** needs-triage

- [x] Casados achados pelo hash (a lista pode ter mudado desde a prévia): `- [x] arroz · 2,49 €`; já marcado só ganha o valor; sumido vira extra
- [x] Extras como `- [x] chocolate · 1,29 €`, mesmo repetindo um Item marcado de outro Recibo, inseridos antes de `## Recibos`
- [x] Bloco `## Recibos` criado no primeiro Recibo; cada Recibo acrescenta `### dd/MM/yyyy HH:mm · total` + `![[Anexos/…]]` no fim
- [x] Uma única reescrita atômica com `Retentativa`; CRLF/LF e texto do usuário preservados; Painel refeito
- [x] Prévia editada para "✅ Recibo conciliado: …" sem botões; a Confirmação sai do armazém
- [x] Falha de gravação: toast "❌ Erro ao salvar lista"; a Confirmação continua e pode ser confirmada de novo
- [x] Zero pendentes depois do Confirmar: conclui como `/feito` (frontmatter, ` ✅` no nome, Painel) e a edição acrescenta "· Lista da Semana concluída"
- [x] Marcar o último Item pelo botão continua sem concluir
- [x] Segundo Recibo na mesma lista acumula no bloco; Recibo numa lista que foi concluída entre a prévia e o toque → toast "Essa lista já foi concluída"
- [x] Testes do handler com o conteúdo exato do arquivo antes/depois, inclusive CRLF e lista editada no meio

## Comments

Concluída: 879 testes passam e 2 ficam pulados; 41 novos (`ChecklistDeComprasReciboTests` com 15 casos puros, `TelegramUpdateHandlerTests.RecibosConfirmar.cs` com 22 de ponta a ponta e o resumo em `ReciboMensagensTests`). Decisões e pontos que valem registro:
- **Peças novas:** `ChecklistDeCompras.Reconcile` (função pura: texto da lista + leitura → texto novo + `ResultadoDaConciliacao`), `ListaDeComprasStore.ReconcileAsync` (leitura, `Reconcile`, gravação atômica, conclusão e Painel), `ReciboMensagens.Conciliado` (o resumo) e o `ConfirmReceiptAsync` no handler. `ConfirmacaoDeRecibo` ganhou `ListaCriadaEm`. A inserção de linhas de Item antes de `## Recibos` virou `InsertItemLines`, que o `Apply` (adições) e o `Reconcile` (extras) compartilham.
- **Os Itens são achados pelo texto, não pelo hash:** a spec dizia "pelo hash"; o `Reconcile` compara `Normalize(texto)` (o mesmo critério do hash, sem a colisão de 32 bits) e prefere um Item pendente; se o usuário já o marcou no celular, só ganha o valor. Um Item que o Recibo comprou mas que sumiu da lista, ou que já tem o valor de outro Recibo, entra como Item novo marcado (conta em "fora da lista"). Dois pendentes com o mesmo texto não são conciliados duas vezes na mesma linha.
- **Identidade da lista:** o Confirmar só grava se a lista ativa do tipo tem o mesmo `criada_em` da lista que o Recibo viu. Lista concluída com `/feito`, apagada, ou substituída por uma nova entre a prévia e o toque → toast "Essa lista já foi concluída", nada gravado, e a Confirmação continua (o usuário pode descartar ou trocar de lista). Limite conhecido: duas listas criadas no mesmo segundo de relógio não se distinguem.
- **Uma gravação só:** Itens, extras, bloco `## Recibos` e, se nada sobrou pendente, `status: concluida` + `concluida_em` vão na mesma troca atômica; depois o arquivo é renomeado com ` ✅` (melhor esforço, como no `/feito`) e o Painel é refeito. A próxima adição abre uma lista nova sem ` (2)` (testado). Marcar o último Item pelo botão continua sem concluir (testado).
- **Bloco `## Recibos`:** criado no primeiro Recibo com `### dd/MM/yyyy HH:mm · total` (hora de Lisboa do Confirmar) e a imagem `![[Anexos/Recibo …]]`; os seguintes acrescentam abaixo, e os Itens novos (de qualquer origem) continuam entrando antes do bloco. CRLF, propriedades e texto do usuário preservados (testado nos dois níveis).
- **Extras:** o nome que a IA deu passa pela mesma limpeza do texto digitado (sem marcador colado, sem sufixo de valor, espaços colapsados; vazio vira "item"). Entram na ordem do Recibo, depois os que sumiram da lista.
- **Resumo:** "✅ Recibo conciliado: 2 comprados, 1 fora da lista, faltaram café e sal · 4,67 €" (+ " · Lista da Semana concluída"). Até 5 pendentes são listados em português corrido; com mais, "faltaram 6 itens". Mantive "1 comprados", no padrão do "1 pendentes" que a lista já usa.
- **Falha de gravação:** toast "❌ Erro ao salvar lista", nenhum `.tmp` sobra, a lista fica intacta e a Confirmação continua; o segundo toque funciona (testado com o arquivo preso). Toque repetido depois do sucesso → "Essa confirmação expirou", sem gravar de novo. O Descartar depois do Confirmar não apaga a foto da lista.
- **Descontos:** não viram linha na lista (só entram no total do título do bloco); o total e a diferença ficam visíveis na imagem anexada.
- **Não tratado / validar à mão:** com um cupom de verdade, abrir a lista no Obsidian e conferir o bloco `## Recibos` (a imagem embutida e a legibilidade do valor `· 2,49 €` no checklist).
