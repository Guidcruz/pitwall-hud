# Posições padrão com os tamanhos reais: o roteiro de medição e a L.14 (2026-11-15)

Etapa nova, branch `etapa/posicoes-tamanhos-reais`, aprovada pelo Guilherme em 15/11, em duas fases: a fase 1 mediu e
investigou (só o roteiro), a fase 2 corrigiu o app. Abre e fecha a caixa L.14 no roadmap (medida na tela no fim do
dia), e a L.13 fecha junto.

## O problema
O Orquestrador rodou o `tools/qa/edit-mode.ps1` (com o "pode rodar") com o monitor de 1920×1080 como principal, num
perfil novo com os 9 overlays nas opções padrão e sem posição salva. A foto da grade mostrou duas sobreposições:
- **Standings × Delta:** o Standings tem 858×438 no exemplo do modo edição ("858×438 · 100%" no log), e a borda
  direita dele (~890) cruza o Delta, que começa em ~812. O `PlacementMath` e o `PlacementMathTests` contavam com 560.
- **Combustível × Relative:** o Combustível nasceu quase em cima do Relative, em x ~1500 a 1800. O Relative tem ~423
  de largura, e o `PlacementMath` contava com 352.

A L.13 (o Radar abaixo do Setores) funcionou.

## Fase 1: o roteiro
`tools/qa/edit-mode.ps1`, logo depois da foto `edit-1-grade`:
- uma linha por janela de overlay visível: o corpo (a janela menos a margem do modo edição, 14 dos lados e embaixo e
  34 em cima, como o `OverlayWindow.BodyOrigin`), em pixels físicos e em lógicos (como a etiqueta: a partir do canto
  da área útil), com a escala do Windows do monitor dela;
- a linha dos tamanhos de referência do `PlacementMath` (na fase 1, as medidas fixas antigas);
- os pares que se cruzam, com o retângulo em comum e a área. Numa tela de 1920×1080 lógicos ou mais, sobreposição é
  falha (`docs/04`, "Posições padrão").
- `-OnlyGrid`: abre a janela principal (em português), aperta "Modo edição" por UI Automation, minimiza a janela, tira
  a foto, lista e fecha. Não usa o mouse nem o teclado (o roteiro completo continua no Ctrl+Shift+E e no mouse).
- `-Scale 1.15`: grava essa escala nos 9 overlays do perfil (o perfil novo em tela alta, `docs/05` §5.23).
- O tipo do `Add-Type` passou de `Z40` para `Z44`: mudou de forma, e o `run-all.ps1` roda os roteiros na mesma sessão.
- Conferido sem abrir nada: `ParseFile` sem erro, nenhuma variável nem parâmetro de função com o nome de um parâmetro
  do roteiro, e as funções de lista e de cruzamento rodadas à parte com os números da foto. Commit `19c6c7a`.

## O que a leitura do código mostrou
**Por que o Combustível nascia em cima do Relative (1920×1080 a 100 %, área útil 1920×1032).** A conta era x = borda
direita − (32 + 352 × escala do Relative + 32) − largura do Combustível, y = 64. No `OverlayManager.Tick`, a janela
aparecia (`Show`, `UpdateLayout`) e era posicionada (`Place`) antes de o conteúdo ser ligado (`SetContentActive(true)`,
que faz o primeiro `Refresh`). Antes do primeiro `Refresh`, o `FuelView` está vazio: a raiz é um `Grid` com o
planejador, o completo e o compacto, os três recolhidos. A conta saía com largura 0: x = 1920 − 416 − 0 = **1504**. O
Relative (`MinWidth="338"`) era posicionado com 338, crescia e o `KeepInsideWorkArea` o empurrava até a borda.

**O que o `OverlayManager` sabia dos tamanhos:** do próprio overlay, o `BodySize` de antes do primeiro `Refresh`; dos
vizinhos, nada (só a escala, e as medidas fixas).

## A medição (Orquestrador, `19c6c7a`, 1920×1080 a 100 %)
| Overlay | 100 % | 115 % |
|---|---|---|
| Standings | (32, 64) 858×438 | 987×504 |
| Relative | (1477, 64) 443×314 | 509×361 |
| Inputs | (949, 901) 353×131 | 406×151 |
| Combustível | (1504, 64) 294×421 | 338×484 |
| Session | (32, 773) 286×259 | 329×298 |
| Delta | (817, 96) 286×90 | 329×103 |
| Radar | (845, 438) 230×213 | 264×245 |
| Mapa | (1581, 756) 307×212 | 353×244 |
| Setores | (882, 262) 333×164 | 383×189 |

