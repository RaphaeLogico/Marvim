# 05: Cancelar um Lembrete

**What to build:** O botão `Cancelar` da confirmação passa a funcionar enquanto o Lembrete está `aguardando_horario` ou `pendente`. Cliques velhos recebem um toast, e um cancelamento concorrente com o disparo termina sempre num estado válido. Ver `../spec.md`, "Cancelar", "Cliques velhos e duplos" e "Concorrência".

**Blocked by:** 03

**Status:** ready-for-agent

- [ ] `Cancelar` num Lembrete `aguardando_horario` ou `pendente` grava `status: cancelado` e edita a mensagem para "❌ Lembrete cancelado", sem botões
- [ ] `Cancelar` num Lembrete `enviado` responde "Esse Lembrete já foi enviado". Num já `cancelado`, responde "Esse Lembrete já foi cancelado". Num inexistente, responde "Esse Lembrete não existe mais". Nenhum desses casos muda o Vault
- [ ] O bot nunca apaga o arquivo do Lembrete
- [ ] Testes do handler: `Cancelar` em cada estado
- [ ] Teste de concorrência: tick e `Cancelar` ao mesmo tempo sobre o mesmo Lembrete, e o arquivo termina `enviado` ou `cancelado`, com frontmatter íntegro
