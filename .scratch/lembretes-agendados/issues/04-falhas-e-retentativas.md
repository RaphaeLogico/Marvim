# 04: Falhas e retentativas no envio

**What to build:** Diferenciar falhas transitórias de permanentes no envio de um Lembrete. As transitórias são retentadas com backoff exponencial, sem nunca desistir. As permanentes marcam `falhou`. Ver `../spec.md`, "Falhas no envio".

**Blocked by:** 03

**Status:** ready-for-agent

- [ ] `IEnvioDeLembrete` devolve `Enviado`, `FalhaTransitoria(retryAfter?)` ou `FalhaPermanente`. A implementação real classifica: rede, timeout, 5xx e 429 são transitórias (429 com o `retry_after`); 403 e 400 são permanentes
- [ ] Na falha transitória, o Lembrete fica `pendente`, `tentativas` aumenta e `proxima_tentativa` = agora + 1m, 2m, 4m… com teto de 30m, ou o `retry_after` se for maior
- [ ] O tick pula Lembretes com `proxima_tentativa` no futuro
- [ ] Na falha permanente, grava `status: falhou` e registra erro no log
- [ ] Um envio bem-sucedido depois de falhas grava `enviado`. `tentativas` e `proxima_tentativa` ficam como estavam, como histórico
- [ ] Testes do tick com envio falso e `FakeTimeProvider`: sequência 1m → 2m → 4m → … → 30m, `retry_after` maior que o backoff, Lembrete pulado antes da `proxima_tentativa`, falha permanente e sucesso depois de falhas
