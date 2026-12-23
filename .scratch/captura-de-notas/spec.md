# Spec: Captura de Notas (MVP do Marvim Assistant)

Status: ready-for-agent

## Problem Statement

Tenho ideias, lembretes e pensamentos soltos ao longo do dia, quase sempre longe do computador. Hoje, para que isso chegue ao meu Vault do Obsidian, preciso abrir o Obsidian (ou lembrar mais tarde), e muita coisa se perde no caminho. Quero um jeito de mandar um texto pelo celular, em segundos, e ter a certeza de que ele virou uma Nota na Inbox do meu Vault, sem precisar organizar nada naquele momento.

## Solution

Um bot pessoal no Telegram que roda localmente na mesma máquina do Vault. Mando uma mensagem de texto livre ao bot; ele confere que sou eu, grava a mensagem como uma Nota (arquivo Markdown com frontmatter YAML) na Inbox do Vault e responde "✅ Nota criada". O título da Nota, que fica no nome do arquivo, são as três primeiras palavras da mensagem. O texto é gravado exatamente como foi enviado. Neste MVP não há LLM, tags, imagens, tarefas nem ideias separadas.

## User Stories

1. Como usuário, quero mandar uma mensagem de texto ao bot no Telegram, para que ela vire uma Nota na Inbox do meu Vault sem eu abrir o Obsidian.
2. Como usuário, quero que cada mensagem vire exatamente uma Nota, para que eu tenha um comportamento previsível e simples.
3. Como usuário, quero que o texto da Nota seja exatamente o que eu digitei, para que nada que eu não disse apareça na Nota.
4. Como usuário, quero que o nome do arquivo comece com data e hora (`yyyy-MM-dd HHmm`), para que a Inbox fique em ordem cronológica no Obsidian.
5. Como usuário, quero que o nome do arquivo contenha as três primeiras palavras da mensagem, para que eu reconheça a Nota só de olhar a lista de arquivos.
6. Como usuário, quero que quebras de linha contem como separadores de palavra no título, para que "Comprar\nleite e pão" vire o título "Comprar leite e".
7. Como usuário, quero que uma mensagem com menos de três palavras use as palavras que tiver como título, para que "ok" vire uma Nota com título "ok".
8. Como usuário, quero que caracteres inválidos no Windows ou problemáticos no Obsidian (`\ / : * ? " < > | # ^ [ ]`) sejam removidos do título, para que o arquivo seja sempre gravável e os wikilinks não quebrem.
9. Como usuário, quero que o título tenha no máximo 60 caracteres, para que uma URL como primeira palavra não gere um nome de arquivo enorme.
10. Como usuário, quero que, se o título ficar vazio depois da sanitização, o arquivo se chame só `yyyy-MM-dd HHmm.md`, para que a Nota seja gravada mesmo assim.
11. Como usuário, quero que, se já existir um arquivo com o mesmo nome, o novo receba o sufixo ` (2)`, ` (3)` e assim por diante, para que nenhuma Nota sobrescreva outra.
12. Como usuário, quero que a data e a hora da Nota sejam as do envio da mensagem no Telegram, não as do processamento, para que uma Nota processada atrasada continue com a data certa.
13. Como usuário, quero que data e hora estejam no fuso de Lisboa (`Europe/Lisbon`), com horário de verão, para que batam com o meu relógio.
14. Como usuário, quero que o frontmatter tenha `created` em ISO 8601 com offset, para que eu possa ordenar e consultar as Notas no Obsidian e no Dataview.
15. Como usuário, quero que o frontmatter tenha `source: telegram`, para que eu filtre as Notas por origem quando houver outras fontes.
16. Como usuário, quero que o frontmatter tenha `telegram_message_id`, para que cada Nota possa ser associada à mensagem que a originou.
17. Como usuário, quero receber "✅ Nota criada" depois da gravação, para que eu tenha certeza de que nada se perdeu.
18. Como usuário, quero que o bot ignore em silêncio mensagens de qualquer outro usuário do Telegram, para que estranhos não escrevam no meu Vault e nem descubram que o bot responde.
19. Como usuário, quero que tentativas de acesso de outros usuários fiquem registradas no log, para que eu possa perceber abusos.
20. Como usuário, quero que o bot só aceite mensagens em chat privado, para que adicioná-lo a um grupo não gere Notas.
21. Como usuário, quero que fotos, áudios, stickers, arquivos e mensagens com legenda recebam "Por enquanto só aceito texto", para que eu saiba que aquilo não foi salvo.
22. Como usuário, quero que um texto encaminhado de outra conversa vire uma Nota normalmente, para que eu possa guardar o que recebo de outras pessoas.
23. Como usuário, quero que editar uma mensagem já enviada não altere a Nota nem crie outra, para que a Nota fique estável depois de criada.
24. Como usuário, quero que o `/start` responda "Marvim pronto. Mande um texto para criar uma nota" sem criar Nota, para que abrir o bot pela primeira vez não suje a Inbox.
25. Como usuário, quero que outras mensagens começando com `/` recebam "Comando desconhecido" sem criar Nota, para que comandos digitados por engano não virem Notas.
26. Como usuário, quero que uma mensagem só seja dada como processada depois que a Nota foi gravada, para que uma queda do bot no meio do processamento não perca a mensagem.
27. Como usuário, quero que uma mensagem reprocessada depois de uma queda não gere uma Nota duplicada, para que a Inbox não fique com cópias.
28. Como usuário, quero que o bot tente gravar algumas vezes antes de desistir, para que uma falha passageira do disco não me faça perder a Nota.
29. Como usuário, quero receber "❌ Erro ao salvar nota" quando a gravação falhar de vez, para que eu saiba que preciso reenviar.
30. Como usuário, quero que uma mensagem que não pôde ser gravada não trave as próximas, para que um erro permanente não pare o bot.
31. Como usuário, quero que a pasta `inbox/` seja criada automaticamente se não existir, para que eu não precise prepará-la à mão.
32. Como usuário, quero que o bot não inicie se o caminho do Vault não existir, para que um erro de digitação na configuração não crie um Vault fantasma.
33. Como usuário, quero que o bot não inicie, com uma mensagem clara, se faltar o token do bot ou o meu user_id, para que eu descubra o problema de configuração na hora.
34. Como usuário, quero guardar o token e o user_id com user-secrets, fora do repositório, para que credenciais não sejam commitadas.
35. Como usuário, quero configurar o caminho do Vault no appsettings, para que eu possa trocar de Vault sem mexer no código.
36. Como usuário, quero rodar o bot localmente na mesma máquina do Vault, sem servidor nem webhook, para que o MVP não tenha infraestrutura.
37. Como usuário, quero que as Notas sejam gravadas em UTF-8, para que acentos e emojis apareçam corretamente no Obsidian.
38. Como usuário, quero que URLs no texto fiquem como texto puro, para que o Obsidian as mostre como links sem conversão nenhuma.

