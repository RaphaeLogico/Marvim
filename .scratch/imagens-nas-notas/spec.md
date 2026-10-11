# Spec: Imagens nas Notas

Status: ready-for-agent

## Problem Statement

Muita coisa que quero guardar é uma foto: um recibo, um quadro branco, a etiqueta de um produto, um print. Hoje o Marvim recusa qualquer imagem ("Por enquanto só aceito texto"), então ou eu descrevo a foto em texto ou ela fica perdida na galeria do celular. Quero mandar a imagem ao bot, com ou sem legenda, e abrir a Nota no Obsidian com a imagem lá dentro.

## Solution

O bot passa a aceitar imagens: foto comprimida ou imagem enviada como arquivo. Cada mensagem com imagem vira uma Nota na Inbox, como um texto; a imagem é baixada do Telegram e guardada como **Anexo** na pasta `Anexos/` do Vault, e a Nota a mostra com `![[Anexos/…]]`. A legenda faz o papel do texto: vira o corpo, dá o título e as Hashtags viram Categorias. Uma imagem sem legenda gera uma Nota chamada "Imagem". Um álbum (várias fotos enviadas de uma vez) vira uma Nota só, com todas as imagens. Outros tipos (vídeo, áudio, voz, sticker, PDF…) continuam recusados.

## User Stories

1. Como usuário, quero mandar uma foto ao bot e ter uma Nota na Inbox com a foto dentro, para guardar o que fotografei sem abrir o Obsidian.
2. Como usuário, quero abrir a Nota no Obsidian e ver a imagem no meio dela, em leitura e em edição, sem precisar ir a outra pasta.
3. Como usuário, quero que a legenda da foto seja o texto da Nota, exatamente como digitei.
4. Como usuário, quero que as três primeiras palavras da legenda deem o título da Nota, como num texto.
5. Como usuário, quero que as Hashtags da legenda virem Categorias (com Hub e Apelidos), como num texto.
6. Como usuário, quero que uma foto sem legenda vire uma Nota chamada "Imagem", para que eu a reconheça na lista da Inbox.
7. Como usuário, quero mandar uma imagem "como arquivo" e ter a qualidade original guardada, com a extensão dela (`.png`, `.webp`…).
8. Como usuário, quero que as imagens fiquem numa pasta própria (`Anexos/`), para não bagunçar a raiz do Vault nem a Inbox.
9. Como usuário, quero que o Anexo tenha o mesmo nome da Nota, para eu ligar um ao outro só de olhar.
10. Como usuário, quero poder mover a Nota para outra pasta sem a imagem sumir dela.
11. Como usuário, quero mandar várias fotos de uma vez (álbum) e ter uma Nota só, com todas elas, na ordem em que chegaram.
12. Como usuário, quero receber um único "✅ Nota criada" por álbum, e não um por foto.
13. Como usuário, quero que a legenda de um álbum entre na Nota mesmo que o Telegram a entregue numa foto que não é a primeira.
14. Como usuário, quero que vídeo, áudio, voz, sticker, PDF e outros arquivos sejam recusados com "Por enquanto só aceito texto e imagens", para eu saber que não foram salvos.
15. Como usuário, quero que uma falha passageira ao baixar a imagem seja tentada de novo antes de desistir.
16. Como usuário, quero receber "❌ Erro ao salvar nota" quando não der para baixar ou gravar, para eu saber que preciso reenviar.
17. Como usuário, quero receber "❌ Imagem grande demais (máximo 20 MB)" quando o Telegram não deixar o bot baixar a imagem.
18. Como usuário, quero que uma falha não deixe uma imagem solta em `Anexos/` sem Nota.
19. Como usuário, quero que uma mensagem com imagem reprocessada depois de uma queda não gere outra Nota nem outro Anexo.

## Implementation Decisions

