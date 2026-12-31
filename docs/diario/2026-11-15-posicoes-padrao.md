# Posições padrão: o Radar abaixo do Setores (2026-11-15)

Branch `etapa/posicoes-padrao`. Caixa L.13 do roadmap, que saiu da revisão da L.12
([nota](2026-11-15-overlays-visual.md), "Ajustes da revisão", B1): em 1080p a 100 %, no pacote Completo, o Setores
(embaixo do Delta) cobria 12 px do Radar (no centro), e o teste de 1080p não incluía o Setores. Linha nova no
`docs/decisoes.md`.

## O que estava errado (antes de mexer)
Simulei as posições padrão nas telas pedidas, com os tamanhos do teste de 1080p (Standings 560×400 com 3 classes,
Relative 352×330, Inputs 370×125, Combustível 290×730 com a estratégia, Session 286×200, Delta 286×150, Radar 230×220,
Mapa 307×212, Setores 330×160) e a escala inicial de cada tela (docs/05 §5.23):
- **1920×1080 a 100 %:** só o Radar e o Setores, 16 px (12 com a barra de tarefas de 40 px), como a L.13 dizia.
- **1920×1080 a 125 % (1536×816 lógicos úteis):** além do Setores, o Radar cobria o Combustível, **também no Essencial**,
  o padrão da introdução. No Completo, o Delta, o Setores e o Inputs cruzavam a coluna do Combustível.
- **1366×768:** no Essencial, o Radar cobria o Standings e o Combustível; no Completo, quase tudo no centro.
- **2560×1440 (100 % e 125 %), 3840×2160 a 150 %, 5120×1440:** nada se cobria.

## A regra escolhida
- **O Setores não mudou** (embaixo do Delta, 16 de vão). Ao lado do Delta ele cobriria o Combustível (à direita) ou o
  Standings (à esquerda) já em 1080p; embaixo do Radar, ficaria longe do Delta.
- **O Radar fica no centro, mas nunca acima do Setores**: topo = o maior entre o centro e 16 abaixo do Setores. Em 1080p
  a 100 % ele desce 32 px (de y 406 para 438); com ~1100 px lógicos úteis ou mais (2560×1440 a 125 % para cima) o centro
  já fica abaixo e nada muda.
- **Tela estreita:** se no centro ele cruzaria a coluna do Combustível, vai para a esquerda dela (16 de vão) e, se aí
  cobriria o Standings, desce até 16 abaixo dele. Só acontece em 1920×1080 a 125 % e em 1366×768 entre as telas pedidas.
- **Garantia** (testes): o Mínimo e o Essencial nunca nascem sobrepostos com pelo menos 1366×720 px lógicos úteis em tela deitada (1366×768 a 100 %, 1920×1080 até 125 %); abaixo disso (1920×1080 a 150 %, 1280×672 lógicos úteis) e em monitor em pé o Standings encosta no Combustível; o Completo, também com o Inputs separado, de 1920×1080 a 100 % para cima, em tela
  deitada, com a barra embaixo ou à esquerda. (Ajuste da revisão: a primeira versão dizia "de 1366×768 em diante", amplo
  demais.)
- **Quando o Completo não cabe** (1920×1080 a 125 %, 1366×768): a coluna do Combustível (290 de largura, até 730 de
  altura) e o Standings (560) não deixam espaço no centro, e não há arranjo com os cantos de sempre que caiba (conferi
  pela área: em 1536×816 o centro fica com ~210 px de largura, menos que o Delta (286)). Só os do centro (Delta, Setores, Inputs
  e as partes) cruzam o Combustível ou o Radar; em 1366×768 o Standings também cobre o Session, o Delta e o Setores. A
  pessoa arruma no modo edição. Sem estar nos testes, o mesmo vale para telas com menos de ~1740 px lógicos de largura
  (1600×900, 1680×1050: lá o Delta e o Setores cruzam o Combustível).

| Tela | Área útil lógica | Escala | Radar antes | Radar agora | Delta | Setores |
|---|---|---|---|---|---|---|
| 1366×768 a 100 % | 1366×720 | 100 % | (568, 250) | (414, 480) | (540, 96) | (518, 262) |
| 1920×1080 a 125 % | 1536×816 | 100 % | (653, 298) | (584, 480); físicos (730, 600) | (625, 96) | (603, 262) |
| 1920×1080 a 100 % | 1920×1032 | 100 % | (845, 406) | (845, 438) | (817, 96) | (795, 262) |
| 2560×1440 a 125 % | 2048×1104 | 100 % | (909, 442) | igual | (881, 96) | (859, 262) |
| 2560×1440 a 100 % e 3840×2160 a 150 % | 2560×1392 | 115 % | (1148, 569) | igual | (1115, 96) | (1090, 284) |
| 5120×1440 a 100 % | 5120×1392 | 115 % | (2428, 569) | igual | (2395, 96) | (2370, 284) |

