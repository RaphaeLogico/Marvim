# Spec: Listas de Compras

Status: ready-for-agent

## Problem Statement

As compras da casa vão surgindo aos poucos ao longo dos dias: acabou o café, falta sabão, lembrei do azeite. Hoje eu anoto em lugares diferentes (ou esqueço), e no mercado não tenho uma lista só. Além disso há dois ritmos: a reposição da semana e a compra grande do mês. Quero mandar os itens pelo Telegram no momento em que lembro, ver e marcar a lista no celular enquanto compro, dizer quando terminei, e ter tudo guardado no Obsidian, com o histórico das compras anteriores.

## Solution

Um comando novo, `/compras`, com subcomandos escritos depois dele. `/compras arroz, feijão` acrescenta Itens à **Lista de Compras** da Semana; `/compras /mes …` faz o mesmo na do Mês. A lista é acumulativa: recebe Itens aos poucos enquanto está ativa e é criada sozinha na primeira adição. `/compras` sem texto mostra as duas listas, cada uma numa mensagem, com um botão por Item que marca ou desmarca. `/compras /feito` (ou só `/feito`) diz que a compra da Semana foi feita: a lista fica **concluída**, e, se sobraram Itens pendentes, o bot pergunta se eles passam para a próxima lista. Cada lista é um arquivo Markdown com checklist nativo do Obsidian na pasta `Compras/` do Vault, e o **Painel de Compras** mostra as listas ativas e o histórico das concluídas.

## User Stories

1. Como usuário, quero mandar `/compras arroz, feijão` e ter os dois Itens na lista da Semana, para anotar no momento em que lembro.
2. Como usuário, quero mandar vários Itens numa mensagem, separados por vírgula ou um por linha.
3. Como usuário, quero mandar `/compras /mes sabão em pó` para anotar algo na lista do Mês.
4. Como usuário, quero que a lista seja criada sozinha na primeira adição, sem um passo a mais.
5. Como usuário, quero ir acrescentando Itens à mesma lista ao longo dos dias, até fazer a compra.
6. Como usuário, quero que um Item já pendente não seja duplicado (sem diferenciar maiúsculas nem acentos), e que a resposta me diga que ele já estava lá.
7. Como usuário, quero que um Item já marcado como comprado volte a ficar pendente quando eu o mando de novo.
8. Como usuário, quero mandar `/compras` e ver as listas da Semana e do Mês, com um botão por Item, para marcar o que já pus no carrinho.
9. Como usuário, quero que tocar num Item o marque como comprado (ou desmarque) e atualize a mesma mensagem, sem encher o chat.
10. Como usuário, quero mandar `/compras /feito` (ou só `/feito`) quando terminar a compra da Semana, e `/compras /mes /feito` para a do Mês.
11. Como usuário, quero que, ao concluir com Itens pendentes, o bot pergunte se eles passam para a próxima lista, para eu decidir caso a caso.
12. Como usuário, quero que, depois de concluir, a próxima adição comece uma lista nova, e que só exista uma lista ativa de cada tipo.
13. Como usuário, quero ver e editar as listas no Obsidian (marcar, apagar, acrescentar Itens) e que o bot respeite o que eu mudei.
14. Como usuário, quero um Painel de Compras no Obsidian com links para as listas ativas e o histórico das concluídas, da mais recente para a mais antiga.
15. Como usuário, quero que as listas concluídas fiquem no Vault como histórico, com a data em que foram criadas e concluídas.
16. Como usuário, quero que `/compras` e `/feito` apareçam no menu "/" do Telegram e que o `/start` os mencione.
17. Como usuário, quero receber "❌ Erro ao salvar lista" quando não der para gravar, para eu saber que o Item não foi anotado.

## Implementation Decisions

- **Vocabulário:** **Lista de Compras** (da Semana ou do Mês; ativa ou concluída), **Item** e **Painel de Compras** (ver `GLOSSARY.md`). A Lista de Compras não é uma Nota: não vai para a Inbox, não tem Categorias e não cria Hub; uma Hashtag no texto de um Item é só texto. O Painel não é um Hub.
- **Persistência:** tudo na pasta `Compras/` da raiz do Vault (criada na primeira gravação), seguindo a linha do ADR 0001: o Vault é a fonte da verdade e o Marvim relê os arquivos a cada operação, sem cópia em memória. Só os `.md` diretamente em `Compras/` são considerados.
- **Arquivo da lista:** `Compras/Compras da Semana yyyy-MM-dd.md` ou `Compras/Compras do Mês yyyy-MM-dd.md`, com a data de criação em Lisboa; em colisão, sufixo ` (2)`, ` (3)`… (`VaultFiles.WriteNewFileAsync`). Quando a lista é concluída, o arquivo é renomeado com ` ✅` no fim do nome (`Compras da Semana 2026-10-12 ✅.md`), que é o título da nota no Obsidian; se esse nome já existe, ` (2)`, ` (3)`… vêm depois do check. Formato, em UTF-8 sem BOM:
  ```
  ---
  tipo: semana
  status: ativa
  criada_em: 2026-10-12T09:30:00+01:00
  ---

  - [ ] arroz
  - [ ] feijão
  ```
  `tipo` é `semana` ou `mes`; `status` é `ativa` ou `concluida`; `concluida_em` entra (antes do `---` final) quando a lista é concluída. As datas usam `FusoLisboa.Iso` e o `TimeProvider`. O corpo é só a checklist, sem título (o Obsidian mostra o nome do arquivo).
