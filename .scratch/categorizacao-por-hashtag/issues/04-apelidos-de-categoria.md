# 04: Apelidos de Categoria

**What to build:** O usuário define Apelidos numa nota do próprio Vault (`_apelidos.md` na pasta `Hubs`), com uma linha `chave = Nome` por Apelido, para que o Hub de uma Categoria tenha o nome que ele quer (`financas = Finanças`). A nota pode ser editada pelo celular e vale na mensagem seguinte, sem reiniciar o bot. Ver `../spec.md`, "Apelidos".

**Blocked by:** 02

**Status:** ready-for-agent

- [ ] A nota de Apelidos é lida a cada mensagem com Categoria
- [ ] O lado esquerdo de cada linha é normalizado como a chave da Categoria (minúsculas, sem acento), então `Finanças = Finanças` e `financas = Finanças` são equivalentes
- [ ] Quando há Apelido, o nome do Hub vem dele: no Wikilink de `categorias`, na resposta do Telegram e, se a ticket 03 já estiver feita, no Hub criado
- [ ] Sem a nota, todo Hub usa a regra da primeira letra maiúscula, sem erro
- [ ] Linhas sem `=`, com algum lado vazio ou com nome contendo caracteres proibidos em nome de arquivo são ignoradas
- [ ] O Marvim nunca escreve na nota de Apelidos
- [ ] Testes do handler: com Apelido, sem a nota, com linha inválida e com Apelido editado entre duas mensagens
