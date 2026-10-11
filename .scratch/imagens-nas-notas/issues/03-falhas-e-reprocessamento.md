# 03: Falhas no download e mensagem reprocessada

**What to build:** Uma falha passageira ao baixar a imagem é tentada de novo; uma falha que persiste responde "❌ Erro ao salvar nota" sem deixar Anexo para trás; uma imagem acima de 20 MB responde "❌ Imagem grande demais (máximo 20 MB)"; e uma mensagem com imagem reprocessada depois de uma queda não baixa nem grava de novo. Ver `../spec.md`, "Download", "Ordem e atomicidade" e "Duplicatas".

**Blocked by:** 01

**Status:** ready-for-agent

- [x] Download e gravação do Anexo em até 3 tentativas, com o mesmo intervalo da Nota; depois disso, "❌ Erro ao salvar nota"
- [x] Nenhuma tentativa que falhou deixa arquivo parcial ou órfão em `Anexos/`
- [x] Imagem com `FileSize` acima de 20 MB, ou recusada pelo Telegram por tamanho, responde "❌ Imagem grande demais (máximo 20 MB)" sem tentar de novo e sem gravar nada
- [x] Uma mensagem com imagem cuja Nota já existe na Inbox (mesmo `telegram_message_id`) não chama o download e responde como da primeira vez
- [x] `OperationCanceledException` com o token de desligamento continua passando (o worker não avança o offset)
- [x] Testes do handler com o download falso: falha 2 vezes e depois dá certo; falha sempre (sem Anexo órfão); grande demais (sem chamar o download); reprocessamento (download não chamado, um Anexo só)

## Comments

Concluída: 360 testes passam (13 novos em `TelegramUpdateHandlerTests.ImagensFalhas.cs`). Decisões e pontos que a revisão levantou:
- **Já feito no ticket 01:** a mensagem reprocessada não baixa nem grava de novo (checagem de `InboxStore.Exists` antes de qualquer download) e o Anexo é apagado se a Nota falha ou o bot é desligado. Os testes de reprocessamento de foto e de imagem como arquivo estão nos arquivos do 01 e do 02.
- **Retentativa do download:** até 3 tentativas, com o intervalo da Nota; as duas políticas agora vêm de `Retentativa` (`MaxAttempts`, `DefaultDelay`), que o `InboxStore` também usa. Cada tentativa recria o Anexo do zero: o pedaço de uma tentativa que morreu no meio é apagado e o nome é reaproveitado (sem sufixo ` (2)`). Esgotadas as tentativas, "❌ Erro ao salvar nota" sem Nota nem Anexo. Um timeout do HttpClient (`TaskCanceledException` com o bot ainda ligado) é uma falha como outra qualquer e é tentado de novo.
- **Desligamento:** com o bot sendo desligado, qualquer falha do download (inclusive a última tentativa) vira cancelamento, para o worker não avançar o offset e a mensagem voltar na próxima partida. Estava coberto só na primeira tentativa, onde a espera já lançava o cancelamento por conta própria; o teste agora cobre também a última tentativa, e uma mutação que tira o `ThrowIfCancellationRequested` o derruba.
- **Limite de 20 MB:** o código usa 20 MiB (20 × 1024 × 1024 = 20.971.520 bytes), o que lembro ser o limite do Bot API; não confirmei na fonte. Se o limite real for menor, uma imagem entre 20.000.000 e 20.971.520 bytes passa na checagem prévia, mas o `getFile` a recusa e cai na mesma resposta (tradução do erro abaixo). A mensagem ao usuário diz "20 MB", como a spec. `FileSize` ausente vai direto ao download. A recusa por tamanho é registrada no log como aviso, nos dois caminhos.
- **Frágil de propósito:** `TelegramArquivos` traduz a recusa do `getFile` olhando o texto "too big" de um erro 400 do Telegram. Se o texto mudar, a imagem grande vira 3 tentativas e "Erro ao salvar nota" (nunca uma perda silenciosa). Não há teste dessa tradução (só do fake), de acordo com a spec; validar à mão enviando um arquivo acima de 20 MB como arquivo (anexo → arquivo). Qualquer outro erro 400 (um `file_id` inválido, por exemplo) também é tentado 3 vezes sem necessidade.
- **Não tratado:** se o processo cair no meio do download, o pedaço fica em `Anexos/` com o nome final (não há arquivo temporário + rename); se o `DeleteQuietly` falhar (arquivo preso por antivírus ou Obsidian), a próxima tentativa grava com sufixo ` (2)` e o pedaço fica. A espera entre tentativas não tem teste de cancelamento próprio. Um `DirectoryNotFoundException` (Vault ausente) também é tentado 3 vezes, como na Nota.
