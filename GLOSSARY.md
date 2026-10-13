# Marvim

Assistente pessoal que captura o que o usuário manda pelo Telegram e grava no vault do Obsidian.

## Language

**Vault**:
O vault do Obsidian do usuário, onde as notas capturadas são gravadas. É uma pasta separada deste repositório.
_Avoid_: repositório, pasta de notas

**Inbox**:
A pasta `inbox/` dentro do Vault, onde ficam as notas recém-capturadas que ainda não foram organizadas.
_Avoid_: caixa de entrada, entrada, pendentes

**Nota**:
Um arquivo Markdown na Inbox criado a partir de exatamente uma mensagem do usuário no Telegram: um texto, ou uma imagem com ou sem legenda. Um álbum de imagens enviado de uma vez também vira uma Nota só.
_Avoid_: captura, entrada, registro, item

**Álbum**:
Várias imagens enviadas de uma vez no Telegram. Viram uma Nota só, com um Anexo por imagem.
_Avoid_: galeria, grupo de mídia, lote

**Anexo**:
Uma imagem enviada ao Marvim, guardada em `Anexos/` no Vault e mostrada dentro da Nota ou da Lista de Compras que a recebeu.
_Avoid_: mídia, attachment, arquivo, asset

**Categoria**:
O assunto ao qual uma Nota pertence (por exemplo Finanças, Trabalho, Família). Uma Nota pode ter várias Categorias ou nenhuma, e qualquer assunto novo pode virar Categoria.
_Avoid_: tag, assunto, rótulo, label

**Hashtag**:
A marcação `#assunto` escrita numa mensagem para indicar uma Categoria da Nota. É só a sintaxe de entrada; o conceito é a Categoria.
_Avoid_: tag, etiqueta

**Hub**:
A nota do Vault que representa uma Categoria e reúne, pelos links, todas as Notas daquela Categoria.
_Avoid_: índice, MOC, nota-mãe, nota de categoria

**Apelido**:
O nome definido pelo usuário para o Hub de uma Categoria quando o nome digitado não serve (por exemplo `financas` → Finanças).
_Avoid_: alias, mapeamento, sinônimo

**Lembrete**:
Um aviso que o Marvim envia no Telegram num horário escolhido pelo usuário, criado pelo comando `/lembrete`. Fica como nota na pasta `Lembretes/` do Vault, não é uma Nota e não tem Categorias. Passa pelos estados `aguardando_horario` (criado, sem horário escolhido), `pendente` (com horário, ainda não enviado), `enviado`, `cancelado` e `falhou` (o Telegram recusou o envio de vez).
_Avoid_: alarme, agendamento, tarefa, notificação

**Lista de Compras**:
Um checklist de coisas a comprar, mantido pelo Marvim na pasta `Compras/` do Vault. Tem um tipo, **da Semana** (reposição) ou **do Mês** (compra grande), e há no máximo uma ativa de cada tipo. É acumulativa: recebe Itens aos poucos enquanto está ativa, até o usuário dizer que fez a compra; aí fica **concluída**, e a próxima adição daquele tipo abre outra. Na conclusão, o usuário escolhe se os Itens pendentes passam para a próxima. Não é uma Nota e não tem Categorias.
_Avoid_: lista, carrinho, rancho

**Item**:
Uma linha de uma Lista de Compras: algo a comprar, pendente ou marcado como comprado. Não é sinônimo de Nota.
_Avoid_: produto, linha, entrada

**Recibo**:
A foto de um cupom fiscal enviada com `/recibo`, guardada como Anexo e conciliada com uma Lista de Compras ativa. Não é uma Nota.
_Avoid_: cupom, nota fiscal, talão, comprovante

**Conciliação**:
Casar as linhas de um Recibo com os Itens pendentes de uma Lista de Compras: os casados ficam marcados com o valor pago, os que não estavam na lista entram como Itens extras já marcados, e o que sobrou fica pendente.
_Avoid_: reconciliação, matching, baixa

**Confirmação**:
Uma ação que o Marvim propõe e só grava depois do toque em Confirmar (a Conciliação de um Recibo, o que foi entendido de um áudio). Fica só na memória do bot e expira com um reinício ou depois de 24 h.
_Avoid_: rascunho, pendência, prévia

**Painel de Compras**:
A nota fixa que o Marvim mantém em `Compras/` com os links para as Listas de Compras ativas e o histórico das concluídas. Não é um Hub: não representa uma Categoria.
_Avoid_: Hub de compras, índice, central
