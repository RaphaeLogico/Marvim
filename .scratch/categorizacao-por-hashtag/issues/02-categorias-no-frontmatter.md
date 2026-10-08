# 02: Categorias no frontmatter

**What to build:** Ao mandar uma mensagem com hashtags, cada hashtag vira uma Categoria da Nota: a Nota ganha `tags` (chaves em minúsculas, sem acento) e `categorias` (Wikilinks para os Hubs) no frontmatter, o título deixa de usar as hashtags e a resposta no Telegram mostra as Categorias. Nesta ticket o nome do Hub segue só a regra da primeira letra maiúscula, sem Apelidos, e nenhum Hub é criado. Ver `../spec.md`.

**Blocked by:** 01

**Status:** ready-for-agent

- [ ] Uma hashtag é `#` no início de uma palavra (início do texto ou depois de espaço), seguida de letras (inclusive acentuadas), números, `_` ou `-`; termina no primeiro caractere fora disso, inclusive `/`
- [ ] `C#`, `site.com/#ancora` e `#123` não viram Categoria
- [ ] Várias hashtags, em qualquer posição, viram várias Categorias, na ordem da primeira aparição e sem repetição
- [ ] `#financas`, `#Finanças` e `#FINANCAS` são a mesma Categoria (chave `financas`)
- [ ] O nome do Hub é a hashtag como digitada na primeira ocorrência, com a primeira letra maiúscula
- [ ] Ordem do frontmatter: `created`, `source`, `telegram_message_id`, `tags`, `categorias`; `tags` é uma lista YAML das chaves e `categorias` uma lista de Wikilinks entre aspas
- [ ] Sem Categoria, `tags` e `categorias` não aparecem e o frontmatter fica igual ao de hoje
- [ ] O corpo continua sendo a mensagem sem alteração, com as hashtags
- [ ] As hashtags são puladas na escolha das 3 palavras do título; uma mensagem só com hashtags gera uma Nota sem título
- [ ] A detecção de duplicata procura o `telegram_message_id` em todo o bloco de frontmatter, e não num número fixo de linhas
- [ ] A resposta é `✅ Nota criada · Nome1, Nome2` quando há Categoria, e `✅ Nota criada` quando não há
- [ ] Testes do handler cobrindo cada caso, inclusive o frontmatter exato com e sem Categorias e a duplicata com os campos novos
