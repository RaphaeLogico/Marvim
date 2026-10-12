# 03: Concluir a lista

**What to build:** `/compras /feito` (ou só `/feito`) conclui a lista da Semana e `/compras /mes /feito` a do Mês. Com Itens pendentes, o bot pergunta se eles passam para a próxima lista (`Passar`/`Deixar`). O Painel passa a mostrar o Histórico. Ver `../spec.md`, "Concluir" e "Painel de Compras".

**Blocked by:** 01

**Status:** ready-for-agent

- [x] `/compras /feito` muda a lista ativa da Semana para `status: concluida` e acrescenta `concluida_em` (Lisboa, pelo `TimeProvider`) antes do `---` final, de forma atômica, preservando o resto do arquivo
- [x] `/feito` e `/feito@bot` sozinhos valem como `/compras /feito`; `/compras /mes /feito` conclui a do Mês; `/compras /feito arroz` responde o texto de uso
- [x] Sem pendentes: "✅ Lista da Semana concluída (N comprados)"
- [x] Com pendentes: "✅ Lista da Semana concluída. Ficaram N pendentes: a, b, c. Passo para a próxima lista da Semana?" com os botões `Passar` (`cmp:p:<lista>`) e `Deixar` (`cmp:d:<lista>`), com `<lista>` no formato dos botões de Item (`s` ou `m` + `criada_em` em segundos Unix, como em `cmp:t:s1791466325:0:b4441a9b`); a lista já fica concluída
- [x] `Passar` acrescenta os pendentes à lista ativa do tipo no momento do toque (criando-a se preciso), com as regras de duplicata da adição, e edita a mensagem para "… N pendentes passaram para a lista da Semana", sem botões; os Itens continuam `- [ ]` na lista concluída
- [x] `Deixar` edita a mensagem para "… os pendentes ficaram na lista concluída", sem botões
- [x] Um `Passar` tocado de novo não duplica Itens
- [x] Sem lista ativa: "Não há lista da Semana ativa" e nada muda
- [x] Depois de concluir, a próxima adição cria uma lista nova; no mesmo dia, com o sufixo ` (2)`
- [x] O Painel mostra o Histórico, do `concluida_em` mais recente para o mais antigo, com "(concluída em dd/MM/yyyy)"
- [x] Testes do handler cobrindo os itens acima

## Comments

Concluída: 528 testes passam (53 novos, em `TelegramUpdateHandlerTests.ComprasConcluir.cs`). Decisões e pontos que a revisão levantou:
- **Comandos:** `/feito` e `/feito@bot` sozinhos passam pelas mesmas regras de `/compras /feito`; com qualquer coisa a mais (`/feito arroz`, `/feito /mes`) caem no texto de uso. O `/feito` não diferencia maiúsculas como subcomando (`/compras /FEITO`). Para concluir o Mês só `/compras /mes /feito`.
- **Textos que a spec não definia ou que ficaram em "…":** as mensagens editadas pelos botões são "✅ Lista da Semana concluída. 2 pendentes passaram para a lista da Semana" e "✅ Lista da Semana concluída. Os pendentes ficaram na lista concluída" (o "…" da spec lido como o título); "Nenhum pendente para passar" quando o usuário marcou tudo depois da pergunta; "Não há lista do Mês ativa" para `/feito` sem lista. O plural é o literal da spec ("1 pendentes", "1 comprados").
- **Pergunta limitada:** a pergunta lista no máximo 20 pendentes (cada nome cortado em 60 caracteres, como nos botões) e termina em "e mais N", para caber nos 4096 caracteres de uma mensagem do Telegram. Não estava na spec.
- **Bug achado na revisão (corrigido):** `Passar` e o toque de Item usavam a mesma busca de lista, que prefere a ativa. Se uma lista nova nascesse no mesmo segundo da concluída, `Passar` leria os pendentes da lista nova e os "passaria" para ela mesma. Agora cada botão diz de qual estado é (`Passar` busca a concluída, o toque de Item busca a ativa), com teste para os dois.
- **`Passar`:** copia os Itens que ainda estão pendentes na lista concluída (se o usuário marcou algum depois da pergunta, ele não passa) para a lista ativa do momento, criando-a se preciso, com as regras de duplicata. Os Itens continuam `- [ ]` na lista concluída. Um `Passar` repetido não duplica; se o Item já passado foi marcado como comprado entre os dois toques, o segundo `Passar` o desmarca (é a regra de duplicata da adição).
- **Painel:** o Histórico lista as concluídas do `concluida_em` mais recente para o mais antigo, com a data de Lisboa; uma concluída sem `concluida_em` válido entra sem data, depois das datadas (ordenada por `criada_em`). Uma concluída ilegível ou com frontmatter inválido não aparece (aviso no log).
- **Duas listas ativas do mesmo tipo (arquivo copiado à mão):** `/feito` conclui a de `criada_em` mais recente; a outra volta a valer como ativa (aviso no log) e um segundo `/feito` a conclui.
- **Refatoração:** a reescrita de frontmatter do `LembreteStore` virou `VaultFiles.WithFrontmatterProperties` (mesmo comportamento, CRLF incluso), para a conclusão a reaproveitar; a mensagem da `IOException` para um frontmatter sem fechamento perdeu o caminho do arquivo e a palavra "Lembrete". As quatro operações do store (anotar, marcar, concluir, passar) dividem `RunAsync` (retentativa + Painel).
- **Não tratado:** um `/compras /feito` reprocessado depois de uma queda responde "Não há lista da Semana ativa" (a primeira resposta, com a pergunta, se perde) e, se já houver uma lista nova, conclui essa. A spec só cobre o reprocessamento da adição. O handler já passa das 550 linhas e o bloco de compras é grande: a revisão recomenda extrair um `ComprasHandler` (com `_compras` e as respostas) antes de novas funções de compras; os testes continuam no seam do handler.
- **Validar à mão no Telegram:** `/compras arroz, sal`, marcar o arroz, `/feito`, tocar `Passar` e ver a lista nova com o sal; repetir com `Deixar`; abrir o Painel no Obsidian e ver as Ativas e o Histórico; `/compras /mes /feito` sem lista do Mês.
