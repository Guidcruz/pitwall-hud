# L.17, padrões dos overlays 3: consistência (2026-11-16)

Branch `etapa/l17-consistencia`, a partir da `main` em `4aa6de5`. Aprovada pelo Guilherme em 2026-11-16, caminho
completo. Vem da revisão de produto de 2026-11-15 (IDs PAD-*). É visual e de formato: não muda quais itens vêm ligados
nem os pacotes, fora o item novo "Mostrar a conta da parada", desligado no padrão. A caixa L.17 fica aberta no roadmap
até a tela. Decisões no `docs/decisoes.md` (sete linhas de 2026-11-16, com o que é proposta da implementação marcado).

No mesmo branch, num commit à parte e só de docs, a pedido do Orquestrador: a caixa L.19 ("Mostrar em" livre) no
roadmap e a linha da decisão.

## O que mudou, por item

### 1. Rótulos (PAD-GER-2, PAD-FUEL-3, PAD-DLT-1)
- Dois degraus: **rótulo 10,4 px (0,8 em)** e **legenda 11,7 px (0,9 em)**; nada abaixo de 10,4 px. O que foi para
  cada um está na tabela do `docs/02` (Tipografia).
  - Rótulo: as grades do Combustível (9,75) e do Sessão (9,36), o selo APOIADOR (9), EMB/FRE/ACE (9,1) e o % das barras
    (9,75) do Inputs, ABS e TC (9,1), a referência e a "Volta prevista" do Delta (10,66), a escala do Delta (9,1), os
    chips de setor do Delta (10,14), os cabeçalhos das tabelas (0,78 em no Standings, 0,75 no Relative), o selo PIT do
    Relative (0,72 em), o selo de status do Standings (0,62 em) e o código do país (0,78 em).
  - Legenda: a nota "terços da volta" (9,75) e a volta ideal (10,4) do Setores, a linha da volta, o % do tanque, a
    mensagem e as notas da estratégia, a conta da parada e o planejador do Combustível (de 10,1 a 11 px), o resumo da
    classe no Standings (10,7) e a frase de espera do Mapa (12).
  - **A linha embaixo do número nas grades fica no degrau do rótulo** (proposta). Medi com as fontes do app: a 11,7 px,
    "▲ +3° nos últimos 20 min" dá 130 px em português e 141 em espanhol, numa coluna de 124 no Sessão; no Combustível,
    "+2 vueltas (−0,12 por vuelta)" dá 140 para 120. A 10,4 px, as mesmas legendas cabem (109 e 118), como antes: no modo
    Display do WPF, 9,75 e 10,4 px saem os dois com 10 px.
