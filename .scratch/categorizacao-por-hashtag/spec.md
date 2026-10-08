# Spec: Categorização de Notas por hashtag

Status: ready-for-agent

## Problem Statement

Hoje toda Nota capturada pelo Marvim cai na Inbox sem nenhuma indicação de assunto. Para ver no Obsidian tudo o que já mandei sobre finanças, trabalho ou família, preciso abrir Nota por Nota e organizar à mão. Quero indicar o assunto já na hora de mandar a mensagem pelo celular, do jeito mais natural possível, e que o Vault já conecte a Nota ao assunto: pelo painel de tags e por uma nota Hub que reúne tudo daquele assunto no grafo e nos backlinks.

## Solution

Ao mandar uma mensagem com hashtags (`#financas`, `#trabalho`, `#familia`…), cada hashtag vira uma Categoria da Nota. A Nota recebe no frontmatter a tag de cada Categoria e um Wikilink para o Hub correspondente (por exemplo `[[Finanças]]`). O corpo continua exatamente como digitei. Se o Hub ainda não existir no Vault, o Marvim cria uma nota Hub mínima, que depois passa a ser minha. Posso definir Apelidos, numa nota do próprio Vault, para que `#financas` aponte para o Hub `Finanças`, com acento e maiúscula. A confirmação no Telegram mostra as Categorias e avisa quando um Hub novo foi criado, para eu pegar erros de digitação na hora.

## User Stories

1. Como usuário, quero marcar uma Nota com uma hashtag ao escrever a mensagem, para indicar o assunto sem passos extras.
2. Como usuário, quero usar qualquer hashtag como Categoria, sem cadastro prévio, para criar assuntos novos na hora em que precisar.
3. Como usuário, quero usar várias hashtags na mesma mensagem, para que uma Nota pertença a mais de uma Categoria.
4. Como usuário, quero que a hashtag funcione em qualquer posição do texto (começo, meio ou fim), para escrever do jeito que for mais natural.
5. Como usuário, quero que cada Categoria apareça como tag no frontmatter da Nota, para filtrar as Notas pelo painel de tags do Obsidian.
6. Como usuário, quero que a tag fique em minúsculas e sem acento, para que `#Finanças` e `#financas` não virem duas tags diferentes.
7. Como usuário, quero que cada Categoria apareça como Wikilink para o seu Hub numa propriedade do frontmatter, para ver no grafo e nos backlinks do Hub tudo daquele assunto.
8. Como usuário, quero que o corpo da Nota continue exatamente como digitei, com as hashtags, para que nada que eu não escrevi apareça no texto.
9. Como usuário, quero que as hashtags não entrem nas três palavras do título, para que o nome do arquivo descreva o conteúdo, e não o assunto.
10. Como usuário, quero que uma mensagem só com hashtags vire uma Nota sem título, mas com as Categorias, para não precisar de um caso especial.
11. Como usuário, quero que `C#`, `site.com/#ancora` e `#123` não sejam tratados como hashtags, para não criar Categorias por engano.
12. Como usuário, quero que a hashtag siga as mesmas regras de tag do Obsidian, para que o que o Marvim reconhece bata com o que o Obsidian mostra no corpo.
13. Como usuário, quero que `#trabalho/projeto` vire só a Categoria Trabalho, para que um nome de Hub nunca contenha `/`.
14. Como usuário, quero que `#financas`, `#Finanças` e `#FINANCAS` sejam a mesma Categoria, para não dividir um assunto por causa de maiúsculas ou acentos.
15. Como usuário, quero que uma hashtag repetida na mesma mensagem gere uma Categoria só, na ordem em que aparece primeiro, para que o frontmatter fique limpo.
16. Como usuário, quero que uma Nota sem hashtags não tenha os campos de tags e Categorias no frontmatter, para que Notas simples continuem simples.
17. Como usuário, quero que o Hub de uma Categoria nova seja criado automaticamente, para ver a Categoria no grafo desde a primeira Nota.
18. Como usuário, quero que os Hubs fiquem numa pasta própria do Vault, para que não se misturem com as Notas da Inbox.
19. Como usuário, quero que o Hub criado tenha só o título e a tag `hub`, para que eu o complete do meu jeito.
20. Como usuário, quero que o Marvim nunca altere nem sobrescreva um Hub depois de criado, para que o que eu escrever no Hub seja só meu.
21. Como usuário, quero que o Marvim não crie um Hub se já existir uma nota com esse nome em qualquer lugar do Vault, para que o Wikilink nunca fique ambíguo e eu possa criar meus Hubs onde quiser.
22. Como usuário, quero que essa verificação de nome não diferencie maiúsculas, para que `finanças.md` e `Finanças.md` contem como o mesmo Hub.
23. Como usuário, quero que uma falha ao criar o Hub não impeça a gravação da Nota, para que a captura nunca se perca por causa do Hub.
24. Como usuário, quero definir Apelidos (por exemplo `financas = Finanças`) numa nota do Vault, para que o Hub tenha o nome bonito, com acento e maiúscula.
25. Como usuário, quero editar os Apelidos pelo celular, no Obsidian, sem reiniciar o bot, para corrigir um nome na hora em que noto o problema.
26. Como usuário, quero que o Apelido valha para qualquer variação da hashtag (`#financas`, `#Finanças`), para que todas levem ao mesmo Hub.
27. Como usuário, quero que uma hashtag sem Apelido vire um Hub com a primeira letra maiúscula e o resto como digitei (`#viagem` → Viagem), para não precisar cadastrar toda Categoria.
28. Como usuário, quero que o bot funcione normalmente sem a nota de Apelidos, para que os Apelidos sejam opcionais.
29. Como usuário, quero que linhas inválidas na nota de Apelidos sejam ignoradas, para que um erro de digitação ali não derrube a captura.
30. Como usuário, quero que o Marvim nunca escreva na nota de Apelidos, para que ela seja só minha.
31. Como usuário, quero que a nota de Apelidos nunca seja tomada por um Hub, para que ela não interfira na busca de Hubs existentes.
32. Como usuário, quero que a confirmação no Telegram mostre as Categorias da Nota (`✅ Nota criada · Finanças, Trabalho`), para conferir que a classificação saiu certa.
33. Como usuário, quero que a confirmação avise quando um Hub foi criado (`· novo Hub: Finacas`), para perceber um erro de digitação na hora.
34. Como usuário, quero que uma Nota sem Categorias continue respondendo só `✅ Nota criada`, para que nada mude no uso simples.
35. Como usuário, quero que a detecção de Nota duplicada continue funcionando com os campos novos do frontmatter, para que uma reentrega não gere uma Nota repetida.
36. Como usuário, quero que as Notas que já estão na Inbox não sejam alteradas, para que a mudança valha só daqui para frente.
37. Como usuário, quero que o Hub use o nome do Apelido mesmo quando a Categoria aparece na resposta do Telegram, para que a resposta mostre o mesmo nome que vou ver no Obsidian.