Sobreposições a 100 %: Standings × Delta 73×90, Standings × Radar 45×64, Standings × Setores 8×164, Relative ×
Combustível 294×314; a 115 %, as mesmas, maiores. O Essencial (o padrão da introdução) também nascia com o
Combustível sobre o Relative, em qualquer tela. As posições confirmam a leitura: o Combustível em 1504 (medido com
0), o Relative colado na borda (1477 + 443 = 1920), e o Inputs, o Setores e o Session também medidos antes de
crescer (o Setores em 882 = centro de uma largura de 156; o Session e o Inputs empurrados para cima até a barra).

**Decisão do Guilherme (2026-11-15):** quando a primeira fila do Completo não cabe (1080p a 100 %), o app reorganiza:
o Combustível desce para baixo do Relative, o Mapa e os de baixo se acomodam onde houver espaço, o Delta continua no
centro, em cima; os três pacotes sem sobreposição em 1080p a 100 %.

## Fase 2: a correção (L.14)
- **Medir com o conteúdo** (`OverlayManager.Tick`): quem aparece agora é mostrado, ligado (`SetContentActive`) e só
  no fim do `Tick` posicionado, depois de um `UpdateLayout` de todos (`PlaceAll`). No modo edição todos aparecem no
  mesmo `Tick`, e cada um já vê o tamanho real dos outros. A troca de perfil (`ReloadProfile`) usa o mesmo caminho e
  ganhou o `UpdateLayout` que faltava depois de mudar a escala.
- **Tamanhos** (`OverlayManager.SizeOf`): o maior entre a referência × escala e o real, se o overlay está na tela com
  conteúdo (um fantasma não conta; a escala do Windows da janela é convertida para a do monitor). Nunca menos que a
  referência, porque fora do modo edição o conteúdo cresce depois. No `PlacementMath`, tamanho 0 do próprio overlay
  vale a referência, e o overlay fica encostado no canto do lugar reservado (os do centro, no centro).
- **A regra** (`PlacementMath.DefaultLayout`, `docs/05` §5.23): cada overlay, na ordem Standings, Relative,
  Combustível, Session, Mapa, Delta, Setores, Inputs, Radar, tem um ponto preferido (os cantos e o centro de antes); o
  Combustível fica ao lado do Relative se a primeira fila (32 + Standings + 16 + o maior entre Delta e Setores + 16 +
  Combustível + 32 + Relative + 32) cabe, e embaixo dele se não cabe. Quem, no ponto preferido, cobre um dos de antes
  (ou fica a menos de 16 dele) vai para o lugar livre mais perto, entre o ponto e os encostados com 16 de vão nas
  bordas dos de antes; sem lugar livre, fica no ponto. O lugar do Inputs cabe as três partes do Inputs separado, que
  ficam lado a lado, centradas nele. Todos entram na conta, ligados ou não.
- **Por que o lugar livre mais perto, e não regras por overlay:** com regras fixas, o Delta e o Setores em 1080p a
  115 %, o Combustível do apoiador com a estratégia (730 de altura, não cabe embaixo do Relative) e o Mapa em 2560×1440
  a 125 % pediam casos próprios. A busca resolve todos com a mesma regra e cabe num teste.
- **Resultado em 1080p a 100 %** (teste): Combustível (1594, 394) embaixo do Relative (1445, 64); Mapa (1271, 756) à
  esquerda do Combustível; Delta (906, 96) e Setores (906, 202) logo à direita do Standings (o centro exato, 817,
  cobriria o Standings); Radar (906, 409); Inputs (783, 837); nada sobreposto. No ultrawide a 115 % a fila cabe e
  tudo fica como antes, com os tamanhos novos (tabela no `docs/05` §5.23).
- **O que cabe** (testes `New_profile_does_not_overlap` e `Narrow_screens_keep_the_small_packs`): os três pacotes,
  também com o Inputs separado, sem sobreposição e com 16 px lógicos de vão em 1920×1080 a 100 % (barra embaixo ou à
  esquerda, e com os overlays a 115 %), 2560×1440 a 100 % e a 125 %, 5120×1440 a 115 % e 3840×2160 a 150 %. Em
  1080p a 125 %, o Mínimo e o Essencial; em 1366×768 e 1080p a 150 %, só o Mínimo (antes da L.14 o Essencial cabia
  nelas com os tamanhos antigos; com os medidos, o Combustível não cabe embaixo nem ao lado do Relative em 1366×768,
  e em 1080p a 150 % o Standings e o Relative já se cobrem). O `docs/04` e o `docs/11` foram corrigidos.
- **Em 1080p com os overlays a 115 %** (só pelo `-Scale`: um perfil novo em 1080p nasce a 100 %), nada se cobre,
  mas o Delta não cabe entre o Standings e o Relative com 16 de vão (falta 1 px) e desce para embaixo do Relative;
  o Setores e o Radar vão para baixo do Standings.
