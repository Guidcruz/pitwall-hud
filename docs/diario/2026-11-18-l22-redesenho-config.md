# L.22 Redesenho, as telas de configurar os 9 overlays (2026-11-18)

Branch `etapa/l22-redesenho-config`, a partir da `main` em `cbe06bd` (com a L.21). Aprovado pelo Guilherme em 18/11 ("pode
começar a L.22"). Caminho completo (revisor, testador, teste na tela). Especificação: `docs/03` §9, `docs/04`, `docs/02`
(componentes 2, 14 e 16, a exceção dos 44 px), `docs/09` ("Textos novos do redesenho") e o canvas em
`design/mockups/redesenho-2026-11-18/` (`Config-Standings`, `Config-Radar`, `Config-Mapa`). Nada rodou na tela (sem "pode
rodar").

## O que mudou
- **Esqueleto comum nos 9** (`OverlayConfigPage.xaml`, `OverlayConfigViewModel`): a barra do overlay de 60 px, o trilho
  de seções de 188 px ("SEÇÕES", título, resumo de uma linha, "N alteradas" no acento; no pé, "As mudanças valem na hora,
  também no overlay sobre o jogo."), uma seção aberta por vez no painel de 440 px (cabeçalho de 56 px com o título, o
  resumo quando cabe e "Restaurar esta seção"; corpo com rolagem própria) e a prévia sempre à direita. Sem abas e sem
  "Abrir tudo / Fechar tudo": os grupos recolhíveis do Standings, do Relative e do Combustível e os do modelo genérico
  viraram seções (`ConfigSection`, `ConfigGroup`). Os itens do trilho são RadioButtons com o título como nome (o UI
  Automation seleciona pelo `Select`).
- **Barra do overlay:** "← Overlays" / o nome num seletor que lista os 9 e abre a tela do outro ("Trocar de overlay"), a
  chave Ligado/Desligado (liga como o cartão), o selo da L.21 e, à direita, "3 opções alteradas · padrão do pacote
  **Essencial**" e "Restaurar padrão ▾". O perfil não aparece (está na barra do app, `docs/03` §9).
- **"Quando aparece" igual nos 9** (`WhenSection.xaml`): passo 1, "Mostrar em · em quais sessões", com os três cartões de
  marcar de 40 px e "O warmup conta como treino."; a linha das regras automáticas com "Ver regras" (volta para a tela
  Overlays); "Atalho para ligar e desligar", que regrava ali mesmo, como em "Atalhos globais" (`HotkeyInput` lê a tecla;
  os atalhos globais ficam suspensos enquanto grava).
- **Radar** (`RadarAppearStep`): o "Aparecer" saiu de Avisos e é o passo 2, "dentro dessas sessões", com os três cartões
  e a Distância (2/3/5 carros e os metros, `Radar.ApproachMeters`) dentro do cartão "Com carro chegando" marcado; em cima,
  a caixa **Resultado**, com a frase dos três modos.
- **Mapa:** a seção Visão tem os dois cartões com o desenho do canvas, "Opções de {visão}" só da escolhida (Próximas
  curvas: Alcance, Forma, Carro ao lado na borda; Pista inteira: Rotação) e a nota das guardadas; em Carros e marcas, o
  "Destacar você" e o "Perto de mim" só aparecem na Pista inteira. O valor guardado não se perde (`StoredText`).
- **Os 6 sem desenho:** seções pelos grupos de `docs/04`, depois "Quando aparece" e "Aparência" (lista em `docs/03` §9).
  O Layout do Sessão foi para a Aparência. Na Aparência do Standings saíram a taxa de atualização própria e as linhas só
  de leitura "Treino / quali ordenam por", "Cores de classe" e "Fonte" (`docs/04` §1).
- **"N alteradas" e "Restaurar esta seção"** em `PitWall.Settings` (`OptionSections`, `OptionChanges`, sem WPF): cada
  seção lista as opções pelo caminho no JSON do perfil, e a conta compara com o padrão do pacote (`PackDefaults`). O
  "Restaurar esta seção" volta só essas opções; o "Restaurar este overlay" do menu faz o mesmo de antes.
- **O "?" e a prévia:** um "?" aberto por vez; embaixo da prévia, "{opção}: a opção com o "?" aberto". No Standings a
  coluna fica marcada por uma faixa no acento, pela posição de verdade (`StandingsLayout.Span`, acompanhando a ordem das
  colunas); nos outros, a prévia inteira ganha a moldura no acento.
- **Componente 2** (`Styles.xaml`): linha de 32 px, caixa de 16 px (`CheckOption`), "?" de 26 px (`HelpButton`); a linha
  com o "?" aberto ganha `surface-2` e a borda `acc-bd2`. Estilos novos: `SectionRailItem`, `StepNumber`, `MarkCard`,
  `RadioOption`, `BarMenuButton`, `Button.Section`. Saiu o `TabPill`.
- **Negrito nos textos** (`Emphasis`, `PitWall.UI`): o trecho entre `**` no `.resx` sai em 600. **Resumo que só aparece
  inteiro** (`FitOrHide`): o do cabeçalho da seção fica invisível quando não cabe (o trilho o mostra inteiro).
- **Desempenho:** nada no caminho de 60 Hz nem nos overlays (o `Span` só roda com um "?" aberto); nenhum timer novo; a
  tela fechada não refaz nada a cada mudança do perfil (antes refazia).
- **Textos:** detalhe em `docs/09`, "Na L.22": 66 chaves novas, as que mudaram e as 47 que saíram.

## Decisões da implementação (`docs/03` §9, "Como ficou na L.22")
Confirmadas pelo Guilherme em 18/11 ("recomendados"):
1. As seções dos 6 overlays sem desenho (e o Layout do Sessão na Aparência).
2. Ao entrar, a primeira seção; depois, a última aberta enquanto o app está aberto.
3. "N alteradas" sem pacote contra os padrões de fábrica ("padrão de fábrica" na barra); a escala, o atalho e a parada
   obrigatória não contam; uma lista conta como uma opção; no Mapa, com a correção da revisão (abaixo).
4. "Restaurar padrão ▾" com dois itens: "Restaurar este overlay" (com confirmação) e "Restaurar a seção {aberta}".
5. As frases da caixa Resultado para "Sempre" e "Com carro ao lado" (`docs/09`).
6. Os cartões Treino · Quali · Corrida com o texto em 13 px (14 no canvas), para o "Clasificación" caber.

Seguem o `docs/` (regra 8), corrigidos na revisão: o resumo de cada seção numa linha (`docs/02`, componente 14) e a
Aparência do Standings sem a taxa própria (`docs/04` §1). O que ficou de fora do `docs/03` §9 vai para a L.24.

## Testes novos
- `PitWall.Settings.Tests` · `OptionChangesTests` (34 casos): todo caminho existe no perfil; as seções terminam em
  "Quando aparece" e "Aparência"; perfil novo de cada pacote sem nada alterado; colunas e formatos contados um a um (as
  "2 alteradas" do canvas); o Completo como referência do perfil Completo; listas contam como uma; o Aparecer do Radar em
  "Quando aparece"; opacidade conta e escala e posição não; a Visão do Mapa conta as duas visões; restaurar uma seção
  deixa as outras, a escala e o pacote; restaurar sem mudança devolve o mesmo JSON; a parada obrigatória fica.
- `PitWall.App.Tests` · `ConfigPagesTests` (66 casos): as seções de cada um na ordem de `OptionSections`, com a primeira
  aberta; os resumos de uma linha do Standings, do Radar e do Mapa nos três idiomas; todo resumo preenchido nos
  9 e nos três idiomas; "N alteradas" no trilho e na barra e o "Restaurar esta seção" pela tela; o perfil sem pacote;
  a caixa Resultado (três modos, três idiomas); o passo 2 grava e esconde a Distância; as opções guardadas do Mapa nos
  três idiomas; o Mapa mostra só as da visão escolhida; o atalho regravado (e o Esc); um "?" por vez; a faixa da coluna
  do Standings; o seletor dos 9 e a chave; o texto do menu "Restaurar padrão"; `Emphasis` e `HotkeyInput`.
- `PitWall.App.Tests` · `ConfigPageLayoutTests` (33 casos): a tela de verdade (XAML, tema e fontes do app) medida sem
  janela a 1440×810 menos a moldura do Windows 11 a 100 % e o trilho de ícones, nos 9 e nos três idiomas (pacote
  Completo), e de novo para o Standings, o Radar e o Mapa com apoiador e opções alteradas: a barra numa linha, o trilho
  sem rolar e cada seção dentro do painel, sem nada recortado (o recorte do layout, `GetLayoutClip`, e o "…") nem mais
  largo que ele; a prova de que a medida pega um texto recortado, a barra apertada e o trilho rolando; o resumo do
  cabeçalho aparece quando cabe e some quando não.
- `PitWall.Overlays.Tests` · `StandingsLayoutSpanTests` (2): onde fica cada coluna na linha.

## Números (medida sem janela, a 1440×810)
- Área da tela: 1368×715 px; a seção tem 599 px de altura útil.
- Barra do overlay: de 727 px (Delta, inglês) a 970 px (Combustível, espanhol), em 1328.
- Trilho: de 228 px (4 seções) a 418 px (Standings e Relative, espanhol), em 560: nenhum rola.
- Seção mais alta de cada um (pacote Completo; as que passam de 599 px rolam dentro do painel): Standings, Colunas, 1675
  a 1715 px; Relative, Informações, 957; Combustível, Estratégia, 511 a 520; Inputs, Gráfico e barras, 480; Sessão,
  Itens, 430; Delta, Referência e escala, 284 a 314; Radar, Quando aparece, 599 (cabe exato em pt e en) e 629 em
  espanhol (rola 30 px); Mapa, Visão, 582 a 610; Setores, Aparência, 254.
- O que não deu para medir sem janela: a escala do Windows acima de 100 % e outra moldura (NIT 7 da L.21), o foco de
  teclado e o leitor de tela, os menus (Popup, fora da árvore medida), a prévia (cada overlay tem os testes dele) e a
  faixa da coluna sobre a prévia desenhada.

## Roteiro
- `tools/qa/app-screens.ps1 -Case pages`: em cada "Configurar →", confere o trilho com "Quando aparece" e "Aparência" e
  sem "Abrir tudo", abre "Quando aparece" pelo trilho (Select) e fotografa as três caixas; no Radar, o passo 2 com as três
  escolhas e a caixa "Resultado"; no Standings (achado pela seção Classes), o caso da última marcada. Sintaxe conferida
  com o `Parser.ParseFile`, BOM mantido; não rodou. O roteiro só clica em "Configurar →" e "← Overlays"; "Enviar" aparece
  só nos casos de feedback de antes (porta 1 ou servidor falso), não no `pages`.

## Pendências e fora do escopo
- **L.24** (decisão do Guilherme de 18/11): o "alterada" em cada opção, o seletor de Sessão da prévia, a sequência do
  Radar na prévia, o "Caber · 82% / Tamanho real" do Standings e o botão de formato na linha.
- O desenho exato da parte de cada item na prévia fora do Standings (os outros marcam a prévia inteira).
- O pedido falava em "Perfil: X" na barra do overlay; o `docs/03` §9 diz que o perfil não aparece ali (está na barra do
  app). Ficou como o `docs/` (regra 8); se for para mostrar, é uma linha.
- Teste na tela: roteiro no relatório ao Orquestrador.

## Correções da revisão (segundo commit, depois do merge da `main` em `dbb9558`)
- **O atalho regravado passa a valer na hora** (BLOQUEIA 1): grava no perfil antes de parar a gravação, porque o
  `Resume()` registra os atalhos globais lendo o perfil (também no Backspace). Teste com um gravador falso que lê o perfil
  no `Resume()`; com a ordem antiga, ele falha (conferido: 2 falhas).
- **A gravação para** ao abrir outra seção (DEVE 2) e, nas duas telas (Overlays e configurar), quando a janela principal
  perde o foco ou some (DEVE 3; `HotkeyRecordingGuard`, ligado no `Deactivated` e no `IsVisibleChanged`). O
  `FakeHotkeys` conta o `Resume`. A tela Overlays passou a usar o `HotkeyInput` (NIT).
- **Mapa** (DEVE 7): o "Destacar você" e o "Perto de mim" contam e voltam na Visão; em Carros e marcas o "Perto de mim"
  vale como "Todos" e não conta. A conta ganhou o caminho com o valor ("map.filter@Near" e "map.filter!Near").
- **Resumo numa linha** no trilho, com os 1 ou 2 valores mais importantes; o teste de layout exige a linha. O resumo mais
  largo tem 124 px dos 146 da linha (Mapa e Standings, em espanhol e português).
- **Standings:** sem a taxa própria e sem a linha "Fonte" na Aparência (`docs/04` §1); `standings.refreshHz` fica na lista
  `OptionSections.NotOnScreen`, com o motivo.
- **NITs:** a chave Ligado/Desligado mexida de verdade no teste (`EnableOverlay` substituível); no "Sempre" do Radar, o
  resumo de "Quando aparece" diz só as sessões; os "?" dos passos 1 e 2 entram na regra de um por vez; o trilho tem
  `AutomationProperties.HelpText` com o resumo e o "N alteradas"; um teste-guarda confere que toda opção dos `*Settings`
  está numa seção ou em `NotOnScreen` (com `fuel.refreshHz`, `fuel.mandatoryStopBySeries` e `map.aheadOrDefault`, que é
  um valor calculado gravado junto); o `docs/09` diz quantas chaves entraram e saíram.
- Datas corrigidas para 2026-11-18 (a nota foi renomeada).
- Segunda revisão (aprovada com 1 DEVE): o resumo de "Quando aparece" do Radar volta a dizer as sessões marcadas quando não são as três (com as três, o Aparecer); testes de que nenhum pacote começa o Mapa em "Perto de mim" e de que o valor depois do "@"/"!" existe no enum da opção.
- A taxa própria do Standings que já estivesse gravada num perfil continua valendo sem opção na tela; não precisa de nada: o app ainda não foi lançado e só existem perfis de teste.
- **Números depois da revisão** (mesma medida): barra de 727 a 970 px em 1328; trilho de 228 a 418 px em 560; as seções
  mais altas iguais às de antes (o Standings perdeu duas linhas na Aparência, que não é a mais alta).
