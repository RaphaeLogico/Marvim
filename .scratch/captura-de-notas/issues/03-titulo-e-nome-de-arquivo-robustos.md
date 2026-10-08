# 03: Título e nome de arquivo robustos

**What to build:** Qualquer mensagem de texto gera um nome de arquivo válido no Windows e seguro para wikilinks no Obsidian, e uma Nota nunca sobrescreve outra. Ver `../spec.md`.

**Blocked by:** 01

**Status:** ready-for-agent

- [ ] Os caracteres `\ / : * ? " < > | # ^ [ ]` e de controle são removidos do título
- [ ] O título é cortado em 60 caracteres depois de sanitizar e aparar os espaços
- [ ] Mensagens com menos de 3 palavras usam as palavras que tiverem
- [ ] Um título vazio depois da sanitização gera `yyyy-MM-dd HHmm.md`
- [ ] Colisões de nome recebem ` (2)`, ` (3)`… antes da extensão
- [ ] Testes do handler cobrindo cada caso, inclusive uma URL longa como primeira palavra
