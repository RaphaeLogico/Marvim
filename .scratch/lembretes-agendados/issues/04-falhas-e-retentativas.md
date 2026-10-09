# 04: Falhas e retentativas no envio

**What to build:** Diferenciar falhas transitórias de permanentes no envio de um Lembrete. As transitórias são retentadas com backoff exponencial, sem nunca desistir. As permanentes marcam `falhou`. Ver `../spec.md`, "Falhas no envio".

**Blocked by:** 03

**Status:** ready-for-agent

- [x] `IEnvioDeLembrete` devolve `Enviado`, `FalhaTransitoria(retryAfter?)` ou `FalhaPermanente`. A implementação real classifica: rede, timeout, 5xx e 429 são transitórias (429 com o `retry_after`); 403 e 400 são permanentes
- [x] Na falha transitória, o Lembrete fica `pendente`, `tentativas` aumenta e `proxima_tentativa` = agora + 1m, 2m, 4m… com teto de 30m, ou o `retry_after` se for maior
- [x] O tick pula Lembretes com `proxima_tentativa` no futuro
- [x] Na falha permanente, grava `status: falhou` e registra erro no log
- [x] Um envio bem-sucedido depois de falhas grava `enviado`. `tentativas` e `proxima_tentativa` ficam como estavam, como histórico
- [x] Testes do tick com envio falso e `FakeTimeProvider`: sequência 1m → 2m → 4m → … → 30m, `retry_after` maior que o backoff, Lembrete pulado antes da `proxima_tentativa`, falha permanente e sucesso depois de falhas

## Comments

Concluída: 226 testes passam (14 novos, todos no tick). Decisões e pontos que a revisão levantou:
- **Contrato do envio:** `IEnvioDeLembrete.EnviarAsync` devolve `ResultadoDoEnvio` (`Enviado`, `FalhaTransitoria(Motivo, RetryAfter?)`, `FalhaPermanente(Motivo)`); o `Motivo` só alimenta o log. O `switch` do tick tem um `default` que lança, para um resultado novo não ser ignorado em silêncio.
- **Recuo:** 1, 2, 4, 8, 16, 30, 30… minutos a partir do momento da falha, ou o `retry_after` do Telegram, se for maior (um `retry_after` acima de 30 min também vale; o teto só vale para o recuo calculado). A conta usa o `tentativas` relido do arquivo, então o recuo sobrevive a reinícios.
- **Exceção inesperada vira falha transitória (muda o ticket 03):** antes ela só deixava o Lembrete para o ciclo seguinte (30 s depois); agora também conta a tentativa e entra no recuo. Um erro de programação não martela o Telegram a cada 30 s. O teste do ticket 03 que reenviava depois de 30 s passou a esperar 1 minuto.
- **Classificação real (`TelegramEnvioDeLembrete`, fora dos testes automatizados, como a spec definiu):** `ApiRequestException` 429 → transitória com `Parameters.RetryAfter`; 400 e 403 → permanentes; todo o resto (rede, timeout, `RequestException`, 5xx e códigos que não conhecemos) → transitório. Com o token cancelado a exceção segue (desligamento). Compilada contra o Telegram.Bot 22.10.3.2.
- **Códigos desconhecidos (401, 404, 409) são transitórios de propósito:** melhor repetir e registrar o motivo do que descartar um aviso. O efeito é que um token revogado (401) repetiria para sempre, a cada 30 minutos, com um aviso no log. Se isso incomodar, 401 pode virar permanente.
- **`proxima_tentativa` e `tentativas` à mão:** uma `proxima_tentativa` no futuro segura o envio (para tentar já, apague-a ou ponha uma data passada); uma ilegível é ignorada com aviso e o Lembrete é tentado na hora; `tentativas` ilegível ou negativa conta como 0, com aviso. Um Lembrete `falhou` que você volta para `pendente` à mão é reenviado, mas herda `tentativas` e `proxima_tentativa`; para recomeçar do recuo de 1 minuto, zere os dois.
- **Cancelado durante o envio que falhou:** o arquivo fica como o usuário deixou (a troca só vale para quem ainda está `pendente`). Testado para a falha transitória; a permanente usa o mesmo caminho.
- **Não tratado:** se a gravação da falha não for possível (arquivo preso pelo Obsidian), o Lembrete volta no ciclo seguinte, sem recuo, até o arquivo liberar; num 429 isso repete o pedido. No desligamento, a falha em andamento não é gravada e o Lembrete é tentado na próxima partida.
- **Validar à mão no Telegram:** bloquear o bot pelo celular e deixar um Lembrete vencer deve marcá-lo `falhou`, com erro no log; com a rede desligada, o Lembrete deve ficar `pendente` com `tentativas` crescendo e, ao voltar a rede, sair com "era para …".
