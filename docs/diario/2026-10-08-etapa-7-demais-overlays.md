# Etapa 7 — Demais overlays (2026-10-08)

Migrada do `docs/08-roadmap-etapas.md` em 2026-11-02, sem reescrever.

_Andamento (2026-10-08): os 5 overlays prontos, com `*Settings` no perfil e os padrões dos mockups; conferidos na tela com o `SdkSimulator` (que agora publica vento, direção do carro, volante, ABS, deltas do jogo e carro ao lado). Cálculos no Core com testes: unidades (5.18), tendência da pista (5.13), vento relativo (5.14), perfil de volta, melhor da classe e setores (5.12), radar (5.16), traçado e pit lane (5.15). Configurações › Unidades já ficam no `settings.json` (a tela vem na 4.4). Notas:_
- _7.1: gráfico desenhado direto (sem elementos por ponto) a 30/60 Hz pelo quadro da tela; a luz de TC fica escondida até o jogo informar a atuação (`docs/06`)._
- _7.3: setores de 3 partes iguais; os da volta anterior ficam esmaecidos até serem substituídos. "Melhor da classe" usa o perfil a cada 1% da volta mais rápida da classe que o app viu, ajustado para o tempo oficial._
- _7.4: "Mostrar só com carro ao lado" é o "Mostrar em: Só com carros próximos" (some 1 s depois); Inputs e Radar só aparecem com você ao volante (`docs/11`, corrida de equipe). O jogo só diz os lados; a posição de cada carro na vista de cima vem da distância pela pista. Aviso sonoro: bipe curto gerado na memória._
- _7.5: traçado salvo em `data/track-maps/<pista-config>.json`; pit lane gravado na primeira passagem completa pelo pit (entrando da pista), ancorado no traçado nas duas pontas._
- _7.6 depende dos componentes da Etapa 4.2, como as telas 5.5 e 6.4._
