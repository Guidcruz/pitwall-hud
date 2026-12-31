# Padrões dos overlays 1: valores (2026-11-15)

Branch `etapa/padroes-overlays-1`. Caixa L.15 do roadmap, a primeira das 4 etapas de "Padrões dos overlays" (L.15 a
L.18), que vêm antes do lançamento e antes do redesenho das telas. São os padrões de fábrica: o que um perfil novo e o
"Restaurar padrão" mostram. Perfil salvo não muda e não há migração: os campos já existiam, e o JSON do perfil grava
todos eles, então quem já tem um perfil continua com o que tem (teste `Saved_profile_keeps_its_bars_and_items`).
Decisões de hoje no `docs/decisoes.md`, inclusive as das etapas 2 a 4, para ficarem registradas.

## O que mudou, por item
- **PAD-STD-1, barras do Standings** (`StandingsInfo.Defaults`): topo = tipo de sessão, temp. da pista, temp. do ar e
  SOF; rodapé vazio; ocultos a pista, o tempo restante, a volta, as voltas restantes, os incidentes, seu iR, a condição,
  a hora e a posição após o pit. Os 13 itens continuam na lista, uma vez cada.
- **Posição após o pit (`PitProjection`): oculta.** Hoje o item não mostra nada na barra (`InfoBar.InfoValue` devolve
  nulo: é o cálculo 2.7, de apoiador). Quando mostrar, vai repetir o "Volta em P9 (−3) da classe" da caixa de pit do
  Combustível e a linha "Você após o pit" do próprio Standings (`docs/04` §1, item 5). Repete, então fica oculta.
- **Tendência na temperatura da pista, nas barras:** "Pista 38°C ▲ +3°". Coube no "pequeno": sem conta nova e sem
  opção nova.
  - O valor é o do Sessão: a parte "▲ +3" saiu do `SessionPresenter.Trend` para o `SessionPresenter.TrendValue`, que os
    dois usam; a conta continua no Core (`TrackTempTrendTracker`). Mesmas cores (laranja esquentando, azul esfriando),
    sem o "nos últimos 20 min"; estável ou sem tendência ainda, só a temperatura.
  - Em °C, como a temperatura da barra (o °C/°F nas barras é da etapa 3).
  - Formato: segui o do Sessão, com espaço ("▲ +3°"); o pedido escreveu "▲+3°". Se o Guilherme quiser sem o espaço, é
    uma linha no `InfoBar.TrendSuffix`.
  - Na tela: um terceiro `Run` no item da barra (`InfoEntry.Suffix` e `SuffixForeground`), no `StandingsView.xaml` e no
    `RelativeView.xaml`. O Standings e o Relative passam o `TrackTempTrend` da fonte de telemetria, como o Sessão já fazia.
  - Desempenho (regra 6): o texto é refeito só quando o objeto da tendência muda (a cada 30 s) ou o idioma muda; nas
    outras atualizações da tabela a mesma string volta e o `Run` não é avisado (teste
    `Track_temperature_trend_text_is_kept_until_the_trend_changes`). E a barra do Standings perdeu o tempo restante, que
    mudava a cada segundo.
  - A corrida de exemplo (`SampleRace.Race`) ganhou a tendência de +3° em 20 min que só a cena "dry" do Sessão tinha:
    assim o modo edição mostra a seta no Standings e no Relative também.
- **PAD-REL-1, barras do Relative** (`RelativeSettings.Defaults`): título, tempo restante, volta e incidentes; sem
  rodapé. Formato da volta como estava ("Volta 40", ou "Volta 40/90" em corrida por voltas).
- **PAD-SES-1, Sessão** (`SessionItems`): ligados a pista, as temperaturas com a tendência, o vento e a condição;
  desligados o tipo de sessão, o tempo restante, as voltas restantes e o SOF (umidade e hora já eram desligados). Com 4
  itens, o cartão vertical fica 2×2.
- **Pacotes:** sem mudança (correção do Guilherme no meio da etapa). O Completo continua com os 9, inclusive o Sessão,
  porque é o pacote de máximo de informação, usado nos testes; o Mínimo e o Essencial já não tinham o Sessão. Por isso
  os testes de posição padrão (`New_profile_does_not_overlap`, `Narrow_screens_keep_the_small_packs`, `PlacementMath`)
  e o texto da introdução ("Completo (9 overlays)") ficam como estavam.
- **PAD-FUEL-1, Combustível** (`FuelItems`): "Paradas" e "Esticar o stint" desligados; a grade fica com voltas no
  tanque, média, última volta e voltas restantes. A linha da janela continua dizendo "· 1 parada".
- **PAD-STD-2, pneu no Standings:** formato `TireFormat.Icon`; o Stint em voltas já era ligado.
- **PAD-INP-1, Inputs:** `ShowPercent` desligado.
- **PAD-RAD-1/2/3, Radar:** "Cor por classe", "Texto de aviso" e "Seta de carro mais rápido atrás" desligados; os carros
  ficam na cor neutra. O resto não mudou, inclusive "Mostrar só com carro ao lado".

