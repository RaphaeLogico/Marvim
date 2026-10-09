# 0001: Lembretes persistidos no Vault

Status: aceito (2026-10-09)

## Contexto

Os Lembretes precisam sobreviver a reinícios: o Marvim roda localmente e é iniciado à mão, então ficar desligado no horário de um Lembrete é o caso normal. Precisávamos de um lugar para guardar o texto, o horário, o estado e as tentativas de envio de cada Lembrete.

## Decisão

Cada Lembrete é uma nota Markdown em `Lembretes/` no Vault, com o estado no frontmatter (`status`, `remind_at`, `tentativas`, `proxima_tentativa`). O Vault é a fonte da verdade: o disparo relê a pasta a cada tick, e edições feitas à mão no Obsidian valem. As mudanças de estado são atômicas (arquivo temporário + `File.Replace`) e serializadas por um lock em memória, já que é um processo só.

A entrega é **pelo menos uma vez**: o bot envia e só depois grava `enviado`. Os Lembretes vencidos durante o downtime são enviados quando o bot volta, com o horário original indicado.

## Alternativas consideradas

- **SQLite:** daria transações e consultas por horário, mas criaria um segundo lugar de verdade, invisível no Obsidian, e uma dependência nova.
- **Arquivo JSON único:** reescrita do arquivo inteiro a cada mudança, sem nenhum ganho sobre uma nota por Lembrete e sem ser editável no Obsidian.

## Consequências

- Os Lembretes ficam visíveis e editáveis no Obsidian, com backup e sincronização junto com o Vault, sem dependência nova.
- Cada tick varre a pasta inteira. Para o volume pessoal esperado (dezenas a centenas de arquivos), isso é desprezível.
- Um arquivo editado à mão pode ficar inválido. Ele é ignorado com aviso no log, e os outros seguem.
- Uma queda entre o envio e a gravação de `enviado` gera um Lembrete duplicado, nunca um perdido.
- O bot nunca apaga Lembretes: os enviados e cancelados ficam como histórico até o usuário arquivá-los.
