# CLAUDE.md: a montagem da corrida de conferência depois da L.19 (2026-11-17)

Branch `ajuste/claude-md-mostrar-em`, a partir da `main` em `210bfef`. Aprovado pelo Guilherme em 2026-11-17, caminho
leve (`/ajuste`), só de docs.

## O que mudou
- No `CLAUDE.md` (seção "Tela, jogo e ambiente de teste"), a montagem da corrida de conferência dizia "Mostrar em: sempre
  no carro", escolha que saiu com a L.19. Agora diz: "Mostrar em" com as três sessões marcadas (Treino · Quali ·
  Corrida) e o Radar em "Aparecer: Sempre". Nada mais do `CLAUDE.md` foi tocado.

## Conferido no roteiro (só leitura)
- `tools/qa/perf.ps1 -Profile all` grava `"showIn": "Practice, Qualify, Race"` nos 9 overlays e
  `"radar": { "appear": "Always" }`; com `-PrepareOnly`, o Radar sai como `{ "sound": false, "appear": "Always" }`.
  O perfil do roteiro já é o que o `CLAUDE.md` passa a descrever; o roteiro não mudou.