- **Qual lista está ativa:** a de `status: ativa` com aquele `tipo`. Se houver duas (um arquivo copiado à mão), vale a de `criada_em` mais recente e a outra é ignorada (aviso no log). Arquivos com frontmatter sem `tipo`/`status` válidos são ignorados (aviso no log), como os Lembretes inválidos. Um arquivo ilegível (preso pelo Obsidian) faz a operação falhar com "❌ Erro ao salvar lista", em vez de concluir que não há lista ativa e criar uma segunda.
- **Itens no arquivo:** uma linha `- [ ] texto` (pendente) ou `- [x] texto` / `- [X] texto` (marcado), com qualquer indentação. Outras linhas (texto que o usuário escreveu) são preservadas e ignoradas. Um Item novo vai para o fim do arquivo. Marcar, desmarcar e reativar trocam só o `[ ]`/`[x]` daquela linha. Toda reescrita é atômica (`VaultFiles.ReplaceAtomicallyAsync`), preserva CRLF/LF e tem a retentativa de sempre (`Retentativa`, 3 tentativas); depois, "❌ Erro ao salvar lista".
- **Comandos:** o texto depois de `/compras` (ou `/compras@bot`) é lido assim: um `/mes` (ou `/mês`, sem diferenciar maiúsculas) opcional no início escolhe a lista do Mês; senão é a da Semana. Em seguida, `/feito` conclui a lista; nada mostra a lista; qualquer outro texto são Itens. `/feito` sozinho (ou `/feito@bot`) é o mesmo que `/compras /feito`. Qualquer outra combinação (`/compras /feito arroz`, `/compras /xyz`, `/compras ,,`) responde "Use /compras <itens>, /compras /mes <itens> ou /compras /feito". O texto de uma Nota e a legenda de imagem continuam como hoje (uma legenda que começa com `/` vira Nota).
- **Separar Itens:** quebra de linha e vírgula separam Itens. Cada Item tem espaços nas pontas e espaços repetidos removidos, e perde um marcador inicial colado (`- [ ]`, `- [x]`, `-`, `*`, `•`). Itens vazios são descartados. Quantidade e marca são texto livre.
- **Adição:** a comparação entre Itens ignora maiúsculas, acentos e espaços repetidos. Um Item igual a um pendente não é acrescentado; igual a um marcado, é desmarcado; repetido na mesma mensagem, entra uma vez. Sem lista ativa do tipo, a adição cria a lista. A resposta resume, omitindo as partes vazias:
  ```
  🛒 Lista da Semana: arroz, feijão
  Já estavam na lista: sal
  Voltaram para a lista: café
  ```
  Quando a lista acabou de ser criada, a primeira linha é "🛒 Nova lista da Semana: …". Um `/compras` reprocessado depois de uma queda não duplica nada (a própria regra de duplicata cobre isso).