## Implementation Decisions

- **Reorganização primeiro, sem mudança de comportamento.** O handler de atualização já concentra autorização, comandos, título, nome de arquivo, conteúdo, duplicata, tentativas e gravação. Antes da feature, extrair para módulos próprios:
  - a **montagem da Nota**: título, nome do arquivo e conteúdo com frontmatter;
  - o **armazenamento na Inbox**: detecção de duplicata, tentativas, gravação sem sobrescrever e limpeza de arquivo parcial.

  O handler fica com autorização, filtragem e comandos. Os testes existentes do handler garantem que o comportamento não muda.
- **Reconhecimento de hashtags:** um `#` no início de uma palavra (início do texto ou depois de espaço em branco), seguido de letras (inclusive acentuadas), números, `_` ou `-`. A hashtag termina no primeiro caractere fora desse conjunto, inclusive `/`. Uma hashtag precisa ter ao menos uma letra: `#123`, `#1_2`, `#_` e `#-` não contam (assim nunca nasce um Hub chamado `_`). As Categorias seguem a ordem da primeira aparição, sem repetição.
- **Identidade de uma Categoria:** a chave é a hashtag sem o `#`, em minúsculas e sem acentos. Essa chave é o valor da tag no frontmatter e a chave de busca nos Apelidos.
- **Nome do Hub:** o Apelido da chave, se existir. Senão, a hashtag como foi digitada (a primeira ocorrência), com a primeira letra em maiúscula.
- **Apelidos:** lidos de uma nota fixa dentro da pasta de Hubs do Vault, a cada mensagem com Categoria, para que uma edição pelo celular valha sem reiniciar. Cada linha `chave = Nome` define um Apelido. O lado esquerdo é normalizado como a chave (minúsculas, sem acento). Linhas sem `=`, com algum lado vazio, ou cujo nome contenha caracteres proibidos em nome de arquivo são ignoradas. A falta da nota equivale a nenhum Apelido. O Marvim nunca escreve nessa nota.
- **Frontmatter da Nota:** a ordem dos campos passa a ser `created`, `source`, `telegram_message_id`, `tags` e `categorias`. Os dois últimos aparecem só quando há Categoria. `tags` é uma lista YAML das chaves. `categorias` é uma lista YAML de Wikilinks entre aspas (`"[[Finanças]]"`). O corpo continua sendo o texto da mensagem sem alteração.
- **Título:** as palavras que são hashtags são puladas na escolha das três palavras. O resto da regra de título (sanitização, 60 caracteres, título vazio) não muda.
- **Detecção de duplicata:** passa a procurar a linha do `telegram_message_id` em todo o bloco de frontmatter, do `---` inicial até o `---` final, em vez de um número fixo de linhas.
- **Criação do Hub:**
  - Depois de gravar a Nota, para cada Categoria o Marvim procura em todo o Vault um arquivo `.md` com o nome do Hub, sem diferenciar maiúsculas. A busca ignora a nota de Apelidos e a pasta de configuração do Obsidian.
  - Se não encontrar, cria o Hub na pasta de Hubs com frontmatter `tags: [hub]` e um título de nível 1 com o nome do Hub. A pasta é criada se não existir.
  - Um Hub existente nunca é aberto para escrita.
  - Falhas na busca ou na criação do Hub vão para o log e não mudam o resultado da Nota.
