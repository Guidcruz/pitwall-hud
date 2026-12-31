# Rótulos da lista de PCs no limite: "PC 1" a "PC 3" (2026-11-15)

Ajuste `ajuste/rotulos-pcs`.

- **O defeito:** no roteiro `tools/qa/activation.ps1`, caso `limit`, a lista "PCs ativados · 3 de 3"
  mostrava "PC 2", "PC 3" e "PC 4". A numeração dos outros PCs começava sempre em 2, como se este
  PC estivesse na lista; no limite ele não está, porque a ativação falhou.
- **A regra agora** (comentário em `ActivationPageViewModel.Refresh`): com este PC na lista, ele
  vem primeiro como "Este PC · <nome>" e conta como o 1, e os outros seguem de "PC 2"; sem ele, os
  outros começam em "PC 1". O caso com este PC na lista não mudou.
- **Testes:** dois em `ActivationPageTests`, um por caso. O do limite falhava antes ("PC 2", "PC 3",
  "PC 4") e passa agora.
- `docs/03` §3, item 6, descreve os rótulos.
- Falta rodar de novo o caso `limit` do `activation.ps1` na tela para ver "PC 1", "PC 2" e "PC 3".
