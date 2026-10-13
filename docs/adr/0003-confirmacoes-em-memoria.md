# 0003: Confirmações em memória

Status: proposto (2026-10-13)

## Contexto

A Conciliação de um Recibo e as ações entendidas de um áudio só são gravadas depois que o usuário toca em Confirmar. Entre a proposta e o toque, o bot precisa guardar o que propôs: a leitura do Recibo, o caminho do Anexo, a transcrição, a Intenção. O `callback_data` do Telegram tem só 64 bytes e não comporta nada disso.

## Decisão

As Confirmações ficam num armazém **em memória**, um singleton chaveado pelo id da mensagem do usuário que as originou. Uma Confirmação sai do armazém quando o Confirmar grava com sucesso ou quando o usuário toca em Descartar. Se a gravação falhar, ela fica, e o usuário pode tocar em Confirmar de novo. Ela expira depois de 24 h (pelo `TimeProvider`). Um toque num botão cuja Confirmação não existe mais (já usada, expirada ou perdida num reinício) responde com o toast "Essa confirmação expirou" e não grava nada. Um Anexo de Recibo cuja Confirmação expirou fica órfão em `Anexos/` e não é limpo automaticamente.

## Alternativas consideradas

- **Arquivo no Vault (`.marvim/confirmacoes/`), seguindo o ADR 0001:** sobreviveria a reinícios, mas criaria arquivos que não são do usuário dentro do Obsidian. Seriam vários arquivos por dia com vida de segundos, e uma Confirmação não tem valor depois de minutos.
- **Reconstruir a partir da mensagem de confirmação (texto e botões):** sem estado, mas frágil: a leitura do Recibo não cabe no texto, e chamar a LLM de novo no toque daria outra resposta.

## Consequências

- Isto não contradiz o ADR 0001: lá o Vault guarda dados que precisam sobreviver ao downtime (os Lembretes). Uma Confirmação é estado de conversa, curto e descartável.
- Reiniciar o Marvim descarta as Confirmações abertas. O usuário reenvia a foto ou o áudio.
- Nada é gravado em dobro: os updates são processados um por vez, então um segundo toque só chega depois que a primeira gravação tirou a Confirmação do armazém.