- **Ordem entre Nota e Hub:** a Nota é gravada primeiro, com as tentativas e a detecção de duplicata que já existem. Os Hubs são verificados depois, só se a Nota foi gravada. Numa duplicata, a verificação dos Hubs também roda, sem efeito se eles já existirem.
- **Resposta no Telegram:**
  - Sem Categoria: `✅ Nota criada`.
  - Com Categoria: `✅ Nota criada · ` seguido dos nomes dos Hubs separados por `, `.
  - Quando um ou mais Hubs foram criados nessa mensagem: acrescenta ` · novo Hub: ` com os nomes criados separados por `, `.
  - A resposta de erro de gravação não muda.
- **Pasta de Hubs:** `Hubs` na raiz do Vault. A nota de Apelidos é `_apelidos.md` dentro dela.

## Testing Decisions

- **O que é um bom teste aqui:** testa só o comportamento externo, ou seja, dado um `Update` e um estado inicial do Vault (Hubs e Apelidos já existentes), qual resposta volta e quais arquivos existem no Vault, com qual conteúdo. Nenhum teste chama módulos internos, como o reconhecimento de hashtags ou a montagem da Nota, diretamente.
- **Seam única:** o handler de atualização, com um Vault temporário real em disco, igual aos testes atuais. Não é criada nenhuma seam nova; a reorganização preparatória é coberta pelos testes existentes.
- **Cobertura esperada:**
  - **Hashtags:** uma, várias, repetidas, em várias posições, com maiúsculas e acentos, e casos que não são hashtag (`C#`, URL com `#`, `#123`).
  - **Tags aninhadas:** `#a/b`.
  - **Frontmatter:** o conteúdo exato com e sem Categorias.
  - **Corpo:** sem alteração.
  - **Título:** sem hashtags, e mensagem só com hashtags.
  - **Hubs:** criação, Hub já existente na pasta de Hubs, nota de mesmo nome em outra pasta (com outra capitalização), e Hub existente nunca alterado.
  - **Apelidos:** com Apelido, sem a nota, com linha inválida, e Apelido editado entre duas mensagens.
  - **Resposta:** com e sem "novo Hub".
  - **Duplicata:** com os campos novos.
  - **Falha ao criar o Hub:** provocada de forma realista, por exemplo um arquivo ocupando o lugar da pasta de Hubs. A Nota é gravada e a resposta continua de sucesso.
- **Prior art:** os testes do handler da feature de Captura de Notas, com Vault temporário real, `Update`s montados à mão e falhas provocadas no disco sem mocks.

## Out of Scope

- Categorias aninhadas (Hub de Hub) e o uso de `/` para hierarquia.
- Reprocessar as Notas que já estão na Inbox.
- Remover as hashtags do corpo da Nota.
- Escrever qualquer coisa no conteúdo de um Hub depois de criado, por exemplo listas de Notas.
- Detectar ou corrigir automaticamente hashtags com erro de digitação.
- Renomear Hubs ou acompanhar renomeações feitas no Obsidian. O usuário resolve isso com um Apelido.
- Qualquer uso de LLM para sugerir Categorias.

## Further Notes

- Vocabulário conforme `GLOSSARY.md`: **Nota**, **Inbox**, **Vault**, **Categoria**, **Hub**, **Apelido**.
- Esta feature revoga duas decisões do spec de Captura de Notas: a ausência de tags no frontmatter, e o frontmatter com exatamente três campos.
- O Marvim deixa de escrever só na Inbox: passa a criar arquivos novos na pasta de Hubs e a ler a nota de Apelidos. Ele continua sem alterar nenhum arquivo que não criou.
- Não há ADRs: as decisões são fáceis de desfazer (Hubs e Apelidos são arquivos comuns que o usuário pode apagar).
- Com a lista aberta, um erro de digitação cria um Hub real. O aviso de "novo Hub" na resposta é a defesa escolhida.