## Implementation Decisions

- **Hospedagem:** .NET 10, Generic Host com um `BackgroundService` no projeto existente, que hoje é um console app vazio. Roda localmente e é iniciado manualmente. Virar Windows Service fica para depois.
- **Telegram:** biblioteca `Telegram.Bot` com Long Polling (`getUpdates`). Sem webhook.
- **Módulo central, o handler de atualização (seam principal):** recebe um `Update` do Telegram e devolve a resposta a enviar, ou nenhuma, enquanto grava a Nota como efeito colateral. Resultados possíveis:
  - nenhuma resposta: usuário não autorizado, chat que não é privado, mensagem editada, outros tipos de update;
  - `✅ Nota criada`;
  - `❌ Erro ao salvar nota`;
  - `Por enquanto só aceito texto`;
  - resposta do `/start`;
  - `Comando desconhecido`.

  O handler **nunca lança exceção**: qualquer erro inesperado na gravação vira a resposta de erro, com registro no log.
- **Adaptador de polling (fino):** um loop que busca updates, chama o handler para cada um, envia a resposta pelo cliente do Telegram e só então avança o offset. Como o handler sempre retorna, o offset sempre avança depois do processamento, e um erro permanente não trava as próximas mensagens.
- **Ordem das regras no handler:**
  1. usuário diferente do `AllowedUserId`: ignora e registra no log;
  2. chat que não é privado: ignora;
  3. mensagem editada: ignora;
  4. sem texto (inclusive mídia com legenda): "só aceito texto";
  5. texto começando com `/`: `/start` ou "Comando desconhecido";
  6. qualquer outro texto: cria a Nota.
- **Título:** as 3 primeiras palavras do texto, separando por qualquer espaço em branco (inclusive quebras de linha), unidas por um espaço simples. Depois de sanitizar e aparar os espaços, é cortado em 60 caracteres.
- **Sanitização do título:** remove `\ / : * ? " < > | # ^ [ ]` e caracteres de controle.
- **Nome do arquivo:** `yyyy-MM-dd HHmm - <título>.md`, ou `yyyy-MM-dd HHmm.md` se o título ficar vazio. Em caso de colisão, o sufixo ` (2)`, ` (3)`… entra antes da extensão.
- **Data e hora:** vêm da data da mensagem no Telegram (UTC), convertida para `Europe/Lisbon` (id IANA, suportado pelo .NET no Windows). A mesma hora local é usada no nome do arquivo e no `created`. Como a hora vem do `Update`, não há relógio a injetar.
- **Formato da Nota:** frontmatter YAML com exatamente três campos, nesta ordem, uma linha em branco e depois o texto da mensagem sem alteração (texto puro; as entities de formatação do Telegram são descartadas). Arquivo em UTF-8 sem BOM.
  ```yaml
  ---
  created: 2026-10-08T14:32:05+01:00
  source: telegram
  telegram_message_id: 1234
  ---
  ```