- **Vocabulário:** **Nota** passa a nascer de um texto, de uma imagem com ou sem legenda, ou de um álbum; **Anexo** é a imagem guardada no Vault e mostrada dentro da Nota (ver `GLOSSARY.md`).
- **O que é imagem:** `Message.Photo` (foto comprimida; usa o maior tamanho, salvo como `.jpg`) e `Message.Document` com `MimeType` `image/*` (imagem enviada como arquivo; a extensão vem do nome do arquivo ou, na falta, do tipo: `image/png` → `.png`, `image/jpeg` → `.jpg`, `image/webp` → `.webp`, `image/gif` → `.gif`, `image/heic` → `.heic`, outro → `.img`). Qualquer outro conteúdo sem texto responde "Por enquanto só aceito texto e imagens" (a resposta de hoje muda de texto).
- **Pasta e nome do Anexo:** `Anexos/` na raiz do Vault, criada na primeira gravação. O nome-base é o mesmo da Nota (`yyyy-MM-dd HHmm - <título>`), com a extensão da imagem; em colisão, o sufixo ` (2)`, ` (3)`… como nas Notas (escolhido de forma independente para a Nota e para o Anexo). Num álbum, cada imagem tem o próprio Anexo, com o mesmo nome-base e sufixos em sequência.
- **Formato da Nota:** frontmatter como hoje (`created`, `source`, `telegram_message_id`, `tags`/`categorias` quando houver Hashtags), mais `telegram_media_group_id` quando a mensagem é de um álbum. O corpo é a legenda (pode ser vazia), uma linha em branco e um `![[Anexos/<arquivo>]]` por imagem, uma por linha, na ordem de chegada. Sem legenda, o corpo é só a lista de imagens. O link usa o caminho a partir da raiz do Vault, para não haver ambiguidade com outro arquivo de mesmo nome.
- **Legenda:** é o texto da mensagem para todos os efeitos: título (três primeiras palavras, sem Hashtags), sanitização, Hashtags → Categorias, Hub, Apelidos. Sem legenda, o título é "Imagem". Uma legenda que começa com `/` não é comando: vira Nota normal.
- **Álbum:** o Telegram entrega uma mensagem por imagem, com o mesmo `media_group_id`. A primeira que chega cria a Nota (com `telegram_media_group_id`) e responde "✅ Nota criada" (mais Categorias e novo Hub, como hoje). As seguintes encontram a Nota pela `telegram_media_group_id` na Inbox, gravam o Anexo, acrescentam a linha `![[…]]` e não respondem. Uma legenda que chega numa imagem posterior é acrescentada ao corpo (antes das imagens) e as Hashtags dela entram nas Categorias (criando Hub se for preciso), mas o nome do arquivo da Nota não muda. Se a Nota do álbum foi tirada da Inbox antes de a próxima imagem chegar, a imagem cria uma Nota nova (caso raro, aceito).
- **Ordem e atomicidade:** baixa a imagem, grava o Anexo, depois grava (ou atualiza) a Nota. Se a Nota falhar, o Anexo recém-gravado é apagado. A atualização da Nota de um álbum é atômica (arquivo temporário + `File.Replace`), como nos Lembretes. Os updates do Telegram já são processados um de cada vez pelo worker; não há concorrência entre as imagens de um álbum.
- **Download:** por uma porta pequena (`IArquivosDoTelegram`, implementada sobre o `ITelegramBotClient`: `GetFile` + download para um `Stream`), para o handler ser testável sem rede. A gravação usa a mesma retentativa da Nota: 3 tentativas para baixar e gravar, com intervalo curto; depois, "❌ Erro ao salvar nota". Uma imagem acima de 20 MB (o `FileSize` informado pelo Telegram, ou a recusa do `GetFile` por tamanho) responde "❌ Imagem grande demais (máximo 20 MB)", sem tentar de novo.
- **Duplicatas:** antes de baixar, o handler procura na Inbox uma Nota com o mesmo `telegram_message_id` (como hoje) ou, num álbum, um Anexo daquela mensagem já listado na Nota; se achar, não baixa nem grava e responde como da primeira vez. Para isso, o Anexo de um álbum é registrado na Nota junto com o id da mensagem (em `telegram_message_ids`, uma lista no frontmatter, só em Notas de álbum).
- **Fora do escopo:** comandos na legenda (incluindo `/lembrete` com foto), interpretação da imagem por LLM ou OCR, redimensionar ou converter imagens, imagens em Lembretes, vídeo, áudio, voz, sticker e documentos que não sejam imagem.

## Testing Decisions

- **O que é um bom teste:** comportamento externo do handler: dado um `Update` com foto, documento ou álbum, qual `Resposta` volta e quais arquivos aparecem na Inbox e em `Anexos/`, com qual conteúdo.
- **Seam principal, o handler:** com Vault temporário real e um `IArquivosDoTelegram` falso, que devolve bytes conhecidos por `file_id`, pode falhar algumas vezes antes de dar certo, falhar sempre ou acusar arquivo grande demais. Cobertura esperada: foto com e sem legenda; legenda com Hashtags (Categorias e Hub); documento `image/png` com e sem nome de arquivo; documento que não é imagem; vídeo, voz e sticker recusados com o texto novo; nome do Anexo igual ao da Nota e colisões; frontmatter e corpo exatos; álbum de 3 fotos (uma Nota, três Anexos, uma resposta); legenda chegando na segunda foto do álbum; falha transitória no download seguida de sucesso; falha permanente sem deixar Anexo; arquivo grande demais; reprocessamento de uma foto e de uma foto de álbum sem baixar de novo.
- **Fora dos testes automatizados:** a implementação real de `IArquivosDoTelegram` (download pelo Telegram) e a visualização no Obsidian. Validados à mão: foto, imagem como arquivo e álbum, no celular, abrindo a Nota no Obsidian.
- **Prior art:** `TelegramUpdateHandlerTests` (Vault temporário, `Update`s montados à mão) e os testes de retentativa do `InboxStore`.

## Further Notes

- A spec da captura (`../captura-de-notas/spec.md`) deixou imagens fora do MVP e citou o Gemini para interpretá-las no futuro; isso continua fora.
- O Vault não tem `attachmentFolderPath` configurado (o Obsidian usaria a raiz); os Anexos do Marvim vão para `Anexos/` independentemente dessa configuração.
- Vocabulário conforme `GLOSSARY.md`: **Vault**, **Inbox**, **Nota**, **Anexo**, **Categoria**, **Hashtag**, **Hub**, **Apelido**.
