# 09: Recibo em PDF (cupom digital)

**What to build:** o `/recibo` aceita também um PDF (o cupom digital do supermercado, por exemplo o do Continente), além da foto. O fluxo é o mesmo do Recibo por foto (prévia, Confirmar, bloco `## Recibos`); só mudam o tipo aceito, a extensão do Anexo e o que vai para a IA. Pedido do usuário em 2026-10-15; sem grill, as decisões abaixo foram confirmadas numa conversa curta.

**Status:** needs-triage

- [x] Um documento `application/pdf` com a legenda `/recibo` ou `/recibo /mes` (ou em resposta à pergunta do `/recibo` sem foto) segue o caminho do Recibo
- [x] O PDF vai para `Anexos/Recibo <data>.pdf` só depois de lido com sucesso, e a Conciliação embute `![[Anexos/Recibo <data>.pdf]]` no bloco `## Recibos` (o Obsidian mostra o PDF dentro da nota)
- [x] Um PDF sem a legenda `/recibo` responde como mandar (`PdfSemLegendaReply`) e não baixa nem grava nada
- [x] A porta `ILeitorDeRecibos` ganha `AceitaPdf`; o Gemini lê (`application/pdf` na mesma chamada da imagem) e o adapter da OpenAI não: nesse caso, a resposta é `PdfNaoSuportadoReply`, dada antes de baixar o arquivo
- [x] O prompt do Recibo diz "foto ou PDF (cupão digital)"
- [x] "Trocar lista" relê o PDF com o tipo certo (`MimeTypeFor(".pdf")`)
- [x] Testes: o handler (com a legenda, `/mes`, sem legenda, leitor sem PDF, ilegível, grande demais, nome sem extensão, trocar lista, bloco no Obsidian), o corpo enviado ao Gemini e a declaração da OpenAI

## Comments

Concluída. Decisões e pontos que valem registro:
- **O PDF inteiro vai para a IA**, sem separar páginas: um cupom digital tem 1 ou 2 páginas. O limite de 20 MB do Telegram e o de imagem do Marvim valem também para ele.
- **Obsidian:** o link do bloco `## Recibos` já era um embed (`![[...]]`), então o PDF aparece incorporado, no visualizador de PDF do Obsidian. Não pus `#height=` nem `#page=` no link.
- **Não validado com a API de verdade:** que o Gemini lê bem o PDF do Continente (e os de outros mercados) só aparece usando. Se errar nesses PDFs, a alternativa é ler o texto embutido do PDF sem IA, o que seria outro ticket.
- A mensagem de "grande demais" continua falando em "Imagem" (é a mesma constante da foto).