- **Ver a lista:** `/compras` responde com duas mensagens (`Envio` e `SegundoEnvio`): a da Semana e a do Mês; `/compras /mes` só a do Mês. O texto é "🛒 Lista da Semana (desde 12/10): 3 pendentes, 2 comprados", e o teclado tem um botão por Item, um por linha: primeiro os pendentes (`⬜ arroz`), na ordem do arquivo, depois os marcados (`✅ feijão`). O Telegram aceita até 100 botões: acima de 99 Itens, os excedentes não aparecem e o texto diz "(+N no Obsidian)". Sem lista ativa, o texto é "Não há lista da Semana ativa. Use /compras <itens> para começar", sem botões.
- **Marcar pelo botão:** `callback_data` `cmp:t:<lista>:<índice>:<hash>`, com no máximo 64 bytes, em que `<lista>` é a letra do tipo (`s` ou `m`) seguida do `criada_em` em segundos Unix (o tipo vai junto porque uma lista da Semana e uma do Mês podem nascer no mesmo segundo; `Passar` e `Deixar` usam a mesma `<lista>`), `<índice>` a posição do Item entre os Itens do arquivo e `<hash>` 8 caracteres hexadecimais do texto normalizado do Item. O toque inverte o estado do Item e edita a mensagem com a lista atualizada. Se o Item daquele índice não tem mais aquele hash (o arquivo mudou no Obsidian), procura o Item pelo hash; se não achar, o toast é "A lista mudou" e a mensagem é refeita com a lista atual. Se a lista do botão já está concluída ou não existe mais, o toast é "Essa lista já foi concluída" (ou "Essa lista não existe mais") e nada muda.
- **Concluir:** `/compras /feito` muda a lista ativa para `status: concluida` com `concluida_em` e refaz o Painel. Sem pendentes, responde "✅ Lista da Semana concluída (5 comprados)". Com pendentes, responde "✅ Lista da Semana concluída. Ficaram 3 pendentes: azeite, sal, café. Passo para a próxima lista da Semana?" com os botões `Passar` (`cmp:p:<lista>`) e `Deixar` (`cmp:d:<lista>`). A lista é concluída na hora; a pergunta só decide o destino dos pendentes e, sem resposta, eles ficam na lista concluída. `Passar` acrescenta os pendentes à lista ativa do tipo no momento do toque (criando-a se não houver), com as regras da adição, e edita a mensagem para "… 3 pendentes passaram para a lista da Semana"; os Itens continuam `- [ ]` na lista concluída, como registro. `Deixar` edita para "… os pendentes ficaram na lista concluída". Os dois tiram os botões; um toque repetido num botão velho não acrescenta de novo (a regra de duplicata cobre). Sem lista ativa, `/feito` responde "Não há lista da Semana ativa" e nada muda. Ao concluir, o arquivo ganha ` ✅` no fim do nome (ver "Arquivo da lista"); o renome é de melhor esforço, e se falhar a lista fica concluída com o nome antigo (a busca é pelo frontmatter), com aviso no log. O nome sem o check fica livre, então a próxima lista do mesmo dia nasce sem ` (2)`. O Histórico do Painel linka o nome com o check.
- **Painel de Compras:** `Compras/Painel de Compras.md`, refeito do zero pelo Marvim depois de toda operação que grava em `Compras/` (o que o usuário escrever nele se perde). Formato:
  ```
  ## Ativas

  - Semana: [[Compras/Compras da Semana 2026-10-12|Compras da Semana 2026-10-12]]
  - Mês: nenhuma ativa

  ## Histórico

  - [[Compras/Compras da Semana 2026-10-05|Compras da Semana 2026-10-05]] (concluída em 12/10/2026)
  ```
  O histórico vai do `concluida_em` mais recente para o mais antigo. Uma falha ao refazer o Painel vai para o log e não falha a operação (o Painel é derivado dos arquivos e se corrige na próxima).
- **Concorrência:** os updates do Telegram são processados um de cada vez pelo worker e nenhum outro processo do Marvim mexe em `Compras/`; não há lock. Uma edição feita no Obsidian entre a leitura e a troca do arquivo se perde (janela de milissegundos, como nos Lembretes e Álbuns).
- **Descoberta:** `MenuDeComandosWorker` registra `compras` ("Anotar ou ver a lista de compras") e `feito` ("Concluir a lista de compras da semana"), além de `lembrete`. O `/start` passa a citar `/compras` e `/feito`.
- **Fora do escopo:** editar ou apagar Item pelo Telegram, quantidade como campo separado, categorias de corredor, lista compartilhada com outra pessoa, lembrete de fazer compras, outros tipos de lista além de Semana e Mês, comandos insensíveis a maiúsculas no nome (`/Compras`).

## Testing Decisions

- **O que é um bom teste:** comportamento externo do handler: dado um `Update` (mensagem ou callback), qual `Resposta` volta e quais arquivos aparecem em `Compras/`, com qual conteúdo exato.
- **Seam principal, o handler:** com Vault temporário real e `FakeTimeProvider`, como nos Lembretes. Cobertura esperada: primeira adição cria a lista e o Painel (frontmatter e corpo exatos); adição acumulada na mesma lista; vírgula e quebra de linha; marcadores colados; duplicata pendente, marcada (volta) e repetida na mesma mensagem, com acentos e maiúsculas; `/mes` e `/mês`; combinações inválidas; ver as duas listas (texto, botões, ordem, sem lista ativa, mais de 99 Itens); marcar e desmarcar pelo botão; Item mudado no Obsidian (achado pelo hash e não achado); botão de lista concluída; concluir sem e com pendentes; `Passar` com lista ativa, sem lista ativa e tocado duas vezes; `Deixar`; `/feito` sozinho e sem lista ativa; nova adição depois de concluir cria lista nova com o nome do dia livre (sem ` (2)`), e a concluída fica com ` ✅` no nome, inclusive com colisão; duas listas ativas do mesmo tipo; arquivo editado à mão (linhas de texto preservadas, CRLF); Painel com histórico ordenado; falha de gravação respondendo "❌ Erro ao salvar lista".
- **Fora dos testes automatizados:** a edição da mensagem e o toast reais (dependem do worker), o menu de comandos e a aparência no Obsidian. Validados à mão no celular: anotar, ver, marcar no "mercado", concluir com pendentes, e abrir o Painel no Obsidian.
- **Prior art:** `TelegramUpdateHandlerTests.Lembretes.cs` e `TelegramUpdateHandlerTests.Callbacks.cs` (Vault temporário, `FakeTimeProvider`, `Update`s e callbacks montados à mão).

## Further Notes

- "Semana" e "Mês" são o ritmo da compra (reposição e compra grande), não datas do calendário: uma lista termina quando o usuário diz que fez a compra, não na segunda-feira nem no dia 1.
- Vocabulário conforme `GLOSSARY.md`: **Vault**, **Nota**, **Hub**, **Hashtag**, **Lista de Compras**, **Item**, **Painel de Compras**.