- **Testes novos ou reescritos** (`PlacementMathTests`, 265 no projeto): referência = medidos, posições exatas em
  1080p e no ultrawide, o Combustível medido vazio (regressão: com o código antigo dava (1504, 64) contra (1210, 64)
  com a largura certa), a fila que não cabe (1080p e 2560×1440 a 125 %, que não cabe por 8 px) e a que cabe, os
  vizinhos reais empurrando o Combustível e o Setores, o Combustível do apoiador em 1080p, e o que cabe nas telas
  menores. Saíram `On_narrow_screens_only_the_center_crosses_the_fuel`, `Radar_stays_in_the_center_below_the_sectors`
  e `Fixed_offsets_follow_the_neighbor_scale`, da regra antiga.
- **Fica para a tela:** o `edit-mode.ps1 -OnlyGrid` em 1080p a 100 % e com `-Scale 1.15` (0 sobreposições e as
  posições da tabela, com 1 ou 2 px de diferença se o tamanho real mudar), e de preferência no ultrawide. O modo
  completo do roteiro também deve voltar a OK: o arrasto do Standings até o Relative continua o mesmo.

## Revisão do `1fdf1eb` (APROVADO, 2 DEVE e 3 NIT)
- **O fantasma do Delta cobria o Setores** no modo edição com o Delta desligado (Mínimo, Essencial): o `SizeOf` não
  conta o fantasma e usa a referência do Delta (286×90), mas o fantasma tinha 286×150; a conta do próprio Delta
  reservava 150 e o Setores, que via 90, nascia 44 px dentro dele em 1080p (53 no ultrawide a 115 %). Na `main` não
  acontecia. Correção (a opção b da revisão): os tamanhos dos fantasmas foram para uma tabela no `PlacementMath`
  (`GhostSize`, que o `App.xaml.cs` usa no registro) e nenhum passa da referência. Três passavam: o Delta (150 → 90
  de altura), o Radar (220 → 213) e o Inputs (370 → 353 de largura). Nenhum precisava ser maior: o fantasma só mostra
  o nome e "Desligado"/"Em breve", e 90 de altura cabe as duas linhas. A posição de um continua sem depender de quais
  estão ligados. Testes novos: `Ghosts_fit_in_the_reference_sizes` (todos) e `Ghosts_do_not_overlap_the_neighbors`
  (o fantasma do Delta e o Setores pela referência, e todos como fantasma, em 1080p a 100 % e no ultrawide a 115 %);
  com o fantasma antigo do Delta os três casos falham, com o novo passam.
- **`docs/04`:** 1920×1080 a 125 % dá 1536×816 lógicos úteis (1080 / 1,25 − 48), não 768.
- **NITs:** o `LayoutOrder` público, que ninguém usava, saiu, e o comentário do `DefaultLayout` diz a ordem; o
  comentário do desempate do lugar livre descreve a ordem real dos candidatos (os y por fora: o preferido e, para
  cada um já posto, logo abaixo e logo acima; os x por dentro: o preferido e logo à direita e logo à esquerda; no
  empate fica o primeiro); e o próprio overlay passa pela mesma conversão de escala do Windows que os vizinhos
  (`InMonitorPixels`: medida da janela × escala do monitor de destino ÷ escala da janela).

## Medição na tela (Orquestrador, `1b8aaab`, com o "pode rodar" do Guilherme)
`tools/qa/edit-mode.ps1 -OnlyGrid`, três rodadas, todas com "sobreposições: 0 · RESULTADO: OK":
- **1920×1080 como principal, overlays a 100 %:** as posições batem com a tabela do `docs/05` §5.23 (teste
  `Positions_on_1080p_at_100_percent`), menos o Inputs, em (780, 837) contra (783, 837).
- **1920×1080, overlays a 115 %** (`-Scale 1.15`).
- **5120×1440 como principal, overlays a 115 %:** as posições batem exatamente com
  `Positions_on_the_ultrawide_at_115_percent`, com o Combustível em (4209, 64), ao lado do Relative.

Fotos em `%TEMP%\pitwall-qa-shots\l14-100\`, `l14-115\` e `l14-uw\`. Com isso a L.14 fecha, e a L.13 (o Radar abaixo
do Setores) fica conferida junto.

**Os 3 px do Inputs:** o lugar do Inputs tem a largura das três partes do Inputs separado lado a lado (230 + 10 + 80
+ 10 + 90 = 420), centrado na tela: x = (1920 − 420) / 2 = 750. O Inputs fica centrado nesse lugar, então x = 750 +
(420 − largura) / 2. Com a referência (353) dá 783; os 780 medidos correspondem a uma largura real de 359 ou 360,
que vale porque a conta usa o maior entre o real e a referência. A largura real do Inputs na tela é uns 6 px maior que
a medida da fase 1 (353). A conferir na lista da rodada (a linha do `inputs`); o código não muda: o Inputs continua
centrado e a 16 ou mais de todos.
