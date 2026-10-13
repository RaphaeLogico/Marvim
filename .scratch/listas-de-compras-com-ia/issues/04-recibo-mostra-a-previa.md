# 04: `/recibo` lê a foto e mostra a prévia da Conciliação

**What to build:** uma foto com a legenda `/recibo` (ou `/recibo /mes`) é guardada como Anexo, lida pela `ILeitorDeRecibos` com os pendentes da lista ativa e respondida com a prévia e os botões Confirmar / Trocar / Descartar. Nesta fatia, Confirmar ainda não grava (ticket 05). Também nasce o armazém de Confirmações em memória. Ver `../spec.md`, "Recibo" (até "Prévia"), e o ADR 0003.

**Blocked by:** 01, 02

**Status:** needs-triage

- [x] Legenda `/recibo`, `/recibo /mes` ou `/recibo /mês` (sem espaços nas pontas) em foto ou imagem como arquivo dispara o Recibo; outras legendas continuam virando Nota
- [x] `/recibo` em texto pergunta pela foto (resposta forçada, com a lista no texto da pergunta); uma foto respondendo à pergunta é um Recibo daquela lista
- [x] Álbum com `/recibo` responde "Manda um Recibo por vez" e não grava nada
- [x] Sem lista ativa do tipo: "Não há lista da Semana ativa", sem chamar a LLM e sem Anexo
- [x] Anexo `Anexos/Recibo yyyy-MM-dd.jpg` (Lisboa, ` (2)` em colisão), gravado só depois da leitura bem-sucedida (a foto é baixada para a memória; ver comentário)
- [x] "digitando…" antes da chamada à LLM
- [x] Prévia no formato da spec (partes vazias omitidas, aviso de soma divergente e de total calculado) com `rec:c:`, `rec:t:` e `rec:d:` + id da mensagem
- [x] Armazém de Confirmações singleton, chaveado pelo id da mensagem, expira em 24 h pelo `TimeProvider`; botão sem Confirmação → toast "Essa confirmação expirou"
- [x] Trocar: lê de novo com os pendentes da outra lista e edita a prévia; sem lista ativa do outro tipo → toast "Não há lista do Mês ativa"
- [x] Descartar: apaga o Anexo, edita para "🗑️ Descartado" e tira a Confirmação
- [x] Sem chave configurada: "Leitura de recibos não configurada", sem gravar Anexo
- [x] Testes do handler com `FakeLeitorDeRecibos`, Vault temporário e `FakeTimeProvider` para cada item acima

## Comments

Concluída: 838 testes passam e 2 ficam pulados (os `[FactComIA]`); 116 novos (`ReciboMensagensTests`, `ConfirmacoesStoreTests` e `TelegramUpdateHandlerTests.Recibos.cs`). Decisões e pontos que valem registro:
- **Peças novas:** `ConfirmacoesStore` com `Confirmacao`/`ConfirmacaoDeRecibo` (ADR 0003: memória, chave = id da mensagem do usuário, 24 h pelo `TimeProvider`, `Guardar`/`Obter<T>`/`Remover`), `ReciboMensagens` (legenda, prévia, botões `rec:c|t|d:<id>`, textos), `AcaoDoRecibo`/`BotaoDeRecibo`, `SemIndicadorDeDigitacao`, `ExtensaoDeImagem.MimeTypeFor`/`AceitaPelaIA` e `TelegramUpdateHandler.Recibos.cs` (o fluxo, como arquivo parcial do handler; os parâmetros do construtor primário continuam acessíveis). O construtor do handler ganhou `leitor`, `digitacao` e `confirmacoes`, todos opcionais, então nenhum teste antigo mudou.
- **Desvio da spec (a foto só vai para `Anexos/` depois de lida):** a spec dizia "o Anexo é gravado antes da leitura". Como a leitura precisa dos bytes, o handler baixa para a memória, chama a IA e só então grava `Anexos/Recibo yyyy-MM-dd.<ext>`. Resultado observável igual (nenhuma falha deixa foto no Vault: sem chave, ilegível, IA fora do ar, lista sem ativa) e sem nada para apagar nesses caminhos. O Descartar e o Trocar usam o arquivo já gravado.
- **Download generalizado:** `SaveAttachmentWithRetriesAsync` agora usa `WithDownloadRetriesAsync<T>` (3 tentativas, `ArquivoGrandeDemaisException` não repete, cancelamento propaga), que a foto do Recibo e, depois, o áudio reaproveitam. O comportamento das Notas não mudou (os testes antigos passam).
- **Já tratado aqui, embora fosse do ticket 06:** `legivel: false` ("📷 Não consegui ler o recibo (motivo). Manda outra foto"), a IA sem chave ("Leitura de recibos não configurada") e o download que falha 3× ("❌ Não consegui baixar a foto do recibo, tenta de novo"), porque são o mesmo caminho que a prévia. Fica para o 06: retentativa da própria leitura (rede, timeout, JSON inválido), o aviso dessa falha, cancelamento no meio da leitura, o menu "/" e o `/start`.
- **Tipo da lista:** pela legenda (`/recibo`, `/recibo /mes`, `/mês`, `@bot`, maiúsculas e espaços; qualquer outra legenda continua Nota) ou por ser a resposta à pergunta do `/recibo` sem foto (a pergunta diz a lista: "🧾 Manda a foto do recibo para a lista da Semana"). A legenda vale mais que a pergunta; uma foto em resposta a texto de usuário ou a outra pergunta do bot continua Nota.
- **Álbum:** a foto com `/recibo` num álbum responde "Manda um Recibo por vez" uma vez; o handler lembra o `media_group_id` (até 100) e ignora em silêncio as outras fotos do mesmo álbum, que senão virariam uma Nota solta. Limite conhecido: se a legenda `/recibo` estiver numa foto que chega depois das outras, as anteriores já viraram Nota (o Telegram costuma pôr a legenda na primeira).
- **Formatos:** só JPEG, PNG, WebP e GIF vão para a IA; HEIC, TIFF etc. respondem "Manda o recibo como foto, JPG ou PNG" sem baixar. Foto acima de 20 MB: a recusa de sempre.
- **Prévia:** exatamente o formato da spec, mais duas linhas condicionais que a spec não previa: "Descontos: -0,20 €" (só quando há) e "(total calculado)" ao lado do total. Listas longas viram "e mais N" depois de 25 nomes, e o texto nunca passa de 4000 caracteres. Os botões são `[✅ Confirmar][❌ Descartar]` e `[🔄 Lista do Mês|da Semana]`, com `callback_data` bem abaixo dos 64 bytes.
- **Trocar lista:** relê a foto de `Anexos/`, chama a IA de novo com os pendentes da outra lista e edita a prévia; sem lista do outro tipo, foto apagada, IA sem chave ou leitura ilegível viram um aviso (toast) e a prévia atual continua valendo.
- **Descartar:** apaga o Anexo, tira a Confirmação e edita para "🗑️ Descartado". Um segundo toque, ou um toque depois de 24 h ou de um reinício, responde "Essa confirmação expirou" e não grava nada; a foto de uma Confirmação expirada fica órfã em `Anexos/` (ADR 0003).
- **Confirmar ainda não faz nada:** o toque só encerra o "carregando" (ticket 05). Nenhum caminho deste ticket altera a Lista de Compras (testado: o arquivo continua idêntico).
- **Não tratado:** `WelcomeReply` e o menu "/" ainda não citam o `/recibo` (ticket 06). O `digitando…` real (`TelegramIndicadorDeDigitacao`) está ligado no `Program.cs`, mas só foi exercitado por fakes: validar à mão no Telegram.
