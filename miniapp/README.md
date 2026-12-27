# Seletor de data e hora (Mini App)

`index.html` é a página que o botão **📅 Escolher data e hora** abre dentro do Telegram (celular e Desktop). Ela não faz nada sozinha: o bot manda o botão, a página mostra um seletor de data e hora e devolve o horário ao bot pelo próprio Telegram. O texto do Lembrete e o horário **não passam pelo servidor que hospeda a página**, e ela não guarda nada. Por isso pode ficar numa hospedagem pública e gratuita.

Sem a URL configurada, o bot funciona como sempre, só com os atalhos (`+15m`, `+30m`, `+1h`, `Hoje 20:00`, `Amanhã 09:00`).

## Publicar no GitHub Pages

O Telegram só abre Mini App em **HTTPS**, e quem baixa a página é o app do Telegram no seu aparelho. Então ela precisa estar na internet.
Use um repositório **separado** só para a página, como o [marvim-miniapp](https://github.com/raphael-oliveira-io/marvim-miniapp).

1. No GitHub, crie um repositório **público** chamado `marvim-miniapp` (vazio).
2. Numa pasta fora do Marvim, copie o `index.html` e publique:

   ```powershell
   mkdir marvim-miniapp; cd marvim-miniapp
   copy ..\Marvim\miniapp\index.html .
   git init -b main
   git add index.html
   git commit -m "Seletor de data e hora"
   git remote add origin https://github.com/SEU-USUARIO/marvim-miniapp.git
   git push -u origin main
   ```

3. No repositório: **Settings → Pages → Build and deployment → Deploy from a branch → `main` / `(root)` → Save**.
4. Em um ou dois minutos a página fica em `https://SEU-USUARIO.github.io/marvim-miniapp/`.
   Abra no navegador: deve aparecer o aviso "Abra esta página pelo botão do bot, no Telegram." (é o esperado fora do Telegram).
5. No `.env` do Marvim, acrescente (com a barra no fim):

   ```
   TELEGRAM_MINIAPP_URL=https://SEU-USUARIO.github.io/marvim-miniapp/
   ```

6. Reinicie o bot. Se a URL não for `https`, o bot não inicia e diz qual valor está errado.

Qualquer hospedagem estática com HTTPS serve (Cloudflare Pages, Netlify…): é só um arquivo.

## Testar

1. No Telegram, mande `/lembrete Ligar pro banco`. Chegam **duas** mensagens: os atalhos de horário e "📅 Ou escolha outra data e hora", com um botão no lugar do teclado.
2. Toque em **📅 Escolher data e hora**, escolha a data e a hora e toque em **Agendar**.
3. O bot confirma ("⏰ Lembrete agendado para …") e o botão some.
4. Um horário que já passou, ou que não existe na mudança de horário de verão, volta com um aviso e o botão de novo.

## Detalhes

- O horário é sempre **hora de Lisboa**, mesmo que o aparelho esteja em outro fuso. O campo já começa em "daqui a 1 hora".
- O Lembrete agendado por aqui não ganha o botão `Cancelar` na confirmação (um teclado de resposta e um inline não cabem na mesma mensagem). Para cancelar, mude `status: cancelado` na nota em `Lembretes/` no Obsidian.
- Se o botão **Agendar** aparecer mas algo falhar, a própria página mostra o motivo: em vermelho (erro ao enviar) ou em cinza, embaixo do campo (algo do aparelho que ela não conseguiu usar, como o fuso de Lisboa ou a expansão da janela). Com isso o botão continua funcionando e o bot confere o horário.
- Para mudar a página, edite o `index.html` no repositório da página e faça um novo push. O Telegram pode guardar a versão antiga por um tempo.