- **Nenhum texto em `text-faint` (#6C7380)**: a escala do Delta, a nota do Setores, o "—" do setor sem tempo, o "0" de
  posições ganhas e o stint no pit do Standings, o setor neutro do Delta, o ABS e o TC apagados e o "· · ·" do Standings
  passaram a `text-muted`. O `Faint` do Standings saiu (era igual ao `Muted`).
- **Barras do Standings e do Relative:** o rótulo em `text-muted` (#9AA1AD; era #B6BCC7, fora dos tokens) e o valor em
  `text`.
- Teste novo `OverlayTypographyTests`: lê os XAML e o código de `src/PitWall.Overlays` e cobra que nenhum tamanho fique
  abaixo de 10,4 px (nos XAML, os `FontSize`; no código, o `size:` das células, `FontSize = x * Em` e `FontSize = x`) e
  que `6C7380` não apareça. Exceção explícita: as duas letras-ícone do Standings, a 0,62 em (a letra do composto no pneu
  e as iniciais da marca sem logo), que não são texto para ler; o teste cobra que sejam só essas duas. O número dentro
  do ponto do Mapa (0,42 do ponto, no canvas) fica fora da conta.

### 2. Títulos (PAD-GER-1)
- Um padrão: Barlow Condensed 14,3 px, caixa alta, cor `text`.
- "SETORES" saiu de Barlow 10,4 cinza para o padrão. O "COMB" do Combustível compacto também (era 13 px cinza).
- Standings: o tipo de sessão em cima é o título. `InfoBar` marca o item (`InfoEntry.IsTitle`, só no topo) e o
  `StandingsView.xaml` o desenha em Barlow Condensed 14,3 px; a cor passou do acento para `text`, nos dois overlays. No
  Relative o título continua sendo o "RELATIVE", e o tipo de sessão, se a pessoa ligar lá, é um item comum.
- Sessão: o nome da pista vira o título (cartão e linha), em caixa alta. O texto em maiúsculas é guardado
  (`CachedText`) e só refeito quando o nome ou o idioma mudam.
- Delta, Inputs, Radar e Mapa continuam sem título.

### 3. Formatos
- **Volta:** "Volta 41/90" nas barras e no Combustível (`Fuel.LapOf` era "Volta {0} / {1}"; PAD-FUEL-4), nos 3 `.resx`.
  Por tempo, "Volta 41".
- **Tempo restante:** "Resta 1:12:40" ("Left 1:12:40", "Resta 1:12:40") nas barras e no Sessão em linha; "TEMPO
  RESTANTE" / "1:12:40" no cartão do Sessão. Proposta: é o formato de todos os outros itens (rótulo antes, em
  `text-muted`; valor depois, em `text`) e o que o Sessão em linha já usava; "1:12:40 rest." era o único com a palavra
  depois. `Std.Info.TimeLeft` virou o rótulo, igual ao `Ses.TimeShort` nos 3 idiomas (teste
  `Time_left_reads_like_the_session`). Saiu uma formatação por atualização da tabela: o valor é o `RaceFormat.Duration`.
- **Posição: "6" × "P6" × "P9".** Registro, sem mudar: a coluna Cl do Standings mostra "6" porque o cabeçalho já diz o
  que é e a coluna tem 2,4 em; o Relative mostra "P6" porque nasce sem cabeçalho; o Combustível escreve "P9 (−3)" numa
  frase. Proposta: unificar só se o Relative ganhar o cabeçalho ligado no padrão (aí "6" nos dois). Não mexi.
- **°C/°F nas barras:** `InfoBar.InfoValue` escrevia "°C" fixo. `InfoBarOptions` ganhou a unidade de temperatura (o
  `SettingsService.BarOptions` passa a das Configurações), e a temperatura da pista, a do ar e a tendência seguem a
  unidade, com o mesmo número do Sessão (testes `Temperatures_follow_the_units` e o °F da tendência). As temperaturas
  ficam guardadas em `CachedText` e só são refeitas quando o número inteiro, a unidade ou o idioma mudam (antes, a cada
  atualização da tabela).

### 4. "Pista" repetido
A condição na barra mostra só o valor ("Seca", "Molhada · 40% chuva"); o prefixo saiu do código, sem texto novo.

### 5. Uma cena de exemplo só (PAD-GER-3)
- A corrida de exemplo (`SampleRace.Race`) passa a ser por voltas: 90 voltas, você na volta 41 (40 completas), 50
  restantes pelo jogo e 1:12:40 no relógio. O líder do geral avança uma volta inteira (40,62 → 41,62), então as
  diferenças de volta entre os carros (e as cores por volta do Relative) não mudam.
- O Combustível usa a mesma volta e o mesmo total (a cena "normal" não mudou: 61,4 L, 82,3 L, janela 56–61) e mostra
  **49,6 voltas até a bandeirada**: as 50 do jogo menos os 40 % da volta 41 já andados. O Sessão mostra **50**, e
  1:12:40 equivale a ~49,6 voltas de 87,8 s. Antes: "Volta 40" numa corrida por tempo, "Volta 41 / 90" e "~59" contra
  "49,6".
- Proposta: mudar a corrida de exemplo, e não a do Combustível, para manter os números do mockup do Combustível e os
  testes deles.
- Teste `Edit_mode_shows_one_race_in_all_nine_overlays`: as nove cenas do modo edição (as de `App.xaml.cs`) com a mesma
  volta, total, voltas restantes e relógio, e o Sessão com "50".
- Efeito no Relative do Completo: com a corrida por voltas, o rodapé mostra "Faltam 50 voltas · Seu iR" no modo edição.

### 6. Gap e Intervalo mais estreitos (PAD-STD-4)
Com 1 casa, Gap 4,2 em (era 5) e Intervalo 3,8 em (era 4,8); com 3 casas, como antes. O Standings padrão ficou 23 px mais
estreito: 816 em vez de 839 a 100 %. Teste `ColumnWidthTests`: "+125,4", "Líder"/"Leader" e "+12L" cabem nos 3 idiomas,
a 100 % e a 115 % (o mais justo: "+125,412" com 3 casas, 64 de 65 px).

### 7. Gap em destaque no Relative (PAD-REL-2, PAD-REL-3)
- O gap a 1,1 em, negrito. Cor: a do texto, e a da volta (vermelho, azul) quando as cores por volta valem, como o nome;
  a sua linha continua com "—" em `text-muted`.
- Coluna: **4,1 em** com 1 casa (era 4,4) e 4,8 com 3. Os 3,6 em pedidos só cabem até "−99,9" a 1,1 em; "−105,2" (meia
  volta em Le Mans) dá 48 px a 100 % e 52,2 a 115 %, e em 4,0 em (52 px) passava 0,2 px. A tabela padrão ficou com 440
  px a 100 % (era 444).

### 8. Menos tinta no Setores (PAD-SEC-2)
`SectorCell` ganhou `Fill`: falso nas linhas Melhor e Classe (ou Sessão). Ali a cor vai só no texto, sobre o fundo
neutro da coluna da volta (#FFFFFF a 6 %); Atual e Última continuam com o fundo colorido. No layout vertical a marca
vai com cada célula (teste `Colored_background_only_on_current_and_last`).

### 9. Legendas paradas
- Sessão (PAD-SES-2): saíram "corrida por tempo" e "em relação ao seu carro". Proposta: ficam "em relação ao norte"
  (quando a seta aponta para o norte, pela opção ou fora do carro: é o caso fora do comum), "estimado pelo ritmo" e
  "N pilotos". Saíram dos `.resx` `Ses.TimedRace` e `Ses.WindCar`.
- Inputs (PAD-INP-2): saiu "últimos 5 s" (`Inp.Last` e o `TraceLabel`, com a assinatura do idioma que só servia a ele).

### 10. Caixa de pit enxuta (PAD-FUEL-2)
- No padrão, a caixa mostra só "Volta em P9 (−3) da classe".
- **Opção nova** "Mostrar a conta da parada" (`FuelItems.PitMath`), na lista de itens do Combustível, com "?" e
  exemplo, nos 3 `.resx`. Ligada, volta o desenho de antes: o selo "cruzado com o Standings", o detalhamento e "Sem
  trocar pneus". Ligada no Completo (`PackDefaults.Fuel`, `pack-complete.json`).
- **Perfil salvo:** a migração do perfil para a **versão 4** liga a opção num perfil gravado antes dela (que já via a
  conta). Precisou de versão: o campo novo nasce desligado, e um JSON sem ele abriria desligado.
- As duas linhas da conta só são montadas com a opção ligada (menos texto por atualização).

### 11. Cantos
0,6 em por fora, 0,35 em nas caixas internas e 0,25 em nos chips (`docs/02`, `design/tokens.json`). Mudaram: o contorno
do combustível baixo e o planejador (8 → 7,8), a caixa de pit e o cartão do planejador (5 → 4,55), os cartões da
estratégia (4,5 → 4,55), a plaquinha de espera do Mapa (6 → 4,55), o aviso do Radar (12,35 → 4,55), o selo APOIADOR e
o selo da conta (7 → 3,25), o chip da classe (3 → 3,25), a pílula iR/Lic (0,3 → 0,25 em) e o selo do ±iR dentro dela
(0,2 → 0,25 em). As barras de preenchimento ficam com as pontas redondas.

### 12. `edit-mode.ps1` recompila antes da foto
- Roda `dotnet build src\PitWall.App\PitWall.App.csproj -c <Config>` antes de abrir o app; se falhar, mostra o fim da
  saída e aborta.
- O perfil do roteiro passou da versão 2 para a **4** (a atual): numa versão antiga, a migração ligaria a conta do
  Combustível nos pacotes Mínimo e Essencial. O `OverlayPacksTests` cobra a versão e o build.
- `ensure-bom.ps1` (0 corrigidos) e `dry-check.ps1 -Files tools\qa\edit-mode.ps1` (OK).

## Medidas das barras (critério: a barra não alarga a caixa)
Larguras em pixels lógicos, barra · tabela, com os padrões de fábrica e a cena de exemplo:

| | Standings, corrida | Standings, treino | Relative, corrida | Relative, treino |
|---|---|---|---|---|
| pt-BR 100 % | 285 · 816 | 277 · 674 | 315 · 440 | 315 · 400 |
| en 100 % | 272 · 816 | 296 · 674 | 301 · 440 | 301 · 400 |
| es 100 % | 297 · 816 | 301 · 674 | 321 · 440 | 321 · 400 |
| pt-BR 115 % | 336 · 938 | 327 · 776 | 371 · 506 | 371 · 460 |
| en 115 % | 321 · 938 | 345 · 776 | 354 · 506 | 354 · 460 |
| es 115 % | 351 · 938 | 353 · 776 | 381 · 506 | 381 · 460 |

A menor folga continua sendo a do Relative em treino, em espanhol: 79 px a 100 % (era 86; a tabela perdeu 4 px no gap e
a barra ganhou "/90"). No Completo, o maior topo do Relative é o espanhol com chuva a 115 % (386 × 506) e o maior rodapé
o português a 115 % (200 × 506); o maior topo do Standings, o espanhol de treino com chuva a 115 % (629 × 907).

## Tamanhos de referência (`docs/05` §5.23)
Não mexi. O Standings e o Relative ficaram mais estreitos; o Setores fica uns 7 px mais alto (título de 14,3 px e a volta
ideal de 11,7), o Delta e o Sessão 1 a 4 px (a escala e os rótulos a 10 px no lugar de 9), e o Inputs sem a legenda do
gráfico. Na tela o app usa o tamanho real dos vizinhos, então nada nasce sobreposto; mas o Setores e o Delta passam da
referência medida em 2026-11-16 (333×164 e 286×90), e o teste `Reference_sizes_are_the_measured_ones` usa a referência.
Proposta: depois da tela, atualizar as referências com os números do `edit-mode.ps1 -OnlyGrid`.

## Testes
- Overlays 373 (eram 354): `OverlayTypographyTests` (3), `ColumnWidthTests` (13), os de formato e °F no
  `InfoBarDefaultsTests` (o tempo restante nos 3 idiomas, as temperaturas, o texto guardado, o título),
  `Pit_box_shows_only_where_you_rejoin_by_default`, `Colored_background_only_on_current_and_last` e
  `Edit_mode_shows_one_race_in_all_nine_overlays`. A medida de texto com as fontes do app saiu do `InfoBarDefaultsTests`
  para o `OverlayText`, usado pelos três.
- Settings 188 (eram 187): `Saved_profile_keeps_seeing_the_pit_math`; o `Edit_mode_script_writes_the_same_packs` cobra a
  versão do perfil e o build do roteiro.
- App 23 (`Bar_options_follow_the_units_and_the_session` com °F). Core 519, Connectors 115, Online 82, Licensing 38,
  Recording 11, sem mudança.
- Build com 0 avisos; `dotnet format --verify-no-changes` nos arquivos tocados.

## Roteiro da tela (não rodei o app)
Com o "pode rodar", iRacing fechado, Smart App Control desligado. O roteiro recompila o Debug sozinho:

```
powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\edit-mode.ps1 -OnlyGrid -Pack Minimal -Scale 1.15
powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\edit-mode.ps1 -OnlyGrid -Pack Essential -Scale 1.15
powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\edit-mode.ps1 -OnlyGrid -Pack Complete -Scale 1.15
```

Na 2K (a principal) com `-Scale 1.15`, e de novo sem `-Scale` na 1080p a 100 % (tornando-a a principal). O que olhar:
- Standings: "CORRIDA" no mesmo tamanho e fonte do "RELATIVE", em branco; "Pista 38°C ▲ +3°" com "Pista" em cinza e
  "38°C" em branco; cabeçalho das colunas um pouco maior; Gap e Int mais estreitos, sem cortar "+12,5" nem "Líder". No
  Completo, "Seca" sem o "Pista".
- Relative: "RELATIVE · Resta 1:12:40 · Volta 41/90 · Inc 2x / 25x"; o gap maior e em negrito; a caixa ~4 px mais
  estreita. No Completo, o rodapé "Faltam 50 voltas · Seu iR".
- Combustível: "Volta 41/90" no cabeçalho; a caixa de pit só com "Volta em P9 (−3) da classe" no Essencial e, no
  Completo, com o selo e as duas linhas; rótulos da grade um pouco maiores; cantos da caixa menores.
- Sessão (Completo): o título "INTERLAGOS · GP" em Barlow Condensed; sem "corrida por tempo" e sem "em relação ao seu
  carro"; "Voltas restantes 50" (sem "~").
- Delta: escala "−1,0s 0 +1,0s" em cinza claro, maior. Inputs: sem "últimos 5 s"; EMB/FRE/ACE, ABS e TC maiores.
- Setores: "SETORES" como os outros títulos; Melhor e Classe com o texto colorido sobre o fundo neutro, Atual e Última
  com o fundo colorido.
- 0 sobreposições, e os tamanhos medidos para atualizar as referências (Setores, Delta, Sessão).

## Pendências e fora do escopo
- Atualizar as referências do `PlacementMath` depois da tela (acima).
- No Sessão, a legenda do céu com chuva ("parcialmente nublado · 35% chuva", 145 px) já passava da coluna (124) antes
  da L.17 e continua cortada com reticências.
- O `SessionPresenter.Build` monta a lista de itens a cada foto nova (10 Hz), como antes; não piorou, mas é o próximo
  lugar para guardar textos se a medição pedir.
- **A L.19 ("Mostrar em" livre) vai precisar da versão 5 do perfil** para converter as três escolhas fixas. O bloco
  `< 4` do `SettingsMigrator` (liga "Mostrar a conta da parada" em perfil antigo) tem de continuar lá, antes do novo; e
  os roteiros de `tools/qa` sobem o `$profileSchema` junto (o `OverlayPacksTests` cobra).

## Depois da revisão (mesmo dia)
O revisor aprovou com 4 DEVE e alguns NITs. Feitos:
- **DEVE, roteiros na versão do perfil:** o `backup-profiles-updates.ps1` conferia "perfil migrado para o esquema 3",
  e o esquema agora é 4. Os nove roteiros que gravam perfil (`edit-mode`, `backup-profiles-updates`, `perf`,
  `overlay-shot`, `special-cases`, `app-screens`, `map-shot`, `inputs-split`, `activation`) declaram
  `$profileSchema = 4` e o usam no JSON e no passo da migração ("perfil migrado para o esquema atual"); o perfil
  "Antigo", versão 1 de propósito, continua passando a versão como argumento. Teste novo
  `Qa_scripts_write_profiles_in_the_current_version`: o `$profileSchema` de cada roteiro é o `Profile.CurrentSchemaVersion`
  e nenhuma linha de perfil (com `"name"`) escreve o número à mão. O `perf.ps1 -Profile all` liga a conta de forma
  explícita (`"fuel": { "items": { "pitMath": true } }`, junto do som desligado no `-PrepareOnly`). `ensure-bom` (0
  corrigidos) e `dry-check` nos nove (OK).
- **DEVE:** a linha dos cantos no `docs/decisoes.md` marcada como proposta da implementação (o que conta como caixa
  interna, como chip, e as barras fora da regra).
- **DEVE, tamanhos no código:** o `OverlayTypographyTests` lê também os `.cs` dos overlays (`size:` das células, o padrão
  `double size =`, `FontSize = x * Em` e `FontSize = x`), com exceção explícita só para as duas letras-ícone do
  Standings (`CarMonogram` e `TireLetter`, a 0,62 em; o teste cobra que sejam exatamente essas). A frase do `docs/02`
  diz o mesmo. O número dentro do ponto do Mapa (0,42 do ponto, desenhado no canvas) fica fora da conta, e está dito.
- **DEVE, referências do `PlacementMath`:** ficam para depois da tela, com os tamanhos medidos pelo Orquestrador.
- **NIT:** "Mostrar a conta da parada" fica desabilitada com "Posição após o pit" desligada, e o "?" diz isso nos 3
  idiomas.
- **NIT:** o selo de status do Standings (agora a 0,8 em) no `ColumnWidthTests`: "OFF", "REB"/"REM"/"TOW" e "DC", com a
  folga do selo, dão no máximo 28,7 px a 115 %, na coluna de 31,2 px, nos 3 idiomas.
- Testes: Overlays 381 (eram 373), Settings 189 (eram 188); os outros sem mudança.

## Referências do `PlacementMath` com as medidas da tela (item 4 da revisão)
O Orquestrador mediu com o `edit-mode.ps1 -OnlyGrid` no HEAD `be310f7`, na 2K: 0 sobreposições nos três pacotes a 115 % e
com os 9 a 100 %. Pixels lógicos a 100 %:

| Overlay | Fábrica (100 %) | Completo (115 % ÷ 1,15) | Referência antes | Referência agora |
|---|---|---|---|---|
| Standings | 809×405 | 964×441 | 858×438 | 858×438 (fica) |
| Relative | 439×284 | 439×316 | 443×314 | 443×314 (fica) |
| Inputs | 355×132 | 379×150 | 353×131 | **355×132** |
| Combustível | 294×326 | 294×439 | 294×421 | 294×421 (fica) |
| Sessão | 286×159 | 286×321 | 286×259 | 286×259 (fica) |
| Delta | 286×91 | 286×152 | 286×90 | **286×91** |
| Radar | 160×160 | 230×192 (com texto) | 230×213 | **160×160** |
| Mapa | 307×212 | 307×212 | 307×212 | 307×212 |
| Setores | 333×171 | 333×171 | 333×164 | **333×171** |

- Inputs, Delta e Setores sobem para o medido. O Radar passa ao círculo médio da L.16 (a proposta daquela nota) na
  referência, no fantasma do modo edição e na linha que o `edit-mode.ps1` imprime.
- **Standings, Relative, Combustível e Sessão mantêm a referência de 2026-11-15** (proposta). A conta usa o maior entre a
  referência e o real, e a referência reserva o lugar de quem ainda não apareceu: com a folga, o que cresce na corrida
  (a faixa de classe mais rápida, a conta da parada e a faixa "entre no box", mais itens no Sessão) não chega no vizinho.
  Baixar só aproximaria os overlays, sem ganho para quem corre. Teste novo `No_overlay_measured_bigger_than_its_reference`:
  nenhuma medida de fábrica de 2026-11-16 passa da referência.
- `CompleteSizes` do `PlacementMathTests` com as medidas do Completo no lugar das estimativas.
- Posições que mudaram (1080p a 100 % · ultrawide com os overlays a 115 %): Setores (906, 203) · (2368, 217); Inputs
  (782, 836) · (2355, 1176); Radar (906, 436) · (2468, 604). O resto ficou onde estava.
- Sem sobreposição em nenhum pacote de 1920×1080 a 100 % para cima (`New_profile_does_not_overlap`, também com a barra à
  esquerda e com os overlays a 115 %), e o Completo medido também (`Complete_with_everything_on_does_not_overlap`). As
  telas menores ficaram como estavam: em 1366×768 só o Mínimo, em 1080p a 125 % o Mínimo e o Essencial, em 1080p a 150 %
  nenhum; com os overlays a 115 % em 1080p, o Inputs do Completo continua cobrindo o Setores.
- `docs/05` §5.23 (referências, medidas, fantasma e a tabela de exemplos) e `docs/04` (Completo e Radar) atualizados.

## Conferida na tela (2026-11-16)
O testador passou a L.17 sem a tela, e o Orquestrador conferiu na tela no `f17a14f`, com o `edit-mode.ps1 -OnlyGrid
-Pack`: na 2K a 115 % (antes das referências novas) e na 1080p a 100 % (com elas), os três pacotes com RESULTADO OK e 0
sobreposições. A caixa L.17 fecha no roadmap.

**Achado para depois (ajuste pequeno, não corrigido aqui):** na caixa de pit com a conta ligada (o Completo), a linha
"pit lane 18s + 82,3 L (~21s) + 4 pneus (~8s) = ~47s parado" quebra, e o "parado" vai sozinho para a linha de baixo, a
100 % e a 115 %. Caminhos possíveis: um texto mais curto da conta (sem o "parado", ou "= ~47s"), ou quebrar a linha
num ponto escolhido (antes do "=").
