# Etapa 3 — Janela de overlay e modo edição (2026-10-08)

Migrada do `docs/08-roadmap-etapas.md` em 2026-11-02, sem reescrever.

_Conferido em 2026-10-08 com o `SdkSimulator` (monitor 5120×1440 + 1920×1080): posição padrão, arrastar com grade de 32 px, escala pelo canto, posição e escala salvas no perfil e restauradas ao reabrir. Overlay de teste = primeira versão do Standings (adianta parte da 5.1). Notas:_
- _3.3: o "painel flutuante" ficou na etiqueta do selecionado (escala 90/100/115%); monitor = arrastar para o outro monitor; snap = segurar Alt solta da grade. Overlays ainda não feitos aparecem como fantasma "Em breve"._
- _3.5: regras globais com padrão (esconder fora do carro, no replay e com o jogo fechado) e "Mostrar em" por overlay; edição na tela Overlays (4.3). Layout de VR fica para o futuro._
- _3.8: medido em 2026-10-08 com os **8 overlays ligados** ao mesmo tempo no `SdkSimulator` (Inputs a 60 Hz, Delta e Radar a 30 Hz, Mapa a 15 Hz, tabelas a 10 Hz, telemetria a 60 Hz): **CPU 0,30% do total** (4,8% de um núcleo, 16 núcleos) — dentro da meta, sem precisar das mitigações. RAM 191 MB de working set (153 MB privada), ainda acima da meta de 80 MB: investigar na 10.2. Com 1 overlay: CPU 0,03–0,09%, RAM 170 MB._
- _Falta conferir sobre o iRacing de verdade (borderless, sem roubar clique)._
