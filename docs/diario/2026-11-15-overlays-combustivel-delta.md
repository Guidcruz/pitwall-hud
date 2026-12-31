# Melhorias dos overlays B: combustível, delta e setores (2026-11-15)

Branch `etapa/overlays-combustivel-delta`. Caixa L.11 do roadmap, aberta até a conferência no jogo, como a L.10. Etapa B
das melhorias que saíram da revisão de produto e design depois das corridas de conferência de 2026-11-14 (treino em
Winton, corrida contra a IA em Oulton Park). Decisões em seis linhas novas do `docs/decisoes.md`.

## Dados reais
As gravações das duas corridas (`pw-corrida-20261114-2147` e `pw-corrida-20261114-2225` em `%TEMP%`) passaram por um
programa de leitura no scratchpad, que roda o `.pwrec` pelo `LapDeltaTracker` e pelo `SectorTimesTracker` e imprime o
menu de pit, os deltas grandes e o estado do setor atual. Só leitura, sem janela. Os números abaixo vêm de lá.

## O que mudou
- **C1, Combustível "Sempre no carro".** `OverlayIds.DefaultShowIn` sem o caso do Combustível. Um perfil salvo traz o
  `showIn` de cada overlay (o app grava todos) e mantém o que tem; perfil sem o Combustível abre em "Sempre no carro".
