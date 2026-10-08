# 02: Categorias no frontmatter

**What to build:** Ao mandar uma mensagem com hashtags, cada hashtag vira uma Categoria da Nota: a Nota ganha `tags` (chaves em minúsculas, sem acento) e `categorias` (Wikilinks para os Hubs) no frontmatter, o título deixa de usar as hashtags e a resposta no Telegram mostra as Categorias. Nesta ticket o nome do Hub segue só a regra da primeira letra maiúscula, sem Apelidos, e nenhum Hub é criado. Ver `../spec.md`.

**Blocked by:** 01

**Status:** ready-for-agent

- [x] Uma hashtag é `#` no início de uma palavra (início do texto ou depois de espaço), seguida de letras (inclusive acentuadas), números, `_` ou `-`; termina no primeiro caractere fora disso, inclusive `/`
- [x] `C#`, `site.com/#ancora` e `#123` não viram Categoria
- [x] Várias hashtags, em qualquer posição, viram várias Categorias, na ordem da primeira aparição e sem repetição
- [x] `#financas`, `#Finanças` e `#FINANCAS` são a mesma Categoria (chave `financas`)
- [x] O nome do Hub é a hashtag como digitada na primeira ocorrência, com a primeira letra maiúscula
- [x] Ordem do frontmatter: `created`, `source`, `telegram_message_id`, `tags`, `categorias`; `tags` é uma lista YAML das chaves e `categorias` uma lista de Wikilinks entre aspas
- [x] Sem Categoria, `tags` e `categorias` não aparecem e o frontmatter fica igual ao de hoje
- [x] O corpo continua sendo a mensagem sem alteração, com as hashtags
- [x] As hashtags são puladas na escolha das 3 palavras do título; uma mensagem só com hashtags gera uma Nota sem título
- [x] A detecção de duplicata procura o `telegram_message_id` em todo o bloco de frontmatter, e não num número fixo de linhas
- [x] A resposta é `✅ Nota criada · Nome1, Nome2` quando há Categoria, e `✅ Nota criada` quando não há
- [x] Testes do handler cobrindo cada caso, inclusive o frontmatter exato com e sem Categorias e a duplicata com os campos novos

## Comments

Concluída: 96 testes passam (24 novos). Decisões que divergem do texto original ou que importam para as próximas tickets:
- **Letra obrigatória:** uma hashtag precisa ter ao menos uma letra (o texto original dizia só "não só de números"). `#1_2`, `#_` e `#-` não contam, para nunca criar um Hub chamado `_`. O spec foi atualizado.
- **Tags entre aspas quando o YAML as leria como outra coisa:** `true`, `null`, `yes`, `no`, `on`, `off`, `y`, `n`, `nan`, `inf`, e qualquer tag que comece por dígito ou `-` (como `1e3` e `0x1f`) saem como `"true"`, `"1e3"` etc. As demais continuam sem aspas, como no exemplo do spec.
- **Duplicata:** `InboxStore` agora lê o frontmatter inteiro (do `---` inicial ao final) em vez das 5 primeiras linhas. Uma Nota cujo frontmatter ganhou propriedades no Obsidian ainda é reconhecida; um arquivo sem `---` na primeira linha nunca é considerado duplicata.
- **Glossário:** entrou o termo **Hashtag** (só a sintaxe `#assunto`; o conceito continua sendo a Categoria), e `hashtag` saiu da lista do que evitar em **Categoria**.

Para a ticket 04 (Apelidos): `Nota.Categorias` guarda só o nome do Hub já resolvido, e o Wikilink `[[Nome]]` do frontmatter é montado na hora de compor. Os Apelidos mapeiam a **chave** da Categoria para o nome do Hub, então a 04 vai precisar que a montagem da Nota receba os Apelidos (ou que a Nota carregue a chave junto do nome) antes de escrever o frontmatter. Não antecipei isso aqui, para não construir sem um teste que o exija.

Outros pontos que a revisão levantou e que ficaram como estão:
- `ß`, `ø`, `ł` e `æ` não se decompõem na normalização, então `#Straße` e `#STRASSE` não são a mesma Categoria. Para português não faz diferença.
- A montagem do frontmatter por concatenação de texto é o ponto mais provável de dor quando a 04 chegar; extrair um escritor de frontmatter é uma opção.
