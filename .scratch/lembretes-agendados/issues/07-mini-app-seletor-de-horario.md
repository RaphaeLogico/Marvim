# 07: Mini App com seletor de data e hora

**What to build:** Um botão extra para escolher qualquer data e hora num seletor visual do Telegram (celular e Desktop), além dos atalhos rápidos. O seletor é uma página estática (`miniapp/index.html`) que o usuário hospeda em HTTPS (GitHub Pages); o bot só abre a página e recebe o horário de volta. A URL é opcional: sem ela, o bot funciona exatamente como antes. Ver `../spec.md`, "Further Notes".

**Blocked by:** 02

**Status:** ready-for-agent

Decisões da triagem (conversa de 2026-10-09):

- **Hospedagem (opção A):** a página fica em `miniapp/index.html` neste repo, sem build e sem bibliotecas. Quem publica é o usuário, num repositório público separado no GitHub Pages (o repo do Marvim continua privado e sem remote). A página não tem segredo: o texto e o horário voltam do Mini App para o bot pelo Telegram (`sendData`), sem passar pelo servidor da página. A URL vem de `TELEGRAM_MINIAPP_URL` (`Telegram:MiniAppUrl`), opcional.
- **Por que reply keyboard:** `Telegram.WebApp.sendData` só funciona para Mini App aberto por botão de teclado de resposta; chega ao bot como mensagem com `web_app_data`. Um botão `web_app` inline exigiria `answerWebAppQuery` por um backend HTTPS, que o Marvim não tem. Funciona também no Telegram Desktop e no Web.
- **Duas mensagens:** depois do `/lembrete`, a mensagem dos atalhos de sempre e, só com a URL configurada, uma segunda ("📅 Ou escolha outra data e hora") com um botão de teclado de resposta de uso único que abre o Mini App. Teclado de resposta e teclado inline não coexistem na mesma mensagem.
- **Confirmação do Mini App:** a mesma frase dos atalhos, com `ReplyKeyboardRemove`, **sem botão `Cancelar`** (limitação da v1: um Lembrete agendado pelo Mini App só se cancela editando o `status` no Obsidian). A mensagem dos atalhos fica velha e responde "já foi agendado" ao toque.
- **Qual Lembrete:** o botão abre `…?id=<telegram_message_id>`; a página devolve `{"id":1234,"quando":"2026-10-10T09:00"}`. O bot não confia na página: valida o JSON e só então agenda, pelo mesmo `LembreteStore` dos atalhos.
- **Validação do horário:** passado → "Esse horário já passou" e reenvia o botão; hora que não existe (a madrugada em que o relógio salta) → aviso e reenvia o botão; hora que se repete (o relógio volta) → a primeira ocorrência (horário de verão). O horário digitado é sempre hora de Lisboa; a página mostra "(horário de Lisboa)".
- **A página:** `<input type="datetime-local">` nativo com o tema do Telegram e um botão "Agendar" na própria página (não o botão principal do Telegram: ver o comentário de 2026-10-11). Sem teste automatizado: o bot é testado com o `Update` que ela geraria; a página se valida à mão.

- [x] `Telegram:MiniAppUrl` (env `TELEGRAM_MINIAPP_URL`) é opcional; se vier, tem de ser uma URL absoluta `https`, senão o bot não inicia e a mensagem diz qual valor está errado
- [x] Sem a URL, o `/lembrete` responde só com a mensagem dos atalhos, como antes
- [x] Com a URL, o `/lembrete` (e o `/lembrete` reprocessado de um Lembrete ainda aguardando horário) manda também a segunda mensagem, com um botão de teclado de resposta de uso único que abre `<URL>?id=<messageId>` (ou `&id=` se a URL já tem `?`)
- [x] `Resposta` e o worker passam a suportar uma segunda mensagem e qualquer teclado (inline, de resposta, ou `ReplyKeyboardRemove`) no envio
- [x] Uma mensagem `web_app_data` do usuário autorizado, em chat privado, com `{"id":…,"quando":"yyyy-MM-ddTHH:mm"}` válido agenda o Lembrete como `pendente`, responde "⏰ Lembrete agendado para …" e remove o teclado de resposta
- [x] Dados inválidos (não é JSON, não é objeto, `id` ausente ou não inteiro, `quando` ausente ou fora do formato, com offset, só data, grande demais) respondem "Não consegui ler o horário do seletor" e removem o teclado, sem tocar no Vault
- [x] Horário no passado, ou numa hora que não existe, responde com o aviso e reenvia o botão do seletor (se a URL está configurada), sem mudar o Lembrete; hora que se repete vira a primeira ocorrência
- [x] `id` que não existe ou Lembrete que já não aguarda horário respondem com o texto dos botões ("Esse Lembrete não existe mais" / "…já foi agendado") e removem o teclado
- [x] `web_app_data` de outro usuário ou de chat que não é privado é ignorado
- [x] `miniapp/index.html` (seletor com tema do Telegram, horário de Lisboa, mínimo e padrão em hora de Lisboa) e `miniapp/README.md` com o passo a passo de publicação no GitHub Pages e de configuração da URL
- [x] Testes do handler com `Update`s de `web_app_data`, `FakeTimeProvider` e Vault temporário; testes da validação da URL

