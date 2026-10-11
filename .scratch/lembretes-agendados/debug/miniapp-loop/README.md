# Loop de diagnóstico do Mini App (descartável)

Roda `miniapp/index.html` com o `telegram-web-app.js` **oficial** num jsdom que imita um celular abrindo o Mini App por
botão de teclado de resposta (sem `initData`), e mostra o que a página mandou ao "Telegram". Foi montado para investigar
o bug do ticket `../../issues/08-bug-mini-app-android-botao-agendar-sem-resposta.md`. Não faz parte do bot nem dos testes
do projeto.

## Preparar (uma vez)

```powershell
cd .scratch\lembretes-agendados\debug\miniapp-loop
npm init -y
npm install jsdom --ignore-scripts
curl.exe -o telegram-web-app.js https://telegram.org/js/telegram-web-app.js
```

(`node_modules/` e `telegram-web-app.js` ficam fora do git.)

## Usar

```powershell
node loop.js ..\..\..\..\miniapp\index.html android
node loop.js ..\..\..\..\miniapp\index.html android --ignore-mainbutton   # cliente que não desenha o botão principal
node loop.js ..\..\..\..\miniapp\index.html android --break-intl          # WebView sem o fuso de Lisboa
node loop.js ..\..\..\..\miniapp\index.html android --break-expand        # WebView em que expand() lança erro
node check-logic.js ..\..\..\..\miniapp\index.html                        # horários, validação e id (sem jsdom)
```

Sai com código 0 quando existe um controle visível para confirmar e o `sendData` correto é enviado ao tocar.

## O que ele **não** reproduz

O bug do ticket 08 (no Android real o botão "Agendar" aparece e o clique não faz nada) **não** reproduz aqui: neste
simulador a página funciona, inclusive com `Intl` e `expand()` quebrados. Quer dizer que a causa está em algo que o jsdom
não imita: o próprio app do Telegram para Android, o cache da página ou o lado do bot.
