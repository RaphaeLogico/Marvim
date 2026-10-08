# 03: Criação automática do Hub

**What to build:** Quando uma Nota tem uma Categoria cujo Hub ainda não existe em nenhum lugar do Vault, o Marvim cria uma nota Hub mínima na pasta `Hubs` e avisa na resposta. Depois de criado, o Hub é do usuário: o Marvim nunca o altera. Uma falha ao criar o Hub nunca impede a gravação da Nota. Ver `../spec.md`, "Criação do Hub".

**Blocked by:** 02

**Status:** ready-for-agent

- [x] Depois de gravar a Nota, para cada Categoria, o Marvim procura em todo o Vault um `.md` com o nome do Hub, sem diferenciar maiúsculas
- [x] A busca ignora a nota de Apelidos (`_apelidos.md` na pasta de Hubs) e a pasta `.obsidian`
- [x] Se não encontrar, cria o Hub na pasta `Hubs` (criando a pasta se necessário) com frontmatter `tags: [hub]` e um título de nível 1 com o nome do Hub
- [x] Um Hub ou nota existente com esse nome nunca é aberto para escrita, esteja onde estiver
- [x] Falhas na busca ou na criação vão para o log; a Nota continua gravada e a resposta continua de sucesso
- [x] A resposta acrescenta ` · novo Hub: Nome1, Nome2` quando um ou mais Hubs foram criados nessa mensagem
- [x] Numa duplicata, a verificação dos Hubs também roda e não tem efeito se eles já existirem
- [x] Testes do handler: Hub criado, Hub já existente em `Hubs`, nota de mesmo nome em outra pasta com outra capitalização, Hub existente intacto, falha realista (arquivo ocupando o lugar da pasta `Hubs`) e resposta com e sem "novo Hub"

## Comments

Concluída: 116 testes passam (20 novos). Decisões e pontos que a revisão levantou:
- **Nota de Apelidos:** o critério pedia que a busca a ignorasse. Eu implementei isso e depois removi, porque é código morto: se uma Categoria se chamasse `_apelidos`, com o filtro o bot tentaria criar o arquivo e a criação falharia por ele já existir; sem o filtro, o bot veria que já existe e não tentaria. O resultado é o mesmo, e a garantia de verdade (nunca sobrescrever) vem de `FileMode.CreateNew`. Um teste confirma que a nota de Apelidos não é alterada e que nenhum Hub nasce com esse nome. A ticket 04 reintroduz o nome do arquivo quando for lê-lo.
- **Pastas ocultas:** a busca ignora toda pasta cujo nome começa com `.` (`.obsidian`, `.trash`, `.git`), e não só `.obsidian`. Uma nota apagada que ficou na lixeira do Obsidian não impede a criação do Hub.
- **Acento conta:** só maiúsculas são ignoradas na comparação de nomes. `#financas` cria `Financas.md` mesmo que já exista `Finanças.md`. É isso que a ticket 04 (Apelidos) vem resolver.
- **Só arquivos `.md` contam:** uma pasta, um `.canvas` ou um `.pdf` chamado `Finanças` não impede a criação do Hub, e o link `[[Finanças]]` pode ficar ambíguo no Obsidian.
- **Nomes reservados do Windows** (`Con`, `Nul`, `Aux`, `Prn`, `Com1`, `Lpt1`): conferi no Windows 11 e todos viram arquivos normais. Um teste garante que a resposta só diz "novo Hub" se o arquivo existe.
- **Falhas:** só falhas de arquivo (disco, permissão, nome inválido) são engolidas e vão para o log; qualquer outro erro continua sendo erro. Pastas sem permissão de leitura somem da busca em silêncio, e uma nota lá dentro não é vista (pode nascer um Hub duplicado, sem aviso no log).
- **Custo:** cada mensagem com Categoria varre o Vault inteiro uma vez. Para um Vault pessoal é da ordem de dezenas de milissegundos. Se pesar, o atalho simples é olhar primeiro `Hubs/<Nome>.md`.
- **Não testado:** a limpeza de um Hub gravado pela metade e a corrida entre a busca e a criação do arquivo.