## Comments

Concluída: 295 testes passam (53 novos: URL do Mini App, oferta do seletor, `web_app_data`; o `Dados_invalidos…` cobre 18 cargas). Decisões e pontos que a revisão levantou:
- **Quase um bug que os testes não pegam (corrigido):** a página só armava o botão "Agendar" se `Telegram.WebApp.initData` não fosse vazio. Um Mini App aberto por botão de teclado de resposta não recebe `initData` (vem do `tgWebAppData`, que só existe nos outros lançamentos), então o botão nunca apareceria no Telegram de verdade. Agora a página detecta o Telegram por `platform` (`'unknown'` fora dele, conforme o `telegram-web-app.js`), e o script de verificação simula `initData` vazio dentro do Telegram.
- **Ordem das checagens:** o Lembrete é consultado antes de avisar de um horário que não existe (a hora que o relógio pula). Um Lembrete inexistente ou já agendado responde "não existe mais" ou "já foi agendado" e tira o teclado, em vez de reoferecer o botão em laço. Para isso, a hora inexistente consulta o `LembreteStore` com o instante mais antigo possível.
- **Ano entre 2000 e 2100:** o JSON pode ser editado à mão; datas fora disso são "não consegui ler o horário". Evita exceções com fusos históricos (Lisboa antes de 1912 tinha segundos no offset).
- **Aceita também `HH:mm:ss`:** o `<input step=60>` da página só manda `HH:mm`; os segundos são tolerância, com teste. O limite de 1024 caracteres do JSON é decisão minha (o Telegram deixa 4096 bytes).
- **Parse no lugar certo:** `LembreteMensagens.TryParseHorarioDoSeletor` (junto do `TryParseCallback`); os textos que agora também saem como mensagem trocaram o sufixo `Toast` por `Reply`. `lang="pt-BR"` na página, como o resto do texto.
- **Resposta com `SegundoEnvio`:** o worker envia as duas mensagens, ambas como resposta à mensagem do `/lembrete`. Uma lista seria mais geral, mas só há dois envios. Os dois `switch` sobre `ResultadoDoAgendamento` (botão e Mini App) divergem nos textos e no reenvio do botão, então não os unifiquei.
- **Limitações da v1, aceitas:**
  - o Lembrete agendado pelo Mini App não tem `Cancelar` na confirmação (só pelo Obsidian);
  - se você escolher um atalho em vez do seletor, o botão do seletor continua na tela até alguém tocá-lo (aí responde "já foi agendado" e some);
  - um segundo `/lembrete` troca o botão do seletor do primeiro (os atalhos inline dele continuam valendo);
  - depois de "Não consegui ler…" ou de um erro de gravação o botão some e o Lembrete segue aguardando horário (os atalhos continuam valendo).
- **Fora dos testes automatizados, como definido:** a tradução de `Resposta` pelo worker (duas mensagens, teclado de resposta) e a página. A página foi verificada com um script Node descartável (hora de Lisboa no verão e no inverno, virada de dia, sugestão, validação, JSON enviado, id inválido, fora do Telegram, `initData` vazio dentro dele). **Falta o teste de verdade, com a página publicada, no celular e no Desktop**: o Telegram pode se comportar de forma diferente da simulação, em especial o teclado de uso único e o botão principal.
- **Correção pós-teste no celular (2026-10-11):** no Telegram para Android o botão principal ("Agendar", embaixo) não aparecia com o Mini App aberto por botão de teclado, enquanto no Desktop aparecia, e sem ele não havia como confirmar. Diagnóstico por um loop que roda a página com o `telegram-web-app.js` oficial num jsdom (lançamento por botão de teclado, sem `initData`): a página era correta para clientes que mostram o botão principal e ficava **sem nenhum controle de confirmação** num cliente que o ignora, que reproduz a assimetria relatada. Correção: a confirmação passou a ser um botão da própria página (cores do tema do Telegram), e a página não usa mais o `MainButton`. A causa exata no Android (versão do app, botão escondido pelo seletor nativo) não foi isolada; a correção não depende dela. **Seam:** a página continua sem teste automatizado no repositório; o loop (jsdom + script oficial) existe só no scratchpad da sessão e pode virar um teste do projeto se a página crescer.