- **C2, hierarquia.** No `FuelView.xaml`, a caixa de pit subiu para logo abaixo do cabeçalho (e da faixa "entre no
  box"), e a barra do tanque desceu para baixo dela, com o valor em 15 px (era 22). A frase da caixa é partida em volta
  do "{0}" do texto de cada idioma (`FuelPresenter.AroundValue`): "Abastecer " em 13 px, "82,3 L" em 22 px, com espaço
  inseparável entre número e unidade. Sem número ("Sem parada necessária", "Dá para chegar poupando", "Parada
  obrigatória · sem abastecer"), a frase inteira fica em 17,5 px, como antes. Tudo num `TextBlock` com `Run`s, que
  alinham pela linha de base e quebram juntos.
  - **Treino e estados sem caixa de pit:** a barra fica no topo, também em 15 px, e as respostas ficam na grade. O
    tanque não volta a ser o número grande: a hierarquia é a mesma em todos os estados, e a caixa só aparece e some.
    Proposta minha, registrada no `docs/04` §3.
- **C5, menu de pit.** O `PitSvFuel` e o `PitSvFlags` já chegavam ao `RaceSnapshot` (`PlayerState.PitService`). Na
  gravação de Oulton: `PitSvFuel` em litros, 106 no padrão (o tanque cheio); o bit 0x10 é o "abastecer"; na parada cada
  serviço se desmarca ao terminar (o combustível quando o tanque chegou a 106) e o `PitSvFuel` continua em 106; na saída
  do pit lane o jogo marca tudo de novo. Em Winton, 44,987 L. O dado é confiável, então segui.
  - **Core:** `Calc/PitMenu.cs`. `Need(plan)` é o que a caixa manda pôr (abastecer, encher o tanque, o splash da
    obrigatória; 0 sem parada, "dá para chegar poupando" e obrigatória sem abastecer). `Compare(need, menu)` dá
    `Enough`, `Short` (o menu fica abaixo do necessário com os dois arredondados em 1 casa na unidade mostrada),
    `Unchecked` ou `None`.
  - **Conector:** sem as duas variáveis, o pedido de pit agora é **nulo** (`PlayerState.PitService` virou
    `PitServiceRequest?`). Antes virava "nada marcado, 0 L", e o `SdkSimulator`, que não cria essas variáveis, faria o
    Combustível dizer "sem abastecer" em vermelho. O painel de diagnóstico mostra "—" nesse caso. Gravações antigas
    abrem igual (o campo estava sempre preenchido).
  - **Tela:** "no menu: 60 L" ao lado do número, na cor da janela (#D9C08F) quando basta e em vermelho, em negrito,
    quando falta ou está "sem abastecer". Quando não cabe na linha do número, desce para a de baixo.
  - Textos novos `Fuel.Menu` e `Fuel.MenuNoFuel` nos três `.resx` ("no menu: {0}" / "in menu: {0}" / "en el menú:
    {0}"; "no menu: sem abastecer" / "in menu: no fuel" / "en el menú: sin cargar").
  - Prévia: a cena "Na corrida" tem 60 L marcados (vermelho, o exemplo do pedido) e a de pouco combustível, 100 L (basta).
- **D1 e D2, Delta mínimo.** `DeltaItems.Predicted` e `Sectors` nascem desligados. O número tem 2 casas
  (`DeltaNumber.Hundredths`, pelo `decimal` para o meio arredondar como se lê: 0,215 → +0,22) e 30 px no
  `DeltaView.xaml` (era 23,4). A cor também segue o centésimo: −0,004 fica "+0,00" na cor normal. A amostra do item
  "Número do delta" na tela de configurar passou para "−0,34" e a explicação fala das 2 casas e do teto.
- **D4, teto.** A correção de 2026-11-14 não cobre o caso: ela trata o tempo da referência, e o "+61" é o delta do
  jogo com o `_OK` ligado. Na gravação, a volta 5 da corrida teve o carro parado na pista aos 11,3 % por ~50 s: o delta
  subiu 1 s por segundo até +62,9 na linha. O mesmo na volta 8 (+40, parado aos 5,6 %) e na classificação (+60,
  parado aos 3,2 %). Em Winton, o carro ficou 12 s preso fora da pista e chegou a +16 antes do reboque; aí o jogo
  desligou o delta.
  - Mantive o teto proposto: |delta| > min(30 s, 30 % da referência), sem a referência 30 s (`DeltaNumber.Ceiling`,
    `Shown`). Nas duas gravações, nenhuma volta andada passou de 5 s; uma rodada (+5 a +15 s) continua aparecendo. O
    caso de Winton (+16) fica abaixo do teto e aparece: limite aceito.
  - Acima do teto: número "—", barra vazia, volta prevista "—". A linha da volta prevista não some, para o overlay
    não mudar de altura (é o mesmo "—" de quando falta a referência); com o padrão novo ela já vem desligada.
- **SC2, setores.** `SectorTimes.ProgressOf` no Core dá o estado de cada setor da volta atual: medido, em curso
  (`Running`), passado sem tempo (`Missed`, "—") ou por vir (vazio). O setor atual que já não vai valer (saiu da pista
  nele, entrou no meio, está no pit) também é "—": é o caso do print de Oulton, com o carro parado no S1 depois de sair
  da pista aos 5,7 %. Sem saber onde você está (fora do mundo), só o que já tem tempo aparece. O
  `SectorsPresenter` usa o estado.
  - **Bug achado na gravação:** o `SectorTimesTracker` tratava o `LapDistPct` −0,0000 do início da volta 6 como fora
    da volta (a mesma falha corrigida no `LapDeltaTracker` em 2026-11-14): a passagem pela linha se perdia, o S1 daquela
    volta nunca valia e a volta seguia com os setores da anterior guardados. Agora até −0,001 é a linha. Teste
    `A_slightly_negative_position_after_the_line_is_the_line`, que falha sem a correção (conferido). Ficou dentro da
    etapa porque mexe nas mesmas células; o −0,0001 também aparece em Winton, ao cruzar a linha no pit lane.
  - Os valores velhos da volta anterior (quando a linha se perde, num reboque) não aparecem mais na linha Atual: o que
    está depois do setor atual é sempre vazio.

## Alocação (regra 6)
- `DeltaNumberText` (Core) guarda o texto do número por centésimo e idioma num `CachedText`: 20 mil chamadas com o
  delta mudando a cada quadro dentro do mesmo centésimo alocam 0 bytes (teste). O `DeltaViewModel` passa a sua
  instância ao `DeltaPresenter`; antes, o número com 3 casas era formatado a cada quadro (o formato, o número e o
  sinal: quatro strings). O resto do `DeltaPresenter` aloca como antes (o registro, os chips, a referência e a volta
  prevista).
- `DeltaNumber.Shown`, `Ceiling` e `Hundredths`, `PitMenu.Need`/`Compare` e `SectorTimes.ProgressOf` não alocam.
- O Combustível atualiza a 5 Hz; as três partes da frase e o texto do menu são strings novas a cada atualização, como
  já era a frase inteira.
- `SnapshotAllocationTests`: 5,391 KB por quadro com 32 carros, igual (teto 8 KB). O pedido de pit nulo só muda quando
  as variáveis não existem.

## Testes
- Core: `DeltaNumberTests` (teto, 2 casas, cache e alocação), `PitMenuTests` (82,3 L contra 60, 106, 82,26, 82,2,
  desmarcado, sem menu, sem parada, poupando, obrigatória e várias paradas), `SectorTimesTrackerTests` (−0,0000, a
  volta 5 de Oulton, estados por setor, sem posição).
- Overlays: `DeltaPresenterTests` (números com 2 casas, o "+60,973" de Oulton virando "—", 30 s sem a referência, zero
  na cor normal, cache, padrão mínimo), `FuelPresenterTests` (frase partida em pt, en e es, "no menu" em vermelho, na
  cor normal, em galões, sem abastecer, nada sem menu, sem parada e no treino), `SectorsPresenterTests` (a coluna
  Atual de Oulton: "—" e vazios).
- Settings: `OverlayDefaultsTests` (perfil novo, perfil salvo com "Só em corrida" e o Delta completo, perfil sem os
  campos), `SettingsStoreTests` (padrão do Combustível).
- Conector: `SnapshotBuilderTests` (pedido de pit nulo sem as variáveis; combustível desmarcado com os 106 L).

## Docs
`docs/00` (tabela dos padrões), `design/README.md` (divergências do `Fuel.dc.html` e do `Delta.dc.html`), `docs/04` §3, §6 e §9, `docs/05` §5.1.9 (novo), §5.12 e §5.20, `docs/06` (menu de
pit conferido na gravação e o −0,0000 no Setores), `docs/11` (modo treino no padrão e a seção nova "Carro parado,
reboque e box"), `docs/decisoes.md`, `docs/roadmap.md` (L.11).

## Falta
- **Na tela** (sem "pode rodar" nesta branch), pela prévia das configurações:
  - Combustível, cena "Na corrida": a caixa de pit no topo, "Abastecer" pequeno e "82,3 L" grande, e "no menu: 60 L"
    em vermelho ao lado (ou embaixo, se não couber, em pt, en e es); a barra do tanque embaixo com "61,4 L" em 15 px.
    Cena de pouco combustível: "no menu: 100 L" na cor da janela. Cenas "sem parada" e "no limite": a frase inteira
    em 17,5 px, sem "no menu". Layout compacto sem mudança.
  - Delta, cenas "gain" e "lose": "−0,34" e "+0,22" em 30 px, sem a volta prevista e sem os chips; ligando os dois na
    tela de configurar, eles voltam. Largura Estreita com o número de 30 px.
  - Setores: as cenas da prévia não têm setor sem tempo; o "—" na coluna Atual se confere no jogo.
  - O `SdkSimulator` não cria o menu de pit: com ele, o "no menu" não aparece (de propósito).
- **Conferir no jogo (corrida de F1600):** no treino, o Combustível aparecendo sozinho (com o perfil novo) e a barra no
  topo; na corrida, "no menu" com o valor do jogo, mudando ao mexer no menu de pit, em vermelho com menos que o
  necessário e com o combustível desmarcado, e o que acontece durante e depois da parada (o jogo desmarca o
  combustível ao terminar o reabastecimento; aí a caixa já deve estar em "sem parada"); o Delta com 2 casas legível e
  "—" ao parar na pista ou depois de um reboque, voltando na linha; o Setores com "—" no setor de uma saída de pista e
  vazio no que ainda vem.
- **Fora desta etapa:** C3 (rótulos maiores), C4 (uma sobra só), D3 (contraste dos chips), SC1, SC3 e SC4; o "no menu"
  no layout compacto; o tempo perdido por pôr combustível demais (o menu no tanque cheio custa segundos no box quando
  o necessário é bem menos); o reabastecimento automático do jogo, que não foi olhado.

## Ajustes da revisão
- O menu de pit compara o menu e o necessário arredondados em 1 casa na unidade mostrada (`PitMenu.Shown`), em vez
  de 0,05 L fixos: em galões, 82,1 L e 82,3 L aparecem os dois como "21,7 gal" e ficavam vermelhos. O revisor
  propôs 0,05 × litros por unidade (≈ 0,19 L), mas com isso 82,1 + 0,19 = 82,29 ainda fica abaixo de 82,3; comparar o
  que aparece resolve o exemplo e, em litros, dá o mesmo que antes (82,26 não fica vermelho, 82,2 fica). Testes em
  galões no `PitMenuTests` e no `FuelPresenterTests`; `docs/05` §5.1.9 atualizado.
- `docs/decisoes.md`: a linha da volta prevista que fica com "—" está marcada como proposta da implementação (o
  pedido era que ela sumisse).
- `docs/04` §3: o item do treino virou sub-item do 4 (a barra do tanque), sem quebrar a numeração.
