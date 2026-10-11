// Verificação descartável da lógica de miniapp/index.html: roda o script inline num ambiente simulado.
const fs = require('fs');
const vm = require('vm');
const assert = require('assert');

const html = fs.readFileSync(process.argv[2], 'utf8');
const inline = [...html.matchAll(/<script>([\s\S]*?)<\/script>/g)].map(m => m[1]);
assert.strictEqual(inline.length, 1, 'esperava um único script inline');

function run({ nowIso, search, insideTelegram = true }) {
  const RealDate = Date;
  const fixed = new RealDate(nowIso).getTime();
  class FakeDate extends RealDate {
    constructor(...args) { args.length ? super(...args) : super(fixed); }
    static now() { return fixed; }
  }
  const input = { value: '', min: '', listeners: {}, addEventListener(e, f) { this.listeners[e] = f; } };
  const button = { disabled: false, listeners: {}, addEventListener(e, f) { this.listeners[e] = f; } };
  const error = { textContent: '' };
  const sent = [];
  const tg = {
    initData: '', // num botão de teclado o Telegram não manda initData
    platform: insideTelegram ? 'android' : 'unknown',
    ready() {}, expand() {}, sendData: d => sent.push(d),
  };
  const elements = { quando: input, agendar: button, error, nota: { textContent: '' } };
  const sandbox = {
    Date: FakeDate, Intl, URLSearchParams, Number, JSON, Math,
    location: { search },
    window: { Telegram: { WebApp: tg } },
    document: { getElementById: id => elements[id] },
  };
  vm.runInNewContext(inline[0], sandbox);
  return { input, error, button, sent };
}
const tap = page => page.button.listeners.click && page.button.listeners.click();

// 1. Abertura normal no horário de verão: 13:32Z é 14:32 em Lisboa; sugestão = +1h arredondado para cima de 5 em 5 min.
let page = run({ nowIso: '2026-10-08T13:32:05Z', search: '?id=1234' });
assert.strictEqual(page.input.min, '2026-10-08T14:32');
assert.strictEqual(page.input.value, '2026-10-08T15:35');
assert.ok(!page.button.disabled && page.button.listeners.click, 'o botão da página deve estar armado');

// 2. Inverno: Lisboa = UTC.
page = run({ nowIso: '2026-12-10T09:30:00Z', search: '?id=7' });
assert.strictEqual(page.input.min, '2026-12-10T09:30');
assert.strictEqual(page.input.value, '2026-12-10T10:30');

// 3. Virada de dia: nunca "24:30".
page = run({ nowIso: '2026-10-08T23:30:00Z', search: '?id=7' });
assert.strictEqual(page.input.min, '2026-10-09T00:30');
assert.strictEqual(page.input.value, '2026-10-09T01:30');

// 4. Agendar: envia {id, quando} e nada além disso.
page = run({ nowIso: '2026-10-08T13:32:05Z', search: '?id=1234' });
page.input.value = '2026-10-10T09:00';
tap(page);
assert.deepStrictEqual(page.sent.map(JSON.parse), [{ id: 1234, quando: '2026-10-10T09:00' }]);
assert.strictEqual(page.error.textContent, '');

// 5. Horário que já passou, igual ao de agora, ou vazio: avisa e não envia.
for (const value of ['2026-10-08T14:31', '2026-10-08T14:32', '']) {
  page = run({ nowIso: '2026-10-08T13:32:05Z', search: '?id=1234' });
  page.input.value = value;
  tap(page);
  assert.strictEqual(page.sent.length, 0, `não deveria enviar "${value}"`);
  assert.ok(page.error.textContent.length > 0);
}
// ...e o aviso some quando o usuário mexe no campo.
page.input.listeners.input();
assert.strictEqual(page.error.textContent, '');

// 6. Sem id, id ruim, id enorme: botão desabilitado e sem ação, com aviso.
for (const search of ['', '?id=', '?id=abc', '?id=-5', '?id=0', '?id=12.5', '?id=99999999999', '?id=1234abc']) {
  page = run({ nowIso: '2026-10-08T13:32:05Z', search });
  assert.ok(page.button.disabled, `o botão deveria ficar desabilitado com "${search}"`);
  assert.strictEqual(page.button.listeners.click, undefined);
  assert.ok(page.error.textContent.length > 0);
}
page = run({ nowIso: '2026-10-08T13:32:05Z', search: '?id=2147483647' });
assert.ok(!page.button.disabled && page.button.listeners.click, 'o maior id de 32 bits vale');

// 7. Fora do Telegram: avisa e desabilita o botão.
page = run({ nowIso: '2026-10-08T13:32:05Z', search: '?id=1234', insideTelegram: false });
assert.ok(page.button.disabled);
assert.ok(page.error.textContent.includes('Telegram'));

console.log('miniapp/index.html: todas as verificações da lógica passaram');