(Canto de cima à esquerda, em pixels lógicos a partir da área útil, barra de tarefas de 48 px lógicos embaixo.)

## Código
- `PlacementMath.DefaultPosition` recebe a escala de cada overlay (`Func<string, double>`) no lugar da escala de um só
  vizinho: o Radar depende do Delta, do Setores, do Relative, do Combustível e do Standings. O `NeighborOf` saiu; o
  `OverlayManager` passa o `ScaleOf` dele (a escala da janela, que no modo edição já tem o que ainda não foi gravado).
  As medidas reservadas para os vizinhos (352, 290, 560×400, 150, 160) viraram constantes com nome.
- `PlacementMath.SavedPosition`: a decisão "posição salva vale, senão a padrão" saiu do `OverlayManager.Place` para uma
  função testável. Posição salva não muda; só perfil novo, overlay que nunca passou pelo modo edição e o "Padrão" usam a
  posição padrão nova.
- Regra 6: nada por quadro; a conta roda só ao posicionar (primeira vez que o overlay aparece e o "Padrão").

## Testes (`PlacementMathTests`)
- `Default_positions_do_not_overlap_on_1080p` com o Setores.
- `New_profile_does_not_overlap`: 8 telas (as 7 pedidas e 1080p com a barra do Windows 10 à esquerda), escala inicial de
  cada uma, os 9 overlays e as 3 partes do Inputs separado; Mínimo e Essencial sempre, Completo (com o Inputs inteiro e
  separado) onde cabe; tudo dentro da área útil; os vãos de 32 (Combustível e Relative), 16 (Delta e Setores) e o Radar
  pelo menos 16 abaixo do Setores. Substitui o `New_profile_at_115_percent_does_not_overlap_in_any_pack`.
- `On_narrow_screens_only_the_center_crosses_the_fuel`: a posição do Radar em 1366×768 e 1080p a 125 % e a regra de
  quem pode se cobrir no Completo.
- `Radar_stays_in_the_center_below_the_sectors`: os números da tabela (1080p, ultrawide, 1440p a 125 %) e o Radar a
  100 % com os vizinhos a 115 % (o "Padrão").
- `Saved_positions_do_not_follow_the_defaults`: um Radar salvo no centro antigo de 1080p fica lá.
- `Fixed_offsets_follow_the_neighbor_scale`: o mesmo de antes com a escala de cada vizinho.
- Conferido: com o Radar no centro, como antes, 9 desses casos falham; com a regra nova, os 31 do arquivo passam.

## Falta
- **Na tela** (sem "pode rodar" nesta branch): o modo edição de um perfil novo com o Completo. No ultrawide nada muda
  (de ~1100 px lógicos úteis para cima o Radar continua no centro); a mudança só aparece com o monitor de 1080p como
  principal. O `edit-mode.ps1` tira a foto da tela inteira com os 9 ligados no modo edição ("edit-1-grade"), mas grava o
  perfil a 100 %, e não a 115 % de um perfil novo no ultrawide, e segue arrastando o Standings. Faltaria nele um
  parâmetro de escala (`-Scale 1.15`) e um modo que pare depois da primeira foto, listando o retângulo de cada janela.
- **Fora desta caixa:** em telas com menos de ~1740 px lógicos de largura o Completo não cabe; uma ideia é a introdução
  sugerir o Essencial nessas telas. Fica como proposta.
- **Proposta para depois (achada na revisão):** abaixo de 1366×720 px lógicos úteis e em monitor em pé, nem o Essencial
  cabe sem se cobrir. Em 1920×1080 a 150 % (1280×672 lógicos úteis) o Standings cruza o Combustível em 27 px e o Radar,
  levado pelo `Clamp` para y = 678, cruza o Standings; num monitor em pé de 1440×2560 a 115 % o Standings cobre o
  Combustível. Os dois casos já aconteciam na `main`. Uma regra para essas telas (o Combustível embaixo do Relative, ou
  o Standings menor) fica para outra caixa.