## Critério da largura: a barra de cima não alarga a caixa
Deu para medir em teste. `InfoBarDefaultsTests` monta as barras com o `InfoBar` de verdade, os padrões e a corrida de
exemplo (a do modo edição) e mede cada texto com o `FormattedText` do WPF, com as fontes do app (Barlow, JetBrains Mono,
Barlow Condensed, lidas de `src/PitWall.UI/Resources/Fonts`; o teste confere que o WPF usou o arquivo do app e não uma
fonte do sistema), em `TextFormattingMode.Display`, como o overlay. Soma as margens do XAML (borda de 10 px, 13 px à
direita de cada item, o título "RELATIVE" no Relative) e compara com a largura da tabela pelas colunas do layout. Nos
três idiomas, a 100 % e a 115 %, em corrida e em treino (no treino a tabela fica mais estreita: saem o pit, o
intervalo e o selo do ±iR). Um teste de controle põe os 13 itens no topo do Relative e confere que aí a barra passa da
tabela, para uma medida errada não deixar os outros verdes à toa.

A conta da tabela confere com a tela: o Relative deu 444 px a 100 %, e o tamanho medido no modo edição em 2026-11-15 é
443 (`PlacementMath`).

Larguras em pixels lógicos (barra · tabela):

| | Standings, corrida | Standings, treino | Relative, corrida | Relative, treino |
|---|---|---|---|---|
| pt-BR 100 % | 286 · 839 | 279 · 685 | 312 · 444 | 312 · 404 |
| en 100 % | 274 · 839 | 298 · 685 | 299 · 444 | 299 · 404 |
| es 100 % | 300 · 839 | 303 · 685 | 318 · 444 | 318 · 404 |
| pt-BR 115 % | 343 · 965 | 331 · 787 | 363 · 511 | 363 · 465 |
| en 115 % | 326 · 965 | 354 · 787 | 348 · 511 | 348 · 465 |
| es 115 % | 359 · 965 | 362 · 787 | 372 · 511 | 372 · 465 |

A menor folga é a do Relative em treino, em espanhol: 86 px a 100 %. "Volta 40/90" numa corrida por voltas e
incidentes com dois dígitos somam uns 30 px e ainda cabem. A escala do overlay é um `LayoutTransform`, então a 115 % a
proporção é a mesma; o teste mede a 115 % com a fonte maior, que é um pouco mais rigoroso por causa do arredondamento.

## Tamanhos de referência (`docs/05` §5.23)
Não mudaram. Todos os overlays ficam iguais ou menores com os padrões novos: o Standings 26 px mais estreito (pneu de
4,6 para 2,6 em) e sem o rodapé; o Relative sem o rodapé; o Combustível sem uma linha da grade; o Sessão com 4 itens em
vez de 7; o Radar sem o texto de aviso. Como a conta usa a referência e nunca menos que ela, as posições padrão continuam
sem sobreposição, só com um pouco mais de folga. Proposta: medir de novo com o `edit-mode.ps1 -OnlyGrid` e atualizar as
referências e o `PlacementMathTests`, numa etapa à parte.

## Testes
- `PitWall.Overlays.Tests`: 299 (eram 268). Novos: `InfoBarDefaultsTests` (textos das duas barras, a tendência, o texto
  guardado, as 24 medidas da largura e o controle), `Default_grid_has_the_four_blocks` e
  `Defaults_answer_how_the_track_is`. Os testes dos cenários do mockup do Combustível e do Sessão passaram a usar a
  configuração do mockup (tudo ligado), já que o padrão mudou.
- `PitWall.Settings.Tests`: 178 (eram 176): `New_profile_answers_each_question_once` e
  `Saved_profile_keeps_its_bars_and_items`.
- Build com 0 avisos; `dotnet format --verify-no-changes` nos arquivos tocados.
- O `PitWall.Overlays` passou a mostrar os internos ao `PitWall.Overlays.Tests` (`InternalsVisibleTo`), para o teste
  usar o `InfoBar`; e o `InfoBar.Resource` aceita rodar sem o app (cinza, como já fazia sem a cor no tema).

## Falta conferir na tela
Com o "pode rodar" do Guilherme, `tools/qa/edit-mode.ps1 -OnlyGrid` num perfil novo (pasta temporária, porta 1,
`-sim`), em 1080p a 100 % e a 115 %:
- Standings: em cima "CORRIDA · Pista 38°C ▲ +3° (seta e número em laranja) · Ar 24°C · SOF 2,8k", sem rodapé; o pneu
  só com o ícone; a barra não passa da largura da tabela.
- Relative: "RELATIVE · 1:12:40 rest. · Volta 40 · Inc 2x / 25x", sem rodapé.
- Combustível: a grade com 4 blocos.
- Sessão: cartão 2×2 (pista, ar, vento, condição), sem o tipo de sessão no cabeçalho.
- Inputs: barras sem o %. Radar: carros em cinza, sem texto de aviso.
- 0 sobreposições, com os tamanhos medidos iguais ou menores que as referências.