- **Duplicatas:** antes de gravar, o handler procura na Inbox um `.md` cujo frontmatter tenha o mesmo `telegram_message_id`. Se encontrar, não grava de novo e responde `✅ Nota criada`, já que a resposta original pode não ter chegado. A busca cobre só a Inbox; Notas que eu já tirei da Inbox não entram, o que é aceitável porque o reprocessamento só acontece logo depois de uma queda.
- **Retentativa:** a gravação é tentada 3 vezes, com um intervalo curto entre as tentativas. Depois disso, o handler responde `❌ Erro ao salvar nota`.
- **Inbox:** a pasta `inbox/` é criada sob o Vault na primeira gravação, se não existir. A pasta do Vault em si nunca é criada.
- **Configuração:** options tipadas com validação ao iniciar (seam secundária). O app falha na partida, com uma mensagem que diz qual valor está faltando ou inválido, quando:
  - falta o token do bot;
  - o user_id está ausente ou não é um número inteiro;
  - o caminho do Vault não existe.

  O token e o user_id vêm de user-secrets em desenvolvimento; o caminho do Vault vem do `appsettings`. Variáveis de ambiente também funcionam pelo provedor padrão do Host. O `.env.txt` existente fica só como referência; o app não lê esse arquivo.
- **Vault atual:** `C:\caminho\do\Vault`.
- **Log:** o log padrão do Host, no console.

## Testing Decisions

- **O que é um bom teste aqui:** testa só o comportamento externo, ou seja, dado um `Update`, qual resposta volta e quais arquivos aparecem na Inbox, com qual conteúdo. Nada de verificar chamadas internas, nem helpers privados de título ou sanitização isoladamente. Essas regras são exercitadas pelo handler.
- **Seam principal, o handler:** testes de integração com um Vault temporário real em disco, criado e apagado por teste. Não há mock do sistema de arquivos. Os `Update`s são montados à mão com os tipos do `Telegram.Bot`. Cobertura esperada:
  - autorização (outro usuário, grupo);
  - tipos de mensagem (texto, foto, foto com legenda, sticker, encaminhada, editada);
  - comandos (`/start`, outro comando);
  - título (3 palavras, quebra de linha, menos de 3 palavras, só caracteres inválidos, URL longa);
  - colisão de nome;
  - duplicata pelo `telegram_message_id`;
  - frontmatter e corpo exatamente iguais ao esperado;
  - fuso de Lisboa no inverno (`+00:00`) e no verão (`+01:00`);
  - criação automática da Inbox;
  - falha de gravação gerando `❌ Erro ao salvar nota`, provocada de forma realista, por exemplo com um arquivo bloqueado ou um caminho inválido, e sem lançar exceção.
- **Seam secundária, validação de configuração:** testes pequenos que conferem que cada configuração ausente ou inválida impede a partida com uma mensagem identificável, e que uma configuração válida passa.
- **Fora dos testes automatizados:** o loop de Long Polling e o envio pelo cliente do Telegram, que formam o adaptador fino. São validados manualmente rodando o bot contra o Telegram real.
- **Projeto de testes:** um projeto xUnit novo ao lado do projeto principal.
- **Prior art:** nenhum; o repositório ainda não tem testes.

## Out of Scope

- Qualquer uso de LLM, inclusive título inteligente, estruturação de Markdown e sugestão de tags. Quando a LLM voltar, o provedor previsto é o Gemini, provavelmente para interpretar imagens.
- Tags no frontmatter (hashtags digitadas no texto continuam funcionando como tags inline no próprio Obsidian).
- Imagens, áudios, arquivos e legendas de mídia.
- Tarefas, ideias como tipo separado e qualquer outra classificação de Nota.
- Converter a formatação do Telegram (negrito, itálico, links, código) para Markdown.
- Agrupar várias mensagens em uma Nota.
- Atualizar a Nota quando a mensagem é editada.
- Botões de editar ou desfazer no Telegram.
- Webhook, hospedagem remota e execução como Windows Service.
- Suporte a vários usuários.

## Further Notes

- Vocabulário conforme `GLOSSARY.md`: **Vault**, **Inbox**, **Nota**.
- Não há ADRs: nenhuma decisão do MVP foi considerada cara de desfazer.
- Para evitar Nota duplicada, a entrega é "pelo menos uma vez" com detecção de duplicata, sem banco de dados. Se a Inbox crescer muito, a busca linear pelo `telegram_message_id` pode virar gargalo; não é preocupação para o MVP.
