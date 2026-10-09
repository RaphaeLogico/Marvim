# 07: Mini App com seletor de data e hora

**What to build:** Um botão extra para escolher qualquer data e hora num seletor visual do Telegram, além dos atalhos rápidos. Ainda precisa de triagem antes de ser detalhado.

**Blocked by:** 02

**Status:** needs-triage

Restrições já conhecidas (ver `../spec.md`, "Further Notes"):

- O `Telegram.WebApp.sendData` só funciona para Mini App aberto por botão de *reply keyboard*, e chega ao bot como mensagem com `web_app_data`. Um botão `web_app` num teclado inline exigiria `answerWebAppQuery` por um backend HTTPS, que o Marvim não tem.
- A página precisa ser servida por HTTPS. Uma página estática (por exemplo, no GitHub Pages) basta, porque os dados voltam pelo Telegram.
- O Telegram Desktop e o Web aceitam Mini Apps, então o mesmo caminho vale no computador. O reply keyboard fica fixo até ser removido: usar `one_time_keyboard` ou `ReplyKeyboardRemove` depois do `web_app_data`.
- `web_app_data` vem como mensagem do usuário: passa pelo mesmo filtro de `AllowedUserId` e chat privado.

Questões em aberto:

- Como o Mini App sabe a qual Lembrete o horário pertence (parâmetro na URL do botão?)
- Validação do horário recebido: no passado, e horários inexistentes ou ambíguos na mudança de horário de verão
- Convivência do reply keyboard com o teclado inline de atalhos
