# 01: Anotar Itens na lista da Semana e do Mês

**What to build:** `/compras <itens>` acrescenta Itens à Lista de Compras da Semana e `/compras /mes <itens>` à do Mês, criando a lista na primeira adição. A lista é acumulativa e o Painel de Compras é refeito a cada gravação (por enquanto só com as Ativas; o Histórico fica vazio até o ticket 03). Ver `../spec.md`, de "Persistência" até "Adição", e "Painel de Compras".

**Blocked by:** nenhum

**Status:** ready-for-agent

- [ ] `/compras arroz, feijão` sem lista ativa cria `Compras/Compras da Semana yyyy-MM-dd.md` (data de Lisboa, pelo `TimeProvider`) com o frontmatter exato da spec (`tipo`, `status`, `criada_em`) e as linhas `- [ ] arroz` e `- [ ] feijão`, em UTF-8 sem BOM, e responde "🛒 Nova lista da Semana: arroz, feijão"
- [ ] Uma segunda adição acrescenta ao fim da mesma lista e responde "🛒 Lista da Semana: …"; linhas de texto do usuário e CRLF/LF são preservados
- [ ] `/compras /mes …` (e `/mês`, sem diferenciar maiúsculas) faz o mesmo na lista do Mês (`Compras do Mês …`, `tipo: mes`)
- [ ] Vírgula e quebra de linha separam Itens; espaços nas pontas e repetidos saem; marcadores colados (`- [ ]`, `- [x]`, `-`, `*`, `•`) saem; Itens vazios são descartados
- [ ] Duplicatas (ignorando maiúsculas, acentos e espaços repetidos): igual a pendente não entra ("Já estavam na lista: …"), igual a marcado volta a `- [ ]` ("Voltaram para a lista: …"), repetido na mesma mensagem entra uma vez
- [ ] Qual lista está ativa: a de `status: ativa` do tipo; com duas, a de `criada_em` mais recente (aviso no log); frontmatter inválido ignorado (aviso no log); arquivo ilegível faz a operação responder "❌ Erro ao salvar lista"
- [ ] Gravação atômica com `Retentativa` (3 tentativas); falha de vez responde "❌ Erro ao salvar lista"
- [ ] `Compras/Painel de Compras.md` refeito depois de cada gravação, no formato da spec ("Mês: nenhuma ativa" quando for o caso); falha ao refazer o Painel só vai para o log
- [ ] Combinações inválidas (`/compras ,,`, `/compras /xyz`) respondem "Use /compras <itens>, /compras /mes <itens> ou /compras /feito"; `/compras` e `/compras /mes` sem Itens ficam para o ticket 02 (por ora, o mesmo texto de uso)
- [ ] O texto não vira Nota, não ganha Categorias e não cria Hub (Hashtag é texto do Item)
- [ ] Testes do handler com Vault temporário e `FakeTimeProvider` cobrindo os itens acima, inclusive o conteúdo exato do arquivo e do Painel
