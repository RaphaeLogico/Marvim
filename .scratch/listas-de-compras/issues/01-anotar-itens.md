# 01: Anotar Itens na lista da Semana e do Mês

**What to build:** `/compras <itens>` acrescenta Itens à Lista de Compras da Semana e `/compras /mes <itens>` à do Mês, criando a lista na primeira adição. A lista é acumulativa e o Painel de Compras é refeito a cada gravação (por enquanto só com as Ativas; o Histórico fica vazio até o ticket 03). Ver `../spec.md`, de "Persistência" até "Adição", e "Painel de Compras".

**Blocked by:** nenhum

**Status:** ready-for-agent

- [x] `/compras arroz, feijão` sem lista ativa cria `Compras/Compras da Semana yyyy-MM-dd.md` (data de Lisboa, pelo `TimeProvider`) com o frontmatter exato da spec (`tipo`, `status`, `criada_em`) e as linhas `- [ ] arroz` e `- [ ] feijão`, em UTF-8 sem BOM, e responde "🛒 Nova lista da Semana: arroz, feijão"
- [x] Uma segunda adição acrescenta ao fim da mesma lista e responde "🛒 Lista da Semana: …"; linhas de texto do usuário e CRLF/LF são preservados
- [x] `/compras /mes …` (e `/mês`, sem diferenciar maiúsculas) faz o mesmo na lista do Mês (`Compras do Mês …`, `tipo: mes`)
- [x] Vírgula e quebra de linha separam Itens; espaços nas pontas e repetidos saem; marcadores colados (`- [ ]`, `- [x]`, `-`, `*`, `•`) saem; Itens vazios são descartados
- [x] Duplicatas (ignorando maiúsculas, acentos e espaços repetidos): igual a pendente não entra ("Já estavam na lista: …"), igual a marcado volta a `- [ ]` ("Voltaram para a lista: …"), repetido na mesma mensagem entra uma vez
- [x] Qual lista está ativa: a de `status: ativa` do tipo; com duas, a de `criada_em` mais recente (aviso no log); frontmatter inválido ignorado (aviso no log); arquivo ilegível faz a operação responder "❌ Erro ao salvar lista"
- [x] Gravação atômica com `Retentativa` (3 tentativas); falha de vez responde "❌ Erro ao salvar lista"
- [x] `Compras/Painel de Compras.md` refeito depois de cada gravação, no formato da spec ("Mês: nenhuma ativa" quando for o caso); falha ao refazer o Painel só vai para o log
- [x] Combinações inválidas (`/compras ,,`, `/compras /xyz`) respondem "Use /compras <itens>, /compras /mes <itens> ou /compras /feito"; `/compras` e `/compras /mes` sem Itens ficam para o ticket 02 (por ora, o mesmo texto de uso)
- [x] O texto não vira Nota, não ganha Categorias e não cria Hub (Hashtag é texto do Item)
- [x] Testes do handler com Vault temporário e `FakeTimeProvider` cobrindo os itens acima, inclusive o conteúdo exato do arquivo e do Painel

## Comments

Concluída: 447 testes passam (59 novos, em `TelegramUpdateHandlerTests.Compras.cs`). Decisões e pontos que a revisão levantou:
- **Peças novas:** `ListaDeComprasStore` (lê `Compras/`, acrescenta, cria a lista, refaz o Painel), `ChecklistDeCompras` (separa o texto em Itens, compara, lê e acrescenta as linhas `- [ ]`), `PainelDeCompras`, `ComprasMensagens` (leitura do comando e textos) e os tipos `TipoDeLista`/`StatusDaLista`. O handler só ganhou o `/compras`.
- **Refatorações pequenas para reaproveitar:** `Retentativa.TryAsync` (o laço de 3 tentativas da Nota, agora compartilhado; o `InboxStore.SaveAsync` o usa), `VaultFiles.ParseFrontmatter` (era privado no `LembreteStore`) e `VaultFiles.SplitLines` (o `NotaDeAlbum` tinha a mesma divisão de linhas). Os laços de retentativa do download da imagem e da atualização do Álbum no handler continuam como estavam: têm outra forma (devolvem o erro ou limpam o Anexo).
- **Arquivo ilegível, um pouco mais permissivo que a spec:** a operação só falha se nenhuma lista ativa do tipo foi achada entre os arquivos legíveis e algum arquivo não pôde ser lido (a lista ativa pode ser justamente ele). Um arquivo ilegível qualquer não derruba a adição quando a lista ativa foi achada, e o Painel só deixa de ser refeito (com aviso). Um arquivo ilegível trava a criação da lista de qualquer tipo, porque o tipo dele não é conhecido.
- **Lista sem `criada_em` válido é ignorada, com aviso**, como `tipo`/`status` inválidos: o desempate entre duas listas ativas e o botão do ticket 02 dependem dela. Uma lista copiada à mão sem `criada_em` faz a adição criar outra.
- **Itens:** aceitam também `[ ] item` e `[x] item` sem o traço; `-item` (sem espaço) fica como está, para não tirar o sinal de `-2 graus`. `1,5 kg` vira dois Itens (a vírgula separa, como a spec manda). O texto do Item nunca entra no Painel, então `[[`, `|` ou `#` num Item não quebram o link.
- **Arquivo:** termina com quebra de linha; se o usuário apagou todos os Itens, a linha em branco depois do frontmatter volta; CRLF, texto solto e propriedades do usuário são preservados. Quando tudo já estava pendente, nada é regravado (nem o Painel).
- **Painel:** nunca é lido como lista (mesmo que o usuário ponha frontmatter de lista nele), é refeito do zero, e o Histórico fica só com o cabeçalho até o ticket 03.
- **Textos que a spec não definia:** a resposta a `/compras /feito` e a `/compras`/`/compras /mes` sem Itens é o texto de uso, até os tickets 02 e 03.
- **Não tratado:** uma edição feita no Obsidian entre a leitura e a troca do arquivo se perde (janela de milissegundos); duas listas ativas do mesmo tipo geram o aviso a cada operação; o Painel novo não é gravado de forma atômica (é derivado e se corrige na próxima operação).
- **Validar à mão no Telegram:** mande `/compras arroz, feijão`, depois `/compras sal` e `/compras /mes sabão em pó`; abra `Compras/` no Obsidian e veja as duas listas e o Painel; marque um Item no Obsidian e mande o mesmo outra vez para ver "Voltaram para a lista".
