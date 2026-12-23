# 08: Bug: no Android, o botão "Agendar" do Mini App aparece mas o clique não faz nada

**Status:** needs-triage

**Related:** 07 (Mini App com seletor de data e hora)

Aberto em 2026-10-11, a pedido do usuário, para retomar depois ("quero pensar melhor nisso"). O bot e os atalhos de horário
não são afetados.

## Sintoma

No Telegram **para Android**, ao abrir o seletor (botão "📅 Escolher data e hora" do teclado de resposta) é possível
escolher a data e a hora, mas confirmar não funciona:

1. **Primeira versão da página:** o botão principal do Telegram ("Agendar", embaixo) **não aparecia**.
2. **Depois de trocar por um botão "Agendar" dentro da página** (`4bd0003`): o botão aparece, mas **o clique não faz nada**.
3. **Depois de ligar o clique antes de tudo e mostrar erros na tela** (`cecc54a`): "ainda está na mesma".

No **Telegram Desktop** o seletor funcionava normalmente (relatado antes da primeira correção).

## Ambiente

- Telegram para Android (versão do app e do Android: **não informadas**).
- Página publicada pelo usuário no GitHub Pages; URL em `TELEGRAM_MINIAPP_URL` (não registrada aqui).
- Bot rodando no PC do usuário, Vault em `C:\caminho\do\Vault`.

## Contorno

Os atalhos `+15m`, `+30m`, `+1h`, `Hoje 20:00` e `Amanhã 09:00` funcionam normalmente. Para o bot nem oferecer o seletor,
remover `TELEGRAM_MINIAPP_URL` do `.env` e reiniciar: sem a variável, o `/lembrete` manda só os atalhos.

## O que já foi investigado

Loop de diagnóstico em `../debug/miniapp-loop/` (jsdom + o `telegram-web-app.js` oficial, lançamento por botão de teclado,
sem `initData`). Resultados:

- Com a página atual, o botão da página envia o `sendData` correto em Android e iOS simulados, inclusive com o cliente
  ignorando o botão principal, com `Intl` lançando `RangeError` e com `expand()` lançando erro.
- Foi **vermelho** (reproduziu o sintoma) só em duas versões já corrigidas: a que checava `initData` (nunca arma o botão num
  Mini App de botão de teclado) e a que ligava o clique no fim do script (um erro em `Intl`/`expand` deixava o botão morto).
- A documentação do Telegram confirma que `initData` vem vazio nesse tipo de lançamento e **não** diz que o botão principal
  seja restrito a ele. O lado do bot (mensagem `web_app_data` → agendar) tem testes e passa.

**O bug atual não foi reproduzido no simulador.** A causa está em algo que ele não imita.

## Hipóteses em aberto (da mais barata de checar para a mais cara)

1. **O celular ainda carrega uma versão antiga da página** (cache do Telegram ou do GitHub Pages): a tela não teria o campo
   cinza `#nota` nem o texto vermelho de erro mesmo quando algo falha. *Teste:* pôr um parâmetro na URL configurada, por exemplo
   `TELEGRAM_MINIAPP_URL=https://SEU-USUARIO.github.io/marvim-miniapp/?v=3` (o bot acrescenta `&id=…`), reiniciar o bot e mandar um
   novo `/lembrete`. Ou abrir a URL no navegador do celular e conferir se o código-fonte tem `id="nota"`.
2. **O clique funciona e o Mini App fecha, mas o bot não responde** (o "não funciona" seria na verdade silêncio do bot).
   *Teste:* ver o console do bot no instante do toque (deve aparecer o processamento de uma mensagem `web_app_data`) e se o
   arquivo em `Lembretes/` virou `pendente`.
3. **O toque não vira `click`** no Android (algo cobre o botão, `user-scalable=no`, o seletor nativo ainda aberto…).
   *Teste:* um modo `?debug=1` na página que mostra `platform`, versão, `userAgent`, `window.onerror` e cada evento de
   `click`/`touchend`/`pointerup`.
4. **O `sendData` é chamado mas o Telegram para Android o ignora** (versão do app, política do cliente). *Teste:* o painel
   do item 3 mostrando que `sendData` foi chamado sem exceção, e a versão do app.

## Para retomar

- Perguntas ao usuário: a janela do Mini App **fecha** ao tocar em Agendar? Aparece algum texto vermelho ou cinza na página?
  Qual a versão do Telegram e do Android? O teste da hipótese 1 (parâmetro `?v=3`) muda algo?
- Considerar um painel de diagnóstico na página (`?debug=1`) para ver, na tela do celular, o que a simulação não mostra.
- Alternativa se o Mini App não valer o esforço: ficar só com os atalhos de horário e tirar o seletor do `/lembrete`.
