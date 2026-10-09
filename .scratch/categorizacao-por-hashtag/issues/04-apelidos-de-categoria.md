# 04: Apelidos de Categoria

**What to build:** O usuário define Apelidos numa nota do próprio Vault (`_apelidos.md` na pasta `Hubs`), com uma linha `chave = Nome` por Apelido, para que o Hub de uma Categoria tenha o nome que ele quer (`financas = Finanças`). A nota pode ser editada pelo celular e vale na mensagem seguinte, sem reiniciar o bot. Ver `../spec.md`, "Apelidos".

**Blocked by:** 02

**Status:** ready-for-agent

- [x] A nota de Apelidos é lida a cada mensagem com Categoria
- [x] O lado esquerdo de cada linha é normalizado como a chave da Categoria (minúsculas, sem acento), então `Finanças = Finanças` e `financas = Finanças` são equivalentes
- [x] Quando há Apelido, o nome do Hub vem dele: no Wikilink de `categorias`, na resposta do Telegram e, se a ticket 03 já estiver feita, no Hub criado
- [x] Sem a nota, todo Hub usa a regra da primeira letra maiúscula, sem erro
- [x] Linhas sem `=`, com algum lado vazio ou com nome contendo caracteres proibidos em nome de arquivo são ignoradas
- [x] O Marvim nunca escreve na nota de Apelidos
- [x] Testes do handler: com Apelido, sem a nota, com linha inválida e com Apelido editado entre duas mensagens

## Comments

Concluída: 143 testes passam (27 novos). Com esta ticket as quatro da categorização estão feitas. Decisões e pontos que as revisões levantaram:
- **Onde o Apelido vale:** no Wikilink de `categorias`, na resposta do Telegram e no nome e título do Hub criado. A tag em `tags` continua sendo a chave (minúsculas, sem acento), nunca o Apelido.
- **Formato da nota:** cada linha é dividida no **primeiro** `=`. A chave vale com ou sem `#` (`#financas = Finanças` funciona, já que é assim que se digita a hashtag), sem diferenciar maiúsculas nem acentos. Se a mesma chave aparece duas vezes, **vale a última linha**. Linhas sem `=`, com chave vazia ou com nome inválido são ignoradas, e as vizinhas continuam valendo (um título `# Apelidos` ou um `---` na nota não atrapalham).
- **Nome inválido:** vazio, com `\ / : * ? " < > | # ^ [ ]` ou caractere de controle, terminando em ponto, ou igual a `_apelidos` (que se confundiria com a própria nota).
- **Categorias com o mesmo Apelido** (`financas = Finanças` e `dinheiro = Finanças`): o Hub aparece uma vez só no Wikilink, na resposta e na criação. As duas tags continuam em `tags`. O spec não pedia isso; sem a deduplicação o link e a resposta repetiriam o nome.
- **Sem a nota:** nenhum erro, todo Hub usa o nome da hashtag. **Nota ilegível** (por exemplo uma pasta no lugar do arquivo): um aviso no log a cada mensagem com Categoria, a Nota é gravada e os Hubs usam o nome da hashtag.
- **Releitura:** a nota é lida a cada mensagem que tem Categoria, e não é lida em mensagens sem hashtag nem em comandos. Uma edição pelo Obsidian vale na mensagem seguinte, sem reiniciar o bot.
- **Quem muda com um Apelido novo:** só Notas novas. Notas e Hubs que já existem não são tocados. Um Hub que já nasceu como `Financas.md` não é renomeado quando você define `financas = Finanças`: nasce um `Finanças.md` novo, e o antigo é seu para apagar ou mover.
- **Reentrega:** se uma mensagem é reentregue depois de você editar os Apelidos, a Nota gravada mantém o link antigo, mas a resposta e a verificação do Hub usam o nome novo.
- **Glossário:** o código usa **Apelido** (`ApelidoStore`, `ApelidosFileName`), e não `alias`, que o glossário manda evitar.
- **Nomes reservados do Windows** (`CON`, `NUL`…): aceitos como Apelido; no Windows 11 viram arquivos normais.
- **Não feito:** marcadores de lista (`- financas = X`) não são tolerados, e a linha é ignorada em silêncio. Nomes muito longos não têm limite.
