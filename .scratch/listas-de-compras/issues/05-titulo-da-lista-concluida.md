# 05: O título da lista concluída indica que ela está concluída

**What to build:** no Obsidian o título de uma nota é o nome do arquivo. Ao concluir uma Lista de Compras (`/feito`, `/compras /feito`, `/compras /mes /feito`), o arquivo ganha o sufixo " ✅" no fim do nome (`Compras da Semana 2026-10-12.md` vira `Compras da Semana 2026-10-12 ✅.md`), para a lista concluída se distinguir da ativa na pasta, nas buscas e no Histórico do Painel. Ver `../spec.md`, "Concluir" e "Arquivo da lista".

**Blocked by:** 03

**Status:** ready-for-agent

- [x] Ao concluir, o arquivo da lista é renomeado para o mesmo nome com " ✅" antes do `.md`, com o conteúdo de sempre da conclusão (`status: concluida`, `concluida_em`)
- [x] Se já existe um arquivo com esse nome (outra lista do mesmo tipo e dia já concluída), o sufixo de colisão vem depois: `… ✅ (2).md`, `… ✅ (3).md`; nenhum arquivo é sobrescrito
- [x] O Painel (Histórico) linka a lista concluída pelo nome novo; a lista ativa continua linkada pelo nome sem o sufixo
- [x] `Passar` e `Deixar` continuam achando a lista concluída (a busca é pelo frontmatter, não pelo nome)
- [x] Uma lista nova no mesmo dia da conclusão ganha o nome sem sufixo e sem ` (2)` (o nome do dia ficou livre)
- [x] Se o arquivo não puder ser renomeado (o Obsidian o segura, por exemplo), a lista fica concluída com o nome antigo e o aviso vai para o log; a resposta ao usuário é a de sempre, como no Painel (de melhor esforço)
- [x] Um arquivo que já tem " ✅" no nome (o usuário renomeou à mão, com ou sem número depois) não ganha o sufixo de novo
- [x] Os testes de conclusão que esperavam o nome antigo passam a esperar o nome novo
- [x] Testes do handler cobrindo os itens acima

## Comments

Pedido do usuário depois de usar as listas: "quando concluímos uma lista quero que o título da nota indique que está concluído". O título da nota no Obsidian é o nome do arquivo (a lista não tem cabeçalho), então o sufixo vai no nome.
- **Listas já concluídas** antes deste ticket não são renomeadas (o Marvim não mexe em arquivo do usuário sem pedido); dá para renomear à mão ou pedir uma migração.
- **O sufixo é " ✅"**, o mesmo emoji da mensagem de conclusão; trocar custa só a constante.

Concluída: 589 testes passam (23 novos ou alterados em `TelegramUpdateHandlerTests.ComprasConcluir.cs`; os de conclusão passaram a esperar o nome com o check). Decisões e pontos que a revisão levantou:
- **Onde:** só em `ListaDeComprasStore.MarkTitleAsConcluded`, depois de gravar o `status: concluida`. A gravação e o renome não são uma operação só: o renome é de melhor esforço, então uma falha nele nunca desfaz a conclusão nem faz o `ConcludeAsync` tentar de novo. O Painel e o `Passar`/`Deixar` já liam o caminho do disco, então seguiram funcionando.
- **Numeração:** o laço de colisão usa `File.Move` sem sobrescrever (` ✅`, ` ✅ (2)`, ` ✅ (3)`…); não reaproveita `VaultFiles.WriteNewFileAsync`, que reserva o nome gravando conteúdo. Uma pasta ocupando o nome com check não é tratada como colisão: o renome falha, a lista fica com o nome antigo e o aviso vai para o log.
- **Idempotência:** qualquer nome que já contém " ✅" não ganha outro (a revisão achou o caso `… ✅ (2)`).
- **Efeito colateral bom:** com o nome do dia livre, a lista nova no mesmo dia da conclusão não leva mais ` (2)` (o Passar sem lista ativa também). A spec foi atualizada nas seções "Arquivo da lista", "Concluir" e nos testes.
- **Não tratado:** o exemplo de Histórico do Painel na spec (linha 70) é genérico e não foi mexido; as listas concluídas antes deste ticket ficam como estão.
- **Validar à mão no Telegram/Obsidian:** concluir uma lista com `/feito` e ver, na pasta `Compras/` e no Painel, o nome com ✅; criar outra no mesmo dia e ver que ela nasce sem ✅ nem (2).
