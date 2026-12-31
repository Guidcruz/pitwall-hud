# Ajuste dos docs do processo (2026-11-03)

Ajuste de documentação (`ajuste/docs-processo`), decisões 12, 13 e 14 da auditoria geral de 2026-11-02, já aprovadas
pelo Guilherme. Só `docs/papeis.md`, `CLAUDE.md` e esta nota.

- **Caminho leve (D2):** a lista do que ele não toca saiu da tabela de `docs/papeis.md`; a fonte única é
  `.claude/skills/ajuste/SKILL.md`, para as duas não divergirem.
- **Orquestrador (D3, D4):** `docs/papeis.md` passa a dizer que ele avisa no chat qual pergunta vem (o `ask` ou o "Pode
  rodar?" do hook) e qual é a resposta esperada; o fechamento leva a palavra ao lado de cada emoji e a legenda embaixo
  da tabela.
- **Worktree de teste (D5):** o hook e o `settings.local.json` valem nas branches desta pasta; o
  `..\pitwall-hud-teste` não tem o `settings.local.json` (o git o ignora), então nunca se abre sessão do Claude Code
  nele. Entrou também no `CLAUDE.md`.
- **Merge local (D7):** o `CLAUDE.md` registra a segunda linha da mensagem, `-m "Ok do Guilherme em <data>, nesta
  conversa."`.
