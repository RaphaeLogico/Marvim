# 05: Confirmar grava a Conciliação e conclui a lista quando não falta nada

**What to build:** o toque em `✅ Confirmar` da prévia do Recibo marca os Itens casados com o valor, acrescenta os extras já marcados e o bloco `## Recibos` (imagem + total), tudo numa reescrita atômica. Se não sobrar nenhum pendente, a lista é concluída pelo caminho do `/feito`. Ver `../spec.md`, de "Confirmar grava a Conciliação" a "Conclusão automática".

**Blocked by:** 03, 04

**Status:** needs-triage

- [ ] Casados achados pelo hash (a lista pode ter mudado desde a prévia): `- [x] arroz · 2,49 €`; já marcado só ganha o valor; sumido vira extra
- [ ] Extras como `- [x] chocolate · 1,29 €`, mesmo repetindo um Item marcado de outro Recibo, inseridos antes de `## Recibos`
- [ ] Bloco `## Recibos` criado no primeiro Recibo; cada Recibo acrescenta `### dd/MM/yyyy HH:mm · total` + `![[Anexos/…]]` no fim
- [ ] Uma única reescrita atômica com `Retentativa`; CRLF/LF e texto do usuário preservados; Painel refeito
- [ ] Prévia editada para "✅ Recibo conciliado: …" sem botões; a Confirmação sai do armazém
- [ ] Falha de gravação: toast "❌ Erro ao salvar lista"; a Confirmação continua e pode ser confirmada de novo
- [ ] Zero pendentes depois do Confirmar: conclui como `/feito` (frontmatter, ` ✅` no nome, Painel) e a edição acrescenta "· Lista da Semana concluída"
- [ ] Marcar o último Item pelo botão continua sem concluir
- [ ] Segundo Recibo na mesma lista acumula no bloco; Recibo numa lista que foi concluída entre a prévia e o toque → toast "Essa lista já foi concluída"
- [ ] Testes do handler com o conteúdo exato do arquivo antes/depois, inclusive CRLF e lista editada no meio

## Comments
