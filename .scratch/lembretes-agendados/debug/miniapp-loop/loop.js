// Loop de diagnóstico: roda miniapp/index.html + o telegram-web-app.js OFICIAL num jsdom que imita um celular
// abrindo o Mini App por botão de teclado de resposta (sem initData), e relata o que o "Telegram" recebeu.
// Uso: node loop.js <index.html> [android|ios] [--ignore-mainbutton] [--verbose]
//   --ignore-mainbutton: o cliente não desenha o botão principal do Telegram (o caso do Android do usuário);
//                        só vale um botão dentro da página.
const fs = require('fs');
const path = require('path');
const { JSDOM, VirtualConsole, requestInterceptor } = require('jsdom');

const [, , htmlPath, platform = 'android', ...flags] = process.argv;
const verbose = flags.includes('--verbose');
const ignoreMainButton = flags.includes('--ignore-mainbutton');
// WebViews problemáticos: o Intl não conhece o fuso (RangeError) ou o app não aceita web_app_expand (lança).
const breakIntl = flags.includes('--break-intl');
const breakExpand = flags.includes('--break-expand');
const tgScript = path.join(__dirname, 'telegram-web-app.js');

// Serve o telegram-web-app.js oficial (baixado) no lugar da rede, e não deixa nada mais sair.
const localTelegramScript = requestInterceptor(request => {
  if (request.url.includes('telegram.org/js/telegram-web-app.js'))
    return new Response(fs.readFileSync(tgScript), { headers: { 'Content-Type': 'application/javascript' } });
  return new Response('', { status: 404 });
});

async function run() {
  const events = [];
  const consoleLines = [];
  const virtualConsole = new VirtualConsole();
  for (const level of ['log', 'error', 'warn', 'info']) virtualConsole.on(level, (...a) => consoleLines.push(`${level}: ${a.join(' ')}`));
  virtualConsole.on('jsdomError', e => consoleLines.push(`jsdomError: ${e.message}`));

  // O hash que o Telegram móvel acrescenta à URL. Num botão de teclado NÃO há tgWebAppData (initData vazio).
  const theme = encodeURIComponent(JSON.stringify({ bg_color: '#ffffff', text_color: '#000000', hint_color: '#999999', button_color: '#2481cc', button_text_color: '#ffffff', secondary_bg_color: '#f0f0f0' }));
  const url = `https://rapha.github.io/marvim-miniapp/?id=1234#tgWebAppVersion=9.1&tgWebAppPlatform=${platform}&tgWebAppThemeParams=${theme}`;

  const dom = await JSDOM.fromFile(path.resolve(htmlPath), {
    url, runScripts: 'dangerously', resources: { interceptors: [localTelegramScript] }, pretendToBeVisual: true, virtualConsole,
    beforeParse(window) {
      // É assim que o app do Telegram (Android/iOS) recebe os eventos do Mini App.
      window.TelegramWebviewProxy = { postEvent: (type, data) => {
        if (breakExpand && type === 'web_app_expand') throw new Error('expand não suportado');
        events.push({ type, data: data ? JSON.parse(data) : null });
      } };
      if (breakIntl) window.Intl.DateTimeFormat = function () { throw new RangeError('Invalid time zone specified: Europe/Lisbon'); };
    },
  });
  await new Promise(resolve => dom.window.addEventListener('load', resolve));
  await new Promise(resolve => setTimeout(resolve, 50));

  const doc = dom.window.document;
  const result = {
    errorText: doc.getElementById('error').textContent,
    noteText: doc.getElementById('nota').textContent,
    inputValue: doc.getElementById('quando').value,
    mainButtonEvents: events.filter(e => e.type === 'web_app_setup_main_button').map(e => e.data),
    consoleLines,
  };

  // O usuário escolhe uma data no seletor...
  const input = doc.getElementById('quando');
  input.value = '2099-01-02T09:00';
  input.dispatchEvent(new dom.window.Event('input', { bubbles: true }));

  // ...e confirma pelo controle que o cliente realmente mostra.
  const inPage = doc.getElementById('agendar');
  const inPageUsable = !!inPage && !inPage.disabled && !inPage.hidden && inPage.style.display !== 'none';
  const mainShown = result.mainButtonEvents.some(e => e && e.is_visible === true);
  result.control = !ignoreMainButton && mainShown ? 'MainButton do Telegram' : inPageUsable ? 'botão dentro da página' : null;

  events.length = 0;
  if (result.control === 'MainButton do Telegram') dom.window.Telegram.WebView.receiveEvent('main_button_pressed', {});
  else if (result.control) inPage.click();
  result.afterTap = events.map(e => ({ type: e.type, data: e.data }));
  return result;
}

run().then(result => {
  const sent = result.afterTap.find(e => e.type === 'web_app_data_send');
  if (verbose) console.log(JSON.stringify(result, null, 2));
  console.log(`plataforma=${platform}  cliente ignora o MainButton=${ignoreMainButton ? 'SIM' : 'não'}`);
  console.log(`  texto de erro na página : ${JSON.stringify(result.errorText)}`);
  console.log(`  aviso na tela (#nota)   : ${JSON.stringify(result.noteText)}`);
  console.log(`  controle para confirmar : ${result.control ?? 'NENHUM'}`);
  console.log(`  sendData ao tocar       : ${sent ? JSON.stringify(sent.data) : 'NÃO ENVIOU'}`);
  const problems = result.consoleLines.filter(l => !l.includes('[Telegram.WebView]'));
  console.log(`  erros/avisos da página  : ${problems.length ? problems.join(' | ') : '(nenhum)'}`);
  process.exit(result.control && sent ? 0 : 1);
}).catch(e => { console.error('harness falhou:', e); process.exit(2); });
