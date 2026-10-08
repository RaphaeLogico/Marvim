# 03: Criação automática do Hub

**What to build:** Quando uma Nota tem uma Categoria cujo Hub ainda não existe em nenhum lugar do Vault, o Marvim cria uma nota Hub mínima na pasta `Hubs` e avisa na resposta. Depois de criado, o Hub é do usuário: o Marvim nunca o altera. Uma falha ao criar o Hub nunca impede a gravação da Nota. Ver `../spec.md`, "Criação do Hub".

**Blocked by:** 02

**Status:** ready-for-agent

- [ ] Depois de gravar a Nota, para cada Categoria, o Marvim procura em todo o Vault um `.md` com o nome do Hub, sem diferenciar maiúsculas
- [ ] A busca ignora a nota de Apelidos (`_apelidos.md` na pasta de Hubs) e a pasta `.obsidian`
- [ ] Se não encontrar, cria o Hub na pasta `Hubs` (criando a pasta se necessário) com frontmatter `tags: [hub]` e um título de nível 1 com o nome do Hub
- [ ] Um Hub ou nota existente com esse nome nunca é aberto para escrita, esteja onde estiver
- [ ] Falhas na busca ou na criação vão para o log; a Nota continua gravada e a resposta continua de sucesso
- [ ] A resposta acrescenta ` · novo Hub: Nome1, Nome2` quando um ou mais Hubs foram criados nessa mensagem
- [ ] Numa duplicata, a verificação dos Hubs também roda e não tem efeito se eles já existirem
- [ ] Testes do handler: Hub criado, Hub já existente em `Hubs`, nota de mesmo nome em outra pasta com outra capitalização, Hub existente intacto, falha realista (arquivo ocupando o lugar da pasta `Hubs`) e resposta com e sem "novo Hub"
