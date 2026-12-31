# 05 · Cálculos e regras

Tudo aqui vive em `PitWall.Core/Calc` e **precisa de teste unitário** com os exemplos numéricos indicados (são os mesmos dos mockups).
Notação: `avg` = consumo médio (L/volta); `cap` = capacidade utilizável do tanque (L); `lap` = volta atual; `lapPct` = fração já percorrida da volta atual (0–1).

---

## 5.1 Combustível

### 5.1.1 Consumo por volta
- Ao cruzar a linha (mudança de `LapCompleted`), `usado = fuelInicioVolta − fuelFimVolta`.
- **Voltas atípicas** (se "Ignorar voltas atípicas"): descartar volta com entrada/saída de pit, safety car (bandeira `Caution`), **mais de 1 s fora da pista somado na volta**, reabastecimento, reset/tow, ou consumo fora de ±25% da mediana das últimas 10. Também descartar a 1ª volta (largada) e a de formação. A amarela local não descarta, nem uma escapada de até 1 s (decisão de 2026-11-14).
- **Reabastecimento:** o combustível subiu mais de 0,3 L acima do **menor valor desde o início da volta**. O jogo sobe cerca de 0,04 L por quadro ao abastecer; comparar cada quadro com o anterior nunca passava de 0,3 L.
- **Voltas medidas:** as que mediram o consumo de uma volta normal, ou seja, sem volta parcial, reabastecimento, pit, 1ª volta e formação. Saída de pista, safety car e consumo fora da mediana não tiram a volta das medidas.
- `avg` = média das últimas N voltas válidas (N = 3, 5, 10 ou todas). Sem voltas válidas ainda, nesta ordem, marcado como "estimado":
  1. a média das últimas N voltas **medidas**;
  2. o consumo salvo do planejador (5.1.8) para este carro e esta pista, se existir;
  3. a **estimativa pela volta atual**: `(fuelInicioVolta − fuelAgora) / lapPct`, de 25 % a 99 % da volta, numa volta acompanhada desde a linha e sem pit, reabastecimento ou formação. Antes dos 25 % (ou numa volta que não serve), vale a última estimativa, que é o consumo inteiro da volta anterior quando ela servia. Zera com a sessão.
  Sem nenhum, não há consumo (nem estimativa).
- O `FuelUsePerHour` do jogo não entra mais no consumo: é instantâneo (de 0 a 150 L/h no mesmo carro) e fazia a média estimada ir de 0 a 4,3 L/volta, com cerca de 39 saltos por minuto.
- As voltas medidas e a estimativa pela volta atual **não entram** no consumo salvo (5.1.8) nem no planejador: lá, só as voltas válidas.
- **Tempo de volta de referência**, o primeiro que existir: média das últimas 3 voltas válidas → melhor volta → última volta → o tempo de volta do consumo salvo → o tempo estimado do carro para a pista. É o que o Combustível usa para as voltas de uma corrida por tempo (5.2).
- Exemplos (corrida de conferência em Oulton Park, 2026-11-14, Mercedes-AMG GT3):
  - voltas 3 a 7: 2,785 (amarela local) · 2,931 (0,8 s fora da pista) · 2,844 (6 s fora) · 2,781 (1,3 s fora, em duas vezes) · 2,975 (8 s fora). Válidas: as voltas 3 e 4 → **2,858, sem "estimado"** (com a regra antiga, nenhuma valia);
  - as mesmas cinco, todas com mais de 1 s fora da pista → nenhuma válida; média das medidas **2,863, "estimado"**, antes do consumo salvo;
  - sem voltas medidas e com consumo salvo de 2,80 L/volta → **2,80, "estimado"** (o salvo vem antes da volta atual);
  - sem nada disso, a volta começou com 100,30 L: aos 25,21 % com 99,600 → **2,777, "estimado"**; aos 50,10 % com 98,912 → 2,770; aos 12 % ainda não há estimativa;
  - na frenagem da volta 4 o L/h ia a 0 e a 70,8, e a média antiga ia de 4,3 para "—" e para 2,03; a estimativa pela volta fica entre 2,86 e 2,97;
  - reabastecimento subindo 0,05 L por quadro até +50 L → a volta fica marcada como reabastecimento;
  - com voltas válidas → vale a média, sem "estimado" (mesmo com medidas, salvo e estimativa).
- Implementação: `Calc/FuelCalculator.cs` (`ReferenceLapTime`, `Consumption` e `LapEstimate`) e `Tracking/PlayerLapTracker.cs` (marcas das voltas, `LapHistory.MeasuredAverageFuel` e a estimativa da volta atual).

### 5.1.2 Voltas
```
lapsTank   = fuel / avg
lapsLeft   = (totalLaps − lap) + (1 − lapPct)          // corrida por voltas
lapsLeft   = estimativa por tempo (5.2) em corrida por tempo
finishes   = lapsTank ≥ lapsLeft
```
Exemplo (Na corrida): fuel 61,4; avg 2,84; total 90; lap 41; lapPct 0,4 → lapsTank 21,6; lapsLeft 49,6.
- Combustível baixo (aviso, barra vermelha, bipe): `lapsTank ≤ voltasDeAviso` (padrão 3) e `!finishes`. A barra é `fuel / tanque`, de 0 a 1.
- Implementação (desde a L.32, auditoria de 2026-11-23, C9: o overlay só monta os textos): `FuelCalculator.UsableCapacity`, `LapsInTank`, `IsLow` e `TankFill`; as voltas da corrida (por voltas ou a estimativa de 5.2) em `LapsRemaining.RaceLaps`; o consumo da última volta em `LapHistory.LastLapFuel` (nulo numa volta parcial ou com reabastecimento); o que entra no tanque numa parada da estratégia (`min(addAt, cap − tankAt)`, 5.1.7) em `StopOption.Refuel`.

### 5.1.3 Quanto falta e quanto abastecer
```
margin     = margemEmVoltas × avg                       // ½, 1 ou 2 voltas
need       = lapsLeft × avg + margin − fuel             // > 0 → precisa parar
add        = max(0, need)
stops      = add ≤ 0 ? 0 : ceil(add / cap)
nextAdd    = stops > 1 ? min(add, cap − fuelNoMomentoDaParada) : add   // com várias paradas: "encher o tanque"
```
Exemplo: need = 49,6×2,84 + 2,84 − 61,4 = **82,3 L**, stops = 1.
`cap` = min(capacidade do tanque, capacidade × % máximo permitido pela série).

### 5.1.4 Janela de pit (parar no fim da volta L)
```
reserve          = 0,3 volta de folga para chegar ao box
lapsUntilEmpty   = lapsTank − (1 − lapPct)              // voltas completas após a atual
winEnd           = lap + floor(lapsUntilEmpty − reserve)
winStartRaw      = ceil(totalLaps − (stops × cap − margin) / avg)
winStart         = max(lap, winStartRaw)
```
Exemplo: lapsUntilEmpty = 21,0 → winEnd = 41 + 20 = **61**; winStartRaw = ceil(90 − (100 − 2,84)/2,84) = **56** → "Janela: voltas 56–61 · 1 parada".
- `winEnd ≤ lap` e precisa parar → alerta **"ENTRE NO BOX NESTA VOLTA"** (exemplo "Combustível baixo": lap 59, fuel 5,2 → winEnd 59).
- `winEnd < winStart` → "Pare o quanto antes: o tanque não chega à janela ideal".
- `stops > 1` → texto "Janela da próxima parada".

### 5.1.5 Corrida sem parada
```
noStop        = need ≤ 0
finishSpare   = fuel − lapsLeft × avg                   // sobra na bandeirada (sem margem)
needSave      = !noStop && (lapsLeft×avg − fuel) < 8% de (lapsLeft×avg)
targetFinish  = fuel / lapsLeft                         // meta L/v para chegar sem parar
```
- noStop → cabeçalho "Até a bandeirada", "Sem parada necessária", "Sobra ~7,4 L na bandeirada (2,6 voltas de folga)". Exemplo: total 30, lap 12, lapPct 0,4, fuel 60,2 → lapsLeft 18,6, sobra 7,4 L.
- needSave → "Dá para chegar poupando", "Meta: 2,74 L/v até o fim (−0,10 por volta) · ou parar para um splash de ~4,7 L" (fuel 51,0).
- Recalcular a cada volta (o estado pode mudar de "sem parada" → "no limite" → "precisa parar").
- **Parada obrigatória nesta série** (opção salva por série): se ligada e noStop → "Parada obrigatória · sem abastecer", janela = (lap+1 … totalLaps−1), estratégia e projeção voltam a aparecer, "Poupar" some.

### 5.1.6 Esticar o stint
```
stretch = fuel / (floor(lapsTank) + 2)                 // L/v para fazer +2 voltas
```
Mostrar "—" com "fora de alcance" se `avg − stretch > 0,35`, ou "não precisa" se `finishes`.

### 5.1.7 Estratégia
Para uma parada no fim da volta L:
```
tankAt(L) = max(0, fuel − ((1 − lapPct) + (L − lap)) × avg)
addAt(L)  = max(0, (totalLaps − L) × avg + margin − tankAt)
lossAt(L) = pitLane + service(min(addAt, cap − tankAt) / fuelRate, tireTime)
stintFinal(L) = totalLaps − L
```
- **Parar cedo** = L = winStart · **Parar tarde** = L = winEnd. Mostrar posição estimada (5.6), litros, tempo parado e stint final.
- **Poupar X L/v** (X = 0,10 / 0,15 / 0,20):
  - custo na pista ≈ `X × 2,0 s` por volta poupada (tirar o pé antes das frenagens; constante calibrável por carro).
  - Se `stops == 1` e `(avg − X) × lapsLeft ≤ fuel` → **evita a parada**: ganho = `lossTotal − X×2,0×lapsLeft`. Ex.: no limite (fuel 51) ganho ~22 s → "compensa".
  - Senão: litros poupados até winEnd = `X × (winEnd − lap)`; ganho no pit = litros / fuelRate; saldo = ganho − custo → em geral "não compensa", exceto se a janela estiver apertada (mostrar quantas voltas a mais o stint ganha).
- Esconder a estratégia quando `noStop` (se a opção estiver ligada), quando há várias paradas (fase futura) ou no cenário de alerta (combustível baixo ou "entre no box nesta volta"). Antes de 2 voltas válidas, também (docs/11).
- Poupar sem evitar a parada: voltas a mais no stint = `floor(fuel / (avg − X)) − floor(fuel / avg)`; com 0, "não estica o stint".

### 5.1.8 Planejador pré-corrida
- Ao fim de cada corrida válida, salvar consumo médio (voltas válidas) por `carro + pista + configuração`; manter média ponderada das últimas 5 corridas e a contagem.
  - Fim da corrida = bandeirada (`Checkered`/`CoolDown`) ou a sessão mudar antes dela (saiu no meio). Uma vez por corrida.
  - Corrida válida = pelo menos 3 voltas válidas (sem pit, safety car, mais de 1 s fora da pista somado na volta, largada, reabastecimento nem consumo fora de ±25% da mediana; a amarela local não tira a volta, decisão de 2026-11-14).
  - Peso de cada corrida = suas voltas válidas. Guarda também o tempo médio de volta (para a corrida por tempo).
  - Só com o app ativado e "Salvar consumo automaticamente" ligado; gravações (`--replay`) não contam.
- Antes da largada:
```
planNeed  = totalLaps × consSalvo + margin
planStops = max(0, ceil(planNeed / cap) − 1)
largarCom = min(cap, planNeed / (planStops + 1))       // divide igual entre os stints
```
Ex.: 90 × 2,81 + 2,81 = 255,7 → 2 paradas → largar com **85,2 L**.
- Corrida por tempo: totalLaps estimado por 5.2 com o melhor tempo médio salvo.
- Só com consumo salvo: no grid, o `FuelUsePerHour` é o do carro parado ou devagar e enganaria o "largar com".

### 5.1.9 Menu de pit (decisão de 2026-11-15)
O Combustível compara o que está marcado no menu de pit do jogo (`PitSvFlags` e `PitSvFuel`, `docs/06`) com o que a caixa de pit manda pôr, e mostra ao lado do número: "no menu: 60 L".
```
need   = o que a caixa manda pôr:
           parada obrigatória: sem abastecer → 0; senão o splash (add)
           sem parada ou "dá para chegar poupando" → 0
           várias paradas → nextAdd ("Encher o tanque")
           senão → add ("Abastecer")
estado = need ≤ 0 ou o jogo não informa o menu      → nada (sem texto)
         combustível desmarcado no menu             → "no menu: sem abastecer", em vermelho
         mostrado(menu) < mostrado(need)            → "no menu: X L", em vermelho
         senão                                      → "no menu: X L", na cor da janela
```
- `mostrado(x)` = x na unidade escolhida (litros ou galões), arredondado com 1 casa, como a tela mostra: o que aparece igual não fica vermelho. Em litros, isso é meia casa (0,05 L): 82,26 no menu contra 82,3 não fica vermelho. Em galões, meia casa é 0,05 gal ≈ 0,19 L: 82,1 L e 82,3 L aparecem os dois como 21,7 gal e não ficam vermelhos; 81,9 L (21,6 gal) fica (ajuste da revisão de 2026-11-15; antes eram 0,05 L em qualquer unidade).
- O menu continua com os litros mesmo com o combustível desmarcado; o texto diz "sem abastecer".
- Sem as variáveis (o `SdkSimulator`, outro jogo), o pedido de pit vem nulo do conector e nada aparece. Antes ele virava "nada marcado, 0 L".
- No treino não há caixa de pit, então nada aparece.
- Exemplos (testes): abastecer 82,3 L com 60 L marcados → **"no menu: 60 L" em vermelho**; com 106 L (o padrão do jogo em Oulton Park, o tanque cheio) → na cor normal; 82,3 → normal; 82,2 → vermelho; combustível desmarcado com 106 L → "no menu: sem abastecer" em vermelho; sem parada, nada.
- Implementação: `Calc/PitMenu.cs` (`Need`, `Compare`, `Shown`, `PitMenuFuel`); o texto em `Overlays/Fuel/FuelPresenter.cs`, que passa os litros por unidade (1 ou 3,785).

---

## 5.2 Voltas restantes em corrida por tempo
```
tempoRestante = SessionTimeRemain
ritmoLíder    = média das últimas 3 voltas válidas do líder geral
voltasLíder   = ceil(tempoRestante / ritmoLíder) (+ fração da volta atual do líder)
voltasVocê    = voltasLíder − (diferença de voltas entre líder e você)   // se você não for retardatário, igual ao líder
```
Sempre mostrar com "~" e o rótulo "estimado".

---

## 5.3 Gaps, intervalo e voltas atrás
- Fonte preferida: `CarIdxF2Time` (tempo atrás do líder, mantido pelo jogo). Alternativa: `CarIdxEstTime` + voltas.
- **Gap p/ líder da classe** = `F2Time(carro) − F2Time(líder da classe)`.
- **Intervalo** = `F2Time(carro) − F2Time(carro à frente na classe)`.
- **Voltas atrás:** `voltasLíder − voltasCarro` considerando `LapDistPct`: se ≥ 1 volta inteira → mostrar "+1L", "+2L".
- Formato: 1 casa no padrão ("+12,5"), 3 casas como opção ("+12,460"), a mesma para gap e intervalo (`StandingsSettings.GapDecimals`, decisão de 2026-11-15); "Líder" para o líder; "—" no intervalo do líder. Exemplos (Oulton Park, 2026-11-14): +13,312 → "+13,3"; +0,993 → "+1,0". Valor estranho num perfil editado à mão vira 1 casa (`RaceFormat.TableGapDecimals`).
- Só é líder quem tem posição (na volta de saída de um treino ninguém tem). Em treino/classificação o gap é a diferença para a melhor volta e não há "+1L" (docs/06 §Conferido no jogo).
- Implementação: `Calc/GapCalculator.cs`.

## 5.4 Relative (ordem física e gap)
```
dist     = LapDistPct(carro) − LapDistPct(você), normalizado para (−0,5, 0,5]
ordem    = maiores dist positivos acima (à frente), negativos abaixo
gapSeg   = EstTime(carro) − EstTime(você), ajustado: se dist e gap têm sinais opostos, somar/subtrair o tempo de volta de referência
sinal    = carro à frente → "−" (tempo até você chegar nele); atrás → "+"
voltaRel = (voltasCarro + LapDistPct carro) − (voltasVocê + LapDistPct você)
cor      = voltaRel ≥ +0,5 → vermelho (está voltas à sua frente); ≤ −0,5 → azul (você vai dar volta nele); senão branco
           só em corrida: em treino, classificação e warmup, sempre branco (decisão de 2026-11-15)
vazias   = acima: max(àFrente − carrosÀFrente, 0); abaixo: max(atrás − carrosAtrás, 0); sem você na lista, 0 e 0
```
Exemplos das linhas vazias (Oulton Park, 2026-11-14, com 4 à frente e 4 atrás; o overlay mostrou 4+1, 4+2, 3+4 e 1+4): 4+1 → 0 acima e 3 abaixo; 4+2 → 0 e 2; 3+4 → 1 e 0; 1+4 → 3 e 0; ninguém por perto → 4 e 4. Sempre 9 linhas, com você na 5ª. Cor em treino (Winton, 2026-11-14): você com 2 voltas e um carro com 14 → branco (em corrida, vermelho). Implementação: `RelativeCalculator.EmptySlots`, `RelativeEntry.LapColor`, `TableSessionRules`.
Aviso de classe mais rápida: carro atrás, classe com melhor volta média menor que a sua por > 2%, `gapSeg ≤ limite (2/3/5 s)`; texto "GTP #01 chegando · 2,1s atrás · ganhando 2,9s/volta" (diferença de ritmo médio).

## 5.5 Tendência de ritmo (no roadmap, fora da tela)
```
ritmo(carro) = média dos tempos das últimas 3 voltas válidas
tendência    = ritmo(carro) − ritmo(carro à frente na classe)     // s/volta; negativo = ganhando
|tendência| < 0,06 → "="; < 0 → "▲ 0,27" verde; > 0 → "▼ 0,31" vermelho
Líder ou carro no pit → "—"
```
No Relative, a referência é **você**: carro à frente se aproximando de você ou carro de trás se aproximando → verde ▲.

## 5.6 Perda no pit e posição após o pit (no Combustível; a projeção no Standings está no roadmap, fora da tela)
```
pitLane     = tempo perdido passando pelo pit lane vs. volta normal, medido nas suas paradas nesta pista (mediana); padrão 18 s
fuelRate    = vazão do carro em L/s, aprendida nas paradas (litros adicionados / tempo parado sem pneus); padrão 4,0
tireTime    = troca de 4 pneus se marcada no menu de pit; aprendido; padrão 8 s
service(f,t)= "Um depois do outro" → f + t ; "Ao mesmo tempo" → max(f, t)
loss        = pitLane + service(nextAdd / fuelRate, tireTime)
lossSemPneu = pitLane + nextAdd / fuelRate
projGap     = seuGapParaLíderDaClasse + loss
posApós     = 1 + nº de carros da classe com gap < projGap
delta       = posApós − suaPosiçãoNaClasse   → "P9 (−3)"
```
Exemplo (Na corrida): gap 12,46; loss = 18 + 82,3/4 + 8 ≈ 47 s → projGap 59,4 → à frente dele só ficam carros com gap < 59,4 → **P9 (−3)**, "4,2s atrás do #91". Sem pneus (~39 s) → **P8 (−2)**.
- Os gaps saem da mesma tabela do Standings (`PitStopModel.ClassStanding`): o líder da classe conta 0; um carro uma volta ou mais atrás, ou sem gap, fica sempre atrás de você (infinito, `GapForProjection`).
- A linha "VOCÊ APÓS O PIT" é inserida no Standings entre os carros corretos (ou no fim se o vizinho estiver oculto).
- Se o menu de pit mudar (sem pneus, menos combustível), recalcular na hora.
- Não mostrar quando a corrida não exige parada (salvo parada obrigatória).

## 5.7 Estimativa de ganho de iRating (±iR)
Fórmula usada pela comunidade (aproximação do sistema do iRacing; **mostrar como estimativa**). Calcular **por classe** em multiclasse.
```
BR1 = 1600 / ln(2)
Para cada piloto i com iRating Ri, N = nº de pilotos que largaram na classe:
  P(i vence j) = (1 − e^(−Ri/BR1)) · e^(−Rj/BR1)
                 / ( (1 − e^(−Rj/BR1)) · e^(−Ri/BR1) + (1 − e^(−Ri/BR1)) · e^(−Rj/BR1) )
  esperado_i   = Σ_j P(i vence j)  − 0,5          // soma inclui j = i, por isso −0,5
  fudge_i      = ((N/2) − posição_i) / 100
  ΔiR_i        = (N − posição_i − esperado_i − fudge_i) × 200 / N
```
- Arredondar para inteiro; usar posição atual na classe.
- Quem não largou/desconectou: regra própria (perde como último); documentar no código.
- Validar a implementação com resultados reais antes de publicar (a fórmula pode diferir do oficial em casos de borda).
- Pilotos sem iRating ficam fora da conta. Em sessão de teste o jogo manda iRating 1 só para preencher: tratado como "sem iRating".
- Implementação: `Calc/IRatingEstimator.cs`; por classe em `Calc/StandingsBuilder.cs`.

## 5.8 SOF (força do grid)
```
SOF = BR1 × ln( N / Σ e^(−Ri/BR1) )      // por classe e geral
```
Mostrar abreviado: 2.9k.

## 5.9 Stint e idade de pneu
- **Stint** = voltas (e tempo) desde a última saída do pit, sem cor própria. O stint em laranja a 85 % do máximo de voltas que o tanque permite ficou para depois da 0.1.0 (decisão 30 da auditoria de 2026-11-27; `docs/roadmap.md` › Depois da 0.1.0).
- **Composto:** vem do jogo (`CarIdxTireCompound`) — S seco / C chuva / outros compostos quando existirem.
- **Idade do pneu (estimada):** voltas desde a última parada **com troca**. Troca inferida: parada com tempo parado ≥ (tempo de troca aprendido × 0,8) ou mudança de composto. Parada curta → pneus mantidos. A idade fica laranja a partir de 30 voltas, fixo, sem opção (`TireAge.IsOld`, teste `TireAgeTests`; decisão 30 da auditoria de 2026-11-27).
  - Limitação: uma parada longa só de combustível também passa do limite e conta como troca. Enquanto o tempo de troca não é aprendido (Etapa 2.7), usa-se o padrão de 8 s.
- Paradas contam ao entrar no pit lane depois da bandeira verde; stint e pneus começam na verde (a volta de apresentação não conta).
- **Já saiu do box** (decisões de 2026-11-15): Stint e Pneu mostram "—" enquanto o carro não saiu do box e de novo quando ele volta para a garagem, em qualquer sessão.
  - **Na garagem** = fora do mundo (`TrackSurface` NotInWorld) e fora do pit lane. O box (`InPitStall`) e o pit lane não são garagem: ali o stint segue a regra de sempre (zerado no pit lane, recomeça na saída).
  - **Já saiu** quando, num quadro qualquer: (a) está na pista ou fora dela (OnTrack ou OffTrack) **e** não está no pit lane; ou (b) fora da garagem, já tem volta completada (`LapCompleted > 0`), última volta ou melhor volta (saiu antes de o app começar a olhar).
  - **Volta para a garagem:** quem já saiu e fica na garagem por 1 s ou mais (um quadro solto fora do mundo não conta) volta a "não saiu". Na saída seguinte só a pista conta (as voltas de antes não valem como saída), e o stint recomeça do zero; fora de corrida o pneu também (do treino se sai da garagem com o jogo do setup). Na corrida, um carro fora do mundo pode ser um reboque, e o pneu segue a regra das paradas.
  - Sessão nova (da quali para a corrida) recomeça tudo.
  - Exemplos: no treino de Winton, um carro 9:08 na garagem → "—" (antes, "0v · 9:08" e "S 0v"); no box e no pit lane → "—"; na pista → o stint começa em 0 na saída do pit lane; com 3 voltas, garagem às 900 s → ainda com stint nesse instante, "—" a partir de 901 s; box às 1000 s → "—" (as 3 voltas não contam); pista às 1020 s → stint 0v, 0:00, pneu 0v; às 1100 s, com 4 voltas → 1v, 1:20, pneu 1v. Fora do mundo por 0,5 s na pista → nada muda. Na corrida, no box depois de 5 s fora do mundo e 2 s parado → na saída, stint 0 e pneu mantido. Carro visto pela primeira vez parado no box com 3 voltas → já saiu; na garagem com 3 voltas → "—".
  - Implementação: `RaceTracker.IsOutOfPits`, `IsOnTrack`, `IsInGarage`, `RaceTrackerOptions.GarageDelaySec` (1 s), `CarTracking.HasLeftPits`.
- Implementação: `Tracking/RaceTracker.cs` (atualizado a cada frame na thread da telemetria, sem alocar; publica uma foto ~10 Hz).

## 5.10 Status do carro
| Status | Condição |
|---|---|
| OFF | `TrackSurface == OffTrack` por > 0,5 s |
| REB (rebocado) | sumiu da pista e reapareceu no pit sem passar pelo pit lane / flag de tow |
| DC | `TrackSurface == NotInWorld` ou piloto marcado como desconectado |
| Bandeira preta | `CarIdxSessionFlags` contém black |
| Azul | contém blue |
| Meatball | contém repair |
Prioridade de exibição: preta > meatball > OFF > REB > DC > azul.
- Fora de corrida, `NotInWorld` é só "na garagem": sem DC nem REB (conferido no jogo).
- REB: o carro aparece no box (`InPitStall`) sem ter entrado pelo pit lane, vindo da pista. **Verificar numa gravação real** como o jogo mostra o reboque dos outros.
- Desclassificado conta como bandeira preta.

## 5.11 Posições ganhas
`posiçõesGanhas = posiçãoLargadaNaClasse − posiçãoAtualNaClasse` (▲ positivo verde, ▼ negativo vermelho, — zero).
- Base: a ordem na volta de apresentação (`ParadeLaps`) ou no primeiro instante da verde. Se o app abriu com a corrida em andamento, usa `QualifyResults` do SessionInfo.
- Só em corrida.

## 5.12 Delta
- **O número é o delta do jogo** para a referência escolhida, só com o `_OK` dela (o significado conferido está no `docs/06`): `LapDeltaToBestLap` para "Sua melhor no evento", `LapDeltaToSessionBestLap` para "Sua melhor na sessão" (padrão) e `LapDeltaToSessionLastlLap` para "Última volta limpa". O app não calcula referência própria: a "Melhor da classe", com o perfil de tempo a cada 1 % da volta de cada carro, saiu em 2026-11-14.
- **Tempo da referência** (o "1:43,448" de "vs … · 1:43,448"): a volta que o jogo usa de fato. A cada passagem pela linha, para cada variável cujo `_OK` ficou ligado a volta toda (volta acompanhada desde a linha, sem pulo): `referência = tempoDaVolta − delta`, no último quadro antes da linha.
- **Antes da primeira volta conhecida**, e quando a referência pode ter mudado:
  - a melhor volta da sessão que o jogo publica (`LapBestLapTime`, cerca de 0,3–0,8 s depois da linha) vira a referência da sessão e, se for menor, a do evento; se ela melhora depois da primeira leitura da sessão, a volta que acabou foi limpa e vira também a última volta limpa;
  - a do evento atravessa as sessões da mesma inscrição (`SubSessionId`): treino → classificação → corrida. Na corrida de Oulton, as voltas 1 a 3 já tinham 1:41,081, da classificação;
  - uma volta acompanhada desde a linha, sem pit lane e sem nenhum quadro fora da pista, é tratada como limpa na própria linha: vira a última volta limpa, e a da sessão e a do evento se for mais rápida. Na linha seguinte, a referência implícita confirma ou corrige;
  - a do evento zera com a inscrição; a da sessão e a última limpa, com a sessão.
- **Sem o tempo da referência**, o número aparece do mesmo jeito; ficam "—" só o tempo e a volta prevista. Sem o `_OK`, o número também fica "—".
- **Número com 2 casas** (decisão de 2026-11-15; até então eram 3, e a 30 Hz o último dígito virava borrão): centésimos arredondados com o meio para longe do zero (`DeltaNumber.Hundredths`): −0,342 → **−0,34**; +0,215 → **+0,22**; −2,053 → −2,05; −0,004 → +0,00, na cor normal. O texto só vira string nova quando o centésimo ou o idioma muda (`DeltaNumberText`, regra 6).
- **Teto** (decisão de 2026-11-15): acima de `min(30 s, 30 % do tempo da referência)` (sem a referência, 30 s), o número vira "—", a barra fica vazia e a volta prevista fica "—"; o tempo da referência continua. Exatamente no teto ainda mostra. O teto vale para os dois lados (`DeltaNumber.Ceiling`, `Shown`).
  - Por quê: na corrida de Oulton Park, na volta 5, o carro ficou ~50 s parado na pista aos 11,3 %, e o jogo seguiu com o `_OK` ligado até +61 contra 1:43,434; o overlay mostrou "+61,192" com a barra cheia e "Volta prevista 2:44,640". A correção de 2026-11-14 (referência) não cobre esse caso: o delta é do jogo e está ligado. O mesmo aconteceu na volta 8 (+40, parado aos 5,6 %) e na classificação (+60, parado aos 3,2 %).
  - Por que 30 s / 30 % (o proposto, mantido depois das gravações): nas gravações de Oulton Park e de Winton, nenhum delta de volta andada passou de 5 s; acima disso foram só carros parados (o número sobe 1 s por segundo). Uma rodada ou uma escapada longa (+5 a +15 s) continua aparecendo. O limite aceito: em Winton o carro ficou 12 s preso fora da pista antes do reboque e chegou a +16, que ainda aparece; depois do reboque o jogo desliga o delta. Os 30 % pegam pistas curtas: numa volta de 60 s, o teto é 18 s.
  - Exemplos (testes): referência 103,434 → teto 30 s; +60,973 → "—"; +30,833 → "—"; +28,833 → "+28,83"; exatamente +30 → "+30,00"; −31 → "—"; referência de 60 s → teto 18 s (17,9 mostra, 18,1 vira "—"); sem a referência → 30 s.
- Volta prevista = tempo da referência + delta atual (`DeltaReferences.Predicted`).
- Setores: 3 setores iguais por LapDistPct; diferença = delta no fim − delta no início do setor (o S3 fecha com o delta de logo antes da linha). Um setor só tem valor se o delta daquela referência ficou ligado o setor inteiro (depois de uma saída de pista o jogo pode desligar o `_OK` e voltar com o delta zerado) e sem pulo; depois de um pulo, a medição recomeça na fronteira seguinte. Uma posição um pouco negativa (até −0,001) logo depois da linha conta como a linha.
- Barra: `fração = min(1, |delta| / escala)`; esquerda verde se negativo.
- Exemplos (corrida de conferência em Oulton Park, 2026-11-14, Mercedes-AMG GT3):
  - volta 4, de 100,962 s, com o jogo comparando com 101,07 e com 103,43: delta logo antes da linha −0,108 e −2,472 → referências **101,07** (evento) e **103,43** (sessão e última limpa). A volta 4 teve 0,8 s fora da pista e não conta como limpa;
  - volta 4 aos 60 %: dB −0,820 e dSB −2,053 → "vs Sua melhor no evento · 1:41,070", prevista **1:40,250**; "vs Sua melhor na sessão · 1:43,430", prevista **1:41,377**;
  - voltas 1 a 3: o jogo dava o delta do evento com o `_OK` ligado, e o overlay mostrava "—" por 258 s porque o tempo da referência era nulo. Agora o número aparece;
  - volta 7: o `_OK` desligou entre 8,6 % e 13,8 % e voltou zerado; a volta fechou com 114,9 s e +1,17, o que daria uma "referência" de 113,7. A referência continua a anterior, e o S1 fica "—";
  - início da volta 6: `LapDistPct` −0,0000 logo depois da linha; a volta vale normalmente.
- Implementação: `Tracking/LapDeltaTracker.cs` (`DeltaReferences`, `DeltaReferenceTimes`, setores das 3 referências). Textos e barra em `Overlays/Delta/DeltaPresenter.cs`.

## 5.13 Tendência de temperatura da pista
Guardar leitura a cada 30 s; tendência = `temp(agora) − temp(agora − 20 min)` (ou desde o início, se menor). Mostrar "▲ +3° nos últimos 20 min".
- Implementação: `Tracking/TrackTempTrendTracker.cs` (roda sempre, mesmo com o overlay escondido; recomeça a cada sessão). Arredondado para graus inteiros na unidade escolhida; 0° vira "estável".
- Nas barras do Standings e do Relative (decisão de 2026-11-15): o mesmo valor ao lado da temperatura da pista, sem os minutos ("Pista 38°C ▲ +3°"), em °C como a temperatura da barra; estável ou sem tendência, só a temperatura. Sem conta nova: o texto sai do `SessionPresenter.TrendValue` e é refeito só quando a tendência muda (a cada 30 s).

## 5.14 Vento relativo ao carro
`ângulo = WindDir − YawNorth(carro)` (graus), seta girada; "ao norte" = WindDir puro.
- Implementação: `Calc/Wind.cs`. Fora do carro (sem `YawNorth`) a seta passa a ser em relação ao norte.
- **Nas barras do Standings e do Relative** (item Vento, L.16; `Wind.ArrowDegrees` e `Wind.Arrow`): o mesmo ângulo, com a opção do Sessão (ao carro ou ao norte), vira uma seta de texto de 8 direções, a mais perto do ângulo (0° = ↑, sentido horário, de 45° em 45°; o meio do caminho vai para a seguinte). Exemplos (testes `Wind_arrow_has_eight_directions` e `Wind_arrow_follows_the_session_option`): 0° e 22,4° → ↑; 22,5° → ↗; vento a 155° com o carro a 90° → 65° → ↗ ("↗ 12 km/h"); o mesmo vento ao norte → 155° → ↘; 337,5° e 359,9° → ↑; −45° → ↖. A velocidade vai arredondada para o inteiro na unidade das Configurações (12 km/h = 7 mph).

## 5.15 Mapa da pista
- Primeira volta válida numa pista: amostrar posição XY (velocidade + yaw integrados, ou variáveis de posição se disponíveis) a cada 0,5% de LapDistPct; suavizar; fechar o laço; salvar normalizado.
- Desenhar carros por interpolação do LapDistPct no traçado salvo.
- Pit lane: amostrar na primeira passagem pelo pit.
- **Carro próximo** (opção "Perto de mim"): distância pela pista entre o carro e você, contando a virada da linha de chegada: `d = |pct − meuPct|`, `distância = min(d, 1 − d)`. É próximo até 8 % da volta, com a borda incluída (`distância ≤ 0,08`). Com essa opção, o Mapa só desenha os carros próximos de você; a regra não vale para o seu carro nem para os carros no pit (que aparecem quando "Pit lane e carros no box" está ligado). Sem o seu carro no snapshot, não filtra. Exemplos: 0,97 e 0,02 estão próximos (0,05); 0,92 e 0,04 não estão (0,12). Implementação: `Calc/MapProximity.cs`.
- **Próximas curvas** (a visão padrão do Mapa, `docs/04` §8; implementação: `Calc/NextTurnsMap.cs`, testes em `NextTurnsMapTests`):
  - **Trecho do alcance** (define a escala, o zoom): alcance `A` à frente (200, 400 ou 800 m) e `0,25 × A` atrás. Numa pista de comprimento `L` com `1,25 × A > L`, o trecho é a volta inteira na mesma proporção: `L / 1,25` à frente e o resto atrás. Exemplos: Interlagos (4,31 km) com 400 m → 400 à frente e 100 atrás (200 → 50; 800 → 200); 0,9 km com 800 m → 720 à frente e 180 atrás; 500 m com 400 m → 400 e 100 (a conta exata ainda cabe).
  - **Trecho desenhado, até a borda** (ajuste de 2026-11-14, depois da corrida em Oulton Park; `NextTurnsMap.Visible`): com a seta, a direção e a escala do desenho, segue os pontos do traçado (200 por volta) a partir de você, para a frente e para trás, até o primeiro que sai da forma. A forma é a caixa `0 ≤ x ≤ largura`, `0 ≤ y ≤ H` ou o círculo `(x − largura/2)² + (y − H/2)² ≤ (H/2)²`, as duas com a metade do contorno de folga (`6 × largura / 300` px; 5,72 px na caixa M). O trecho vai até esse ponto, em metros pela pista, e o recorte da forma corta o pedaço que passa da borda; o que volta a entrar depois não aparece. Os carros, a linha de chegada, os setores e o pit lane entram por esse trecho (a regra de "quem entra" abaixo, com ele no lugar do trecho do alcance). Nunca passa de uma volta: para trás, no máximo o que falta para a volta; se nenhum ponto sai, é a volta inteira dividida como o trecho do alcance (`L / 1,25` à frente). Passa uma vez por ponto, sem alocar.
    - **Exemplos** (caixa M, 400 m): num quadrado de 8 km (lados de 2000 m, um ponto a cada 40 m), você no meio de um lado, com 1000 m de reta para cada lado. Retangular: a borda de cima fica a 400 m (o alcance) e a de baixo a 100 m; com a folga (15 m), o primeiro ponto fora é o de **440 m à frente** e o de **120 m atrás**. Redonda (escala de 100 %): o topo do círculo fica a 400 m (o alcance) e o fundo a 200 m; com a folga (18 m), o primeiro ponto fora é o de **440 m** e o de **240 m**. Antes o trecho parava em 400 e 100 m nas duas formas. Na mesma reta, na retangular, um carro a 430 m à frente entra (com o trecho do alcance ficava fora), um a 450 m não; atrás, 110 m entra e 130 m não.
    - **Curva que sai pela lateral:** quadrado de 4 km (um ponto a cada 20 m), redonda, você 25 m antes de uma curva de 90° à esquerda: depois da curva a pista corre 7,9 px acima da seta, para a esquerda, e sai do círculo com a folga 309 m depois da curva; o primeiro ponto fora fica a **345 m** de você e, atrás, a **235 m** (a reta chega ao fundo a 200 m). Medido a cada metro, todo ponto até o último ponto dentro cabe no círculo com o contorno; o recorte corta o pedaço até o fim.
    - **Volta inteira:** um círculo de 0,9 km com 800 m cabe inteiro nas duas formas: 720 à frente e 180 atrás, a volta.
  - **Distância com sinal** (a de "Perto de mim", agora com sinal): `d = pct − meuPct`; se `d > 0,5`, `d −= 1`; se `d ≤ −0,5`, `d += 1`; metros = `d × L` (positivo à frente). Exemplos em Interlagos, você em 0,98: o carro em 0,05 está a +301,7 m (0,07 da volta, pela linha de chegada); o de 0,95, a −129,3 m. Em fração: 0,02 visto de 0,97 dá +0,05; 0,97 visto de 0,02 dá −0,05. O Radar (§5.16) usa a mesma conta (`MapProximity.SignedDistance`).
  - **Quem entra no trecho:** a distância à frente, `f = (pct − meuPct) mod 1` vezes `L`; entra se `f ≤ à frente`, ou, senão, se `L − f ≤ atrás` (aí fica a `−(L − f)`). Com o trecho menor que meia volta é a distância com sinal acima. Exemplos com 400 m em Interlagos, você em 0,98: 0,05 entra a +301,7 m; 0,08 fica fora (431 m); 0,96 entra a −86,2 m; 0,95 fica fora (129,3 m atrás). Na volta inteira (0,9 km com 800 m, você em 0,5), todo carro entra: 0,20 a +630 m (pelo lado curto seriam 270 m atrás), 0,29 a +711 m, 0,31 a −171 m, 0,48 a −18 m. Posição inválida (NaN) fica fora.
  - **Escala fixa (retangular):** a seta fica a 1/5 da altura `H` da caixa, a partir de baixo, e o alcance à frente ocupa os 4/5 de cima: `px por metro = 0,8 × H / à frente`. Exemplos: caixa M (286 × 190,7) com 400 m → 0,3813 px/m (os 100 m atrás ocupam 38,1 px, 1/5 da altura); caixa P (208 × 138,7) com 200 m → 0,5547; caixa G (364 × 242,7) com 800 m → 0,2427; volta inteira de 0,9 km numa caixa de 200 px → 200/900 px/m. Para desenhar, metros viram unidades do traçado pelo perímetro: `px por unidade = px por metro × L / perímetro` (um quadrado de lado 1 tem perímetro 4; numa pista de 4 km, com 0,4 px/m, dá 400 px por unidade).
  - **Direção "para cima":** a corda do traçado entre o ponto `t` antes e `t` depois de você, com `t = max(25 m / L, 1 / 200 da volta)`; o ângulo é `atan2(Δy, Δx)` no traçado. Não usa a direção do carro nem o quadro anterior: numa rodada o mapa não gira, e num pulo de posição vai direto para a direção nova. Exemplos: num círculo anti-horário começando no leste, em 0 a direção é o norte (90°), em 0,25 o oeste (180°), em 0,5 o sul (−90°); num quadrado de 4 km, no meio de um lado a direção do lado (0°), no canto 45°, e 10 m depois do canto entre 45° e 90° (ainda virando).
  - **Para a tela:** gira por `90° − direção` em volta do seu ponto, multiplica pela escala e põe o seu ponto em (largura/2, 0,8 × H) na retangular e (largura/2, 2/3 × H) na redonda. Caixa 300 × 200, indo para o leste: você em (150, 160); 0,1 unidade a leste com 100 px por unidade fica em (150, 150) e 0,1 ao norte em (140, 160), à esquerda.
  - **Quando vale:** com a visão escolhida, o seu carro na pista (`IsOnTrack` e fora da garagem), posição na volta entre 0 e 1 e o comprimento da pista informado. Na garagem, fora do carro, assistindo outro carro, sem posição ou sem o comprimento, mostra a pista inteira até o carro voltar. Fora da pista e no pit lane continua; no pit, a seta vai para o pit lane gravado (`TrackMap.CarAt`) e a direção é a da pista no mesmo ponto da volta.
  - **Carro ao lado na borda:** os lados que acendem e a cor vêm do Radar (§5.16): `Radar.Sides` e `Radar.Alert` (laranja com um lado, vermelho com os dois lados ou dois carros do mesmo lado). Clear, Off → nada; Left, Right → laranja; LeftAndRight, TwoLeft, TwoRight → vermelho. Vale com o carro na pista em próximas curvas (`NextTurnsMap.Shows`), com ou sem traçado (L.16): sem traçado, acende em volta da frase de espera, na forma escolhida; na garagem, fora do carro ou na pista inteira, nada (teste `RadarOverlayTests`).
  - **Forma redonda** (ajuste de 2026-11-14, depois do treino em Winton): o círculo tem o diâmetro da altura `H` da caixa, centrado (raio `R = H/2`). A seta fica a 1/3 da altura, a partir de baixo (y = 2/3 × H, ou seja, `R/3` abaixo do centro), e uma reta do tamanho do alcance chega ao topo do círculo (`RoundReachShare` = 1, decisão do Guilherme depois da corrida em Oulton Park, 2026-11-14): `px por metro = 2/3 × H / à frente = 0,6667 × H / à frente` (o alcance vale `4/3 × R`). A escala continua fixa (sem zoom por curva) e a retangular não muda.
    - **De 65 % para 100 %:** depois do treino em Winton a escala era de 65 % (`0,4333 × H / à frente`), o maior valor redondo com que o alcance inteiro cabia no círculo quando a pista vira 90° logo na seta (o fim ficava a `0,9286 × R` do centro; com a metade do contorno, `0,06 × R`, 0,9886). Com o trecho até a borda, a pista enche o círculo de qualquer jeito e esse motivo acabou; com 100 %, o alcance quer dizer o mesmo nas duas formas (uma reta do alcance chega à borda de cima) e as curvas ficam 1,54 vez maiores.
    - **Curva de 90° logo na seta:** o fim do alcance fica a `√((4/3)² + (1/3)²) × R = 1,374 × R` do centro, fora; o trecho desenhado para na borda lateral, que na altura da seta fica a `√(8/9) × R` para o lado: `alcance / √2` de pista (141 m com 200, 283 m com 400, 566 m com 800). Quem quiser ver mais pista nas curvas escolhe um alcance maior.
    - **Trecho atrás:** uma reta para trás chega ao fundo a 50 % do alcance (o fundo fica a `R/3 × 2 = 2/3 × R` da seta, metade dos `4/3 × R` do alcance): 200 m com 400. Os 25 % do trecho do alcance, de lado, ficam a `√2/3 × R` do centro.
    - **Exemplos:** caixa M (286 × 190,7, R = 95,33) com 400 m → 0,3178 px/m; a seta em y = 127,11; uma reta de 400 m chega a y = 0 (o topo) e os 100 m atrás, a y = 158,89; caixa P (208 × 138,7) com 200 m → 0,4622; caixa G (364 × 242,7) com 800 m → 0,2022. A mesma curva fica com 83 % do tamanho da retangular (2/3 contra 0,8 × H); com 65 % eram 54 %.
- Implementação: `Tracking/TrackMapTracker.cs` — posição por `Speed` × `YawNorth` a cada quadro; o erro de fechamento é distribuído ao longo da volta; média móvel de 5 pontos (2 passadas); normalizado para 0–1 no maior lado. Volta com pit, saída da pista, pulo ou pausa não serve. Pit lane: só passagem completa entrando da pista; caminho encaixado entre o ponto de entrada e o de saída do traçado. Arquivo em `data/track-maps` (`Settings/TrackMapStore.cs`).
- Encaixe no mapa oficial (`Tracking/TrackMapAlign.cs`): Procrustes sem espelhar, testando os dois sentidos e qualquer deslocamento da linha de chegada (o desenho do jogo não diz onde começa nem o sentido). Erro médio acima de 5% do tamanho da pista = não é a mesma configuração: o oficial continua na tela (o desenho nunca gira), o gravado só é salvo e o log diz o erro, o deslocamento e o sentido. Antes de 2026-10-23 só ±2% de deslocamento e um sentido eram testados, e o gravado entrava mesmo sem encaixar: o mapa girou ~90° em Navarra na corrida de 2026-10-15.

## 5.16 Radar
- `CarLeftRight` do jogo (livre, esquerda, direita, ambos, dois à esquerda, dois à direita).
- Seta de carro mais rápido atrás: mesma regra do aviso de classe mais rápida (5.4).
- "Com carro ao lado" (antes "Mostrar só com carro ao lado"; `RadarAppear.CarsNearby`): visível quando `CarLeftRight != livre` + 1 s de atraso para sumir, nas sessões marcadas no "Mostrar em" (L.19).
- Implementação: `Calc/Radar.cs` (carros mais próximos pela distância na pista, até 8 m, distribuídos pelos lados informados; um de cada lado: o de menor CarIdx à esquerda, para não trocar de lado a cada quadro) e `Rules/HideDelay.cs`.
- **Com carro chegando** (L.16, decisão de 2026-11-15; o padrão de perfil novo; `docs/04` §7). Testes em `RadarApproachTests` (pista de 5 km: 0,001 da volta = 5 m) e `RadarOverlayTests`.
  - **Distância:** `metros = carros × 5`: 2 carros → 10 m, 3 → 15 m, 5 → 25 m. A de saída tem 5 m de folga: 15, 20 e 30 m (`Radar.ApproachMeters`, `ApproachExitMeters`).
  - **Quem conta:** os outros carros fora do pit lane, no mundo (`Surface != NotInWorld`) e com posição na volta entre 0 e 1. A distância é a do §5.15 com sinal (`MapProximity.SignedDistance` vezes o comprimento da pista), contando a virada da linha de chegada: você em 0,999, o carro em 0,002 está **15 m à frente** e o de 0,997, **10 m atrás**.
  - **Quando não dá para medir** (`Radar.CanMeasureApproach`): com você no pit lane, sem posição ou sem o comprimento da pista (o jogo não informou), a distância é infinita e vale só o carro ao lado, com a espera de 2 s do modo escolhido.
  - **Aparece** (`VisibilityRules.ShouldShow` com `RadarAppear.CarsApproaching`; desde a L.19, só nas sessões marcadas no "Mostrar em", `VisibilityRules.InSession`, docs/11 §Tipos de sessão): no carro e com carro ao lado (`CarLeftRight`), ou com o carro mais perto (`Radar.NearestMeters`) a até a distância, borda incluída (com 1 mm de folga para o arredondamento da fração). Com 3 carros, você em 0,5: o carro em 0,4970 (15 m atrás) faz aparecer, o de 0,4969 (15,5 m) não, o de 0,5030 (15 m à frente) sim. Ao lado vale mesmo longe pela posição (dados atrasados).
  - **Folga e espera** (`Rules/ApproachHold.cs`): entra a ≤ 15 m; com carro dentro, a distância passa a ser a de saída, 20 m, e só sai acima dela; depois que o último sai, some **2 s** depois (o "com carro ao lado" continua com 1 s). Exemplo, em segundos: 18 m em 0 não entra; 15 m em 1 entra; 19 m em 2 e 20 m em 3 continuam; 21 m em 4 já está fora, mas o radar fica (espera); 18 m em 4,5 ainda aparece (1,5 s depois do último quadro dentro) e não entra de novo, porque fora a distância volta a 15 m; em 5,5 (2,5 s) some; 15 m em 6 aparece de novo. Nas outras distâncias, a mesma folga de 5 m (10/15, 25/30).
  - **O desenho** (`Radar.Around`): primeiro os ao lado (`Alongside`, com o lado que o jogo informa), depois o mais próximo atrás e o mais próximo à frente, na sua coluna (lado nenhum), até a distância de saída; no máximo 4. Exemplo, você em 0,5, com carro à esquerda e até 20 m: o #3 em 0,5006 fica à esquerda, 3 m à frente; atrás, o #4 em 0,4978 (11 m), e não o #6 em 0,4970 (15 m); à frente, o #5 em 0,5024 (12 m). Com dois carros do mesmo lado e duas vagas, só os dois ao lado. O #4 em 0,5042 (21 m) e o #5 em 0,4955 (22,5 m) ficam fora dos 20 m; um carro no pit lane, um fora do mundo e um sem posição ficam fora sempre. Se o jogo diz que há carro de um lado e o `Alongside` não acha ninguém a até 8 m (dados atrasados), o carro da sua coluna mais perto de você, a até a distância de entrada (15 m com 3 carros), passa para aquele lado, com os mesmos metros; sem nenhum na coluna até essa distância, entra um carro de reserva ao lado (0 m; o segundo, 5 m atrás). Assim o mesmo carro não aparece duas vezes (`RadarViewModel.PlaceMissing`). Exemplos (`RadarOverlayTests`), com o #01 11 m atrás e o #3 12 m à frente: com carro dos dois lados, o #01 vai à esquerda e o #3 à direita; com dois à esquerda, os dois vão à esquerda, sem reserva. Com carro à esquerda e o #01 18 m atrás, ele continua na sua coluna e a reserva entra à esquerda, a 0 m.
  - **No círculo** (`Overlays/Radar/RadarLayout.cs`, caixa de 132 unidades, raio 66): do centro à borda, 14 m (`Radar.ViewMeters`): 4,714 unidades por metro. Colunas: a sua no centro (x = 66) e as do lado a 22 unidades (44 e 88). Ao lado, 3 m à frente: y = 66 − 14,1 = 51,9. Chegando, 11 m atrás: y = 66 + 51,9 = 117,9 (inteiro dentro). O carro chegando para com o centro a 54,5 unidades do centro (66 − 9,5 da metade do carro − 2 da ponta e do contorno), cerca de 11,6 m: a 20 m fica em y = 120,5, preso na borda por dentro; o carro ao lado vai até a borda (y = 132 a −20 m) e é cortado pelo círculo.
  - **Sem alocar:** `Around` e `NearestMeters` passam uma vez pelos carros, sem alocar (teste com 32 carros, 0 bytes em 10 000 chamadas); o ViewModel do Radar, 0 bytes em 800 quadros.

## 5.17 Licença
`LicString` do jogo ("B 3.21"); classe = letra; SR = número. Formatos: "B 3.21" / "B" / "3.21" colorido.
- Licença de preenchimento: com iRating 0 ou 1, "R 0.00" (a IA, visto em Oulton Park em 2026-11-14) e "R 0.01" (sessão de teste) ficam como "sem licença", como o iRating. "R 0.00" de quem tem iRating de verdade, "R 2.50" ou "D 0.00" ficam. Uma sessão em que ninguém tem iRating nem licença é **sem rating**: Standings e Relative tiram o bloco Lic · iR · ±iR (docs/04 §1 Regras). Sem pilotos ainda (sessão não lida), conta como com rating. Implementação: `SessionInfoParser.DriverLicense` (conector) e `TableSessionRules.AnyRated` (Core).

## 5.18 Unidades
°F = °C × 9/5 + 32 · mph = km/h ÷ 1,609 · galões = L ÷ 3,785. Toda conta interna em SI (L, m/s, °C).

## 5.19 Volante (Inputs)
- Formato pelo carro (`Calc/SteeringWheel.cs`): palavras inteiras do nome do carro; protótipo (GTP, LMDh, LMP1/2/3, DPi, P217, P320, 963, ARX-06, M Hybrid, V-Series.R…), fórmula moderno (F3, F4, iR-04, Super Formula, IR18, W12/W13, FW31, Pro Mazda, USF 2000…); sem pista no nome, a classe (LMP2, GTP, P2, P3 = protótipo); o resto redondo (inclui Skip Barber, Formula Vee, FF1600 e os antigos, de volante redondo).
- Batente: |ângulo| ≥ 98% de `SteeringWheelAngleMax`. Graus na tela = −ângulo (o jogo dá positivo para a esquerda).
- Nível de TC: ver §5.21. Barra de RPM: ver §5.22.

## 5.20 Setores
- Setores da pista: `SplitTimeInfo.Sectors` do SessionInfo (início de cada setor em LapDistPct, na ordem de `SectorNum`); válidos se começam em 0, crescem e ficam abaixo de 1; senão, terços da volta (`Tracking/SectorTimesTracker.cs`, `SectorTimes.StartsFor`).
- Todos os carros, a cada quadro: quando o LapDistPct passa uma fronteira, o instante é interpolado entre os dois quadros (`t0 + (fronteira − p0) / (p1 − p0) × Δt`, com a virada da volta). Tempo do setor = passagem no fim − passagem no início.
- Um setor só vale se o carro o fez inteiro: começou na fronteira (quem entra no meio perde o primeiro), sem pit lane, box ou fora da pista, sem pulo (> 5% da volta num quadro) nem pausa (> 0,5 s entre quadros); entre 1 s e 10 min.
- Melhor por setor: o seu, o da sua classe e o da sessão; zeram quando muda a sessão (treino → quali → corrida) ou a pista. Volta ideal = soma dos seus melhores setores (só com todos).
- Cores (`Overlays/Sectors/SectorsPresenter.cs`): roxo se ≤ melhor da classe (ou da sessão) + 0,5 ms; verde se ≤ o seu melhor + 0,5 ms; senão amarelo.
- **Linha Atual** (decisão de 2026-11-15; `SectorTimes.ProgressOf`), setor a setor:
  - antes do setor em que você está: o tempo, ou **"—"** se ele não foi medido (pit, fora da pista, reboque, pulo, volta que começou no meio);
  - o setor em que você está: o tempo correndo se está sendo medido; **"—"** se já não vai valer (saiu da pista nele, entrou no meio, está no pit);
  - depois dele: **vazio** (ainda vem);
  - sem saber onde você está (fora do mundo, num reboque, antes do primeiro quadro): só o que já tem tempo aparece; o resto fica vazio.
  - Até então, todo setor sem tempo a partir do atual ficava vazio, inclusive quando a medição da volta nem tinha começado: no print de Oulton Park (volta 5, 7 setores), a coluna Atual ficou toda em branco com a volta marcando 1:13,207. O carro saiu da pista aos 5,7 % e ficou parado aos 11,3 %, ainda no S1. Agora: S1 "—", S2 a S7 vazios.
  - Exemplos (testes): S4 em curso há 4,25 s, com S1 12,000, S2 sem tempo e S3 18,000 → "12,000 · — · 18,000 · 4,250 · · · ".
- **Posição um pouco negativa na linha:** como no Delta (§5.12), um `LapDistPct` de até −0,001 conta como a linha (0). Em Oulton Park, no início da volta 6, o −0,0000 fazia o Setores perder a passagem pela linha: o S1 daquela volta nunca podia valer e a volta 6 continuava com os setores da volta 5 guardados (a volta 6 também saiu da pista no S1, então ali o "—" acabou certo por outro motivo). Teste `A_slightly_negative_position_after_the_line_is_the_line` (`SectorTimesTrackerTests`), que falha sem a correção.
- Exemplo (testes): setores em 0 / 25% / 60%, volta de 60 s a velocidade constante → 15 · 21 · 24 s; um carro da classe em 58 s → melhor da classe 14,5 · 20,3 · 23,2.

## 5.21 Nível de TC (Inputs)
- O jogo informa só a regulagem do controle de tração (um número com casas decimais), não quando ele age (`docs/06`). `Calc/TractionControl.cs`: nível = regulagem arredondada para o inteiro mais próximo, com o meio para cima; negativo vira 0; acima de 99, 99; sem a regulagem (carro sem TC) ou valor que não é número, nulo.
- Pílula: "TC n" em cor neutra, sem destaque, se o nível ≥ 1 (até 2026-11-14 ela acendia em azul; veja `docs/04` §4); apagada com "TC ×" se o nível é 0 (desligado) ou nulo (sem TC).
- Exemplos (testes): 3,0 → 3 ("TC 3"); 2,4 → 2; 2,5 → 3; 0,6 → 1 ("TC 1"); 0,4 → 0 (apagada); sem a variável → nulo (apagada).

## 5.22 Barra de RPM (Inputs)
Decisão de 2026-11-15 (melhorias dos overlays C). Implementação: `Calc/ShiftLight.cs`, testes em `ShiftLightTests`.
- **Dados:** as luzes de troca do carro do jogador, que o jogo manda no SessionInfo (`docs/06`): marcha lenta, primeira luz, ponto de troca, pisca e limite do motor. O app não inventa o ponto de troca: sem a primeira luz ou o ponto de troca, não há barra.
- **Conferência (`ShiftLight.Create`):** primeira luz e ponto de troca precisam ser números positivos, com a primeira ≤ ponto de troca; senão, nulo. O pisca só vale acima do ponto de troca (senão, nulo: o carro não pisca). O fim da barra é o limite do motor quando ele fica acima do ponto de troca, senão o pisca, senão o próprio ponto de troca. A marcha lenta só vale entre 0 e a primeira luz; senão a barra começa em 0.
- **Fração:** `(rpm − marcha lenta) / (fim − marcha lenta)`, entre 0 e 1; RPM inválido dá 0.
- **Estado:** `rpm ≥ pisca` → piscar; `rpm ≥ ponto de troca` → trocar; `rpm ≥ primeira luz` → perto; senão normal. Cores (`docs/02`): normal `text-muted` #9AA1AD, perto `warning` #E8C547, trocar e piscar `danger` #FF7A7A.
- **Pisca:** acesa e apagada a cada 125 ms (4 vezes por segundo), pelo relógio da sessão: `⌊t × 8⌋` par = acesa.
- **Exemplos (testes), com os carros das corridas de conferência de 2026-11-14:**
  - Mercedes-AMG GT3 em Oulton Park (marcha lenta 1447, primeira 6600, troca 7200, pisca 7777, limite 7900): 6000 → normal, 0,7056; 6600 → perto, 0,7985; 7200 → trocar, 0,8915; 7777 → piscar, 0,9809; 7937 (o maior RPM da gravação, no limitador) → piscar, 1.
  - Mazda MX-5 Cup em Winton (875, 5600, 7200, pisca 7700, limite 7525): o pisca fica acima do limite e nunca chega (a gravação não passou de 7484); 5600 → perto, 0,7105; 7200 → trocar, 0,9511; 7484 → trocar, 0,9938.
  - Valores estranhos: pisca 7000 com troca 7200 → sem pisca; sem limite → a barra vai até o pisca (7777); sem limite e sem pisca → até o ponto de troca; primeira luz 7300 acima da troca 7200 → sem barra.
- **Desempenho:** nada aloca. A barra é desenhada a 60 Hz (a taxa do Inputs): a largura muda em passos de 0,5 % e a cor só quando o estado muda, com os valores prontos (`Overlays/Inputs/RpmBarPresenter.cs`); teste `InputsRpmBarTests.Sixty_hz_frames_do_not_allocate` (0 bytes em 900 quadros).

## 5.23 Escala inicial dos overlays
Decisão de 2026-11-15 (melhorias dos overlays C), com a regra trocada em 2026-11-27 (L.34; Guilherme: "Acho que deveria até ser menor a escala", "Não passar de 100%" e "Fechado"). Implementação: `Calc/InitialOverlayScale.cs`, testes em `InitialOverlayScaleTests`.
- **Quando vale:** num perfil criado do zero (primeira execução, arquivo de perfil que não abre, Configurações › Restaurar padrões) e no botão "Padrão" do modo edição, que volta o overlay para a escala da regra na tela em que ele está (até 2026-11-27, 100 %). Um perfil salvo mantém a escala que tem; "+ Novo perfil" é cópia do ativo e leva a escala dele; overlay que falta num perfil salvo nasce a 100 %. O "Restaurar este overlay" da tela de configurar também volta para essa escala, na tela do overlay (D2, decisão do Guilherme de 27/11; até ali, 100 %), e a primeira pílula de escala, "Tela · N%", é ela (D3; `InitialOverlayScale.Pills`: a da tela e depois 85, 100 e 115 %, sem repetir a da tela). A tela do overlay: a da maior parte dele, se ele está na tela; senão a da posição salva; senão a tela dos overlays (`OverlayManager.ScreenScaleFor`).
- **Posições padrão:** as distâncias entre vizinhos usam o tamanho de cada um já com a escala dele (o Combustível ao lado do Relative, o Setores embaixo do Delta, as partes do Inputs separado lado a lado). A regra inteira, com os tamanhos reais, está logo abaixo, em "Posições padrão com os tamanhos reais".
- **Monitor:** a tela dos overlays, onde eles nascem (L.20, `docs/11` §Monitores; até a L.20, o principal): a escolhida ou, em "Na tela do jogo", a do jogo, e a principal com o jogo fechado. Na primeira abertura, escolher outra tela na introdução refaz a escala do perfil que acabou de nascer (`Profile.WithInitialScale`).
- **Regra (desde 2026-11-27):** altura lógica = altura em pixels físicos (o monitor inteiro, com a barra de tarefas) ÷ escala do Windows naquele monitor. Os overlays e as partes do Inputs separado nascem com:
  - **a conta:** escala = 0,85 × altura lógica ÷ 1080, no passo de 5 % mais perto (a escala do overlay anda em 5 %);
  - **o piso:** escala do overlay × escala do Windows ≥ 0,85, para o texto (a base de 13 px) nunca ficar abaixo de uns 11 pixels reais; se a conta dá menos, a escala sobe até o piso, no passo de 5 % de cima;
  - **o teto:** 100 %; nenhum perfil novo nasce acima disso.
  - Monitor desconhecido (altura 0 ou escala inválida), ou erro ao lê-lo: 100 %, e o log avisa.
  - Assim um monitor que o Windows já aumenta (125 %, 150 %) não ganha um segundo aumento. Até 2026-11-27 a regra era 115 % com 1440 px lógicos ou mais e 100 % abaixo; os rótulos de 9 a 11 px eram o problema de 15/11, e o piso continua cuidando deles.
- **Posições padrão com os tamanhos reais (L.14, decisão de 2026-11-15):** implementação em `PlacementMath.DefaultPosition`/`DefaultLayout`, testes em `PlacementMathTests`; o que se garante em cada tela está no `docs/04` (convenções, "Posições padrão"). Substitui a regra da L.13, que contava com tamanhos fixos (Standings 560×400, Relative 352, Combustível 290, Delta 150 de altura, Setores 160) e com a largura do próprio overlay medida antes de o conteúdo aparecer (o Combustível media 0×0 e nascia em cima do Relative).
  - **Tamanhos de referência** (o corpo com a cena de exemplo do modo edição, as opções padrão, medidos com `tools/qa/edit-mode.ps1 -OnlyGrid` em 1920×1080 a 100 %, pixels lógicos a 100 %; a 115 % a medição deu estes × 1,15): Standings 858×438, Relative 443×314, Inputs 355×132, Combustível 294×421, Session 286×259, Delta 286×91, Radar 160×160, Mapa 307×212, Setores 333×171; as partes do Inputs separado usam o fantasma (gráfico 230×110, pedais 80×120, volante 90×120).
    - **Medidas de 2026-11-16, depois da L.17** (2K a 100 %, os 9 com os padrões de fábrica): Standings 809×405, Relative 439×284, Inputs 355×132, Combustível 294×326, Session 286×159, Delta 286×91, Radar 160×160, Mapa 307×212, Setores 333×171. Inputs, Delta e Setores passaram a referência (o Setores ganhou o título de 14,3 px e a volta ideal em legenda); o Radar ficou com o círculo da L.16 (era 230×213, a caixa antiga). Standings, Relative, Combustível e Session mediram menos e **ficam com a referência de 2026-11-15**: a conta usa o maior entre a referência e o real, e a folga cobre o que cresce na corrida (a faixa de classe mais rápida no Relative, a conta da parada e a faixa "entre no box" no Combustível, mais itens no Session); baixar só aproximaria os vizinhos. Teste `No_overlay_measured_bigger_than_its_reference`.
    - **Completo com o "tudo ligado"** (medido a 115 % e dividido por 1,15): Standings 964×441, Relative 439×316, Inputs 379×150, Combustível 294×439, Session 286×321, Delta 286×152, Radar com o texto de aviso 230×192, Mapa 307×212, Setores 333×171 (teste `Complete_with_everything_on_does_not_overlap`).
  - **Tamanho de cada um na conta:** o maior entre a referência × escala do overlay × escala do Windows e o tamanho real, se ele está na tela com conteúdo (um fantasma não conta, e por isso nenhum fantasma é maior que a referência do overlay: `PlacementMath.GhostSize`, com o Delta em 286×90 e o Inputs em 353×125 desde a revisão da L.14, e o Radar em 160×160 desde a L.17; com o fantasma do Delta de 150 de altura, o Setores nascia dentro dele quando o Delta estava desligado). O app só mede depois de ligar o conteúdo, e o modo edição mede todos de uma vez. Nunca menos que a referência, porque fora do modo edição o conteúdo cresce depois (as linhas chegam, a estratégia aparece). O overlay fica encostado no canto do lugar reservado (ou no centro, os do centro).
  - **Ordem e ponto preferido** (pixels lógicos a partir da área útil, vezes a escala do Windows; vão = 16): Standings (32, 64); Relative (direita − 32 − largura, 64); Combustível (ver abaixo); Session (32, baixo − 64 − altura); Mapa (direita − 32 − largura, baixo − 64 − altura); Delta (centro, 96); Setores (centro, 16 abaixo do Delta); Inputs (centro, baixo − 64 − altura), num lugar em que caibam o inteiro e as três partes lado a lado (10 entre elas, centradas e encostadas embaixo); Radar (centro, o maior entre o centro da altura e 16 abaixo do Setores).
  - **A primeira fila:** fila = 32 + Standings + 16 + o maior entre Delta e Setores + 16 + Combustível + 32 + Relative + 32 (larguras). Se cabe na largura útil, o Combustível fica 32 à esquerda do Relative, na mesma altura; se não cabe, fica embaixo do Relative, 16 abaixo dele e encostado na mesma borda direita.
  - **Lugar livre:** se o ponto preferido cobre um dos de antes (ou fica a menos de 16 dele), o overlay vai para o lugar livre mais perto do ponto preferido (distância em linha reta) entre os candidatos: o próprio ponto e os encostados, com 16 de vão, à direita, à esquerda, embaixo ou em cima de cada um dos de antes, tudo dentro da área útil. Sem lugar livre, fica no ponto preferido e cobre algum (só nas telas menores do `docs/04`).
  - **Exemplos (testes `Positions_on_1080p_at_100_percent` e `Positions_on_the_ultrawide_at_115_percent`)**, canto de cima à esquerda em pixels, barra de tarefas de 48 px lógicos. As escalas dos overlays na tabela são exemplos da conta (as de um perfil novo até 2026-11-27); pela regra nova, um perfil novo nasce a 85 % na 1080p a 100 % e a 100 % no ultrawide:

    | Overlay | 1920×1080 a 100 % (área 1920×1032, overlays a 100 %) | 5120×1440 a 100 % (área 5120×1392, overlays a 115 %) |
    |---|---|---|
    | Standings | 858×438 em (32, 64) | 987×504 em (32, 64) |
    | Relative | 443×314 em (1445, 64) | 509×361 em (4579, 64) |
    | Combustível | 294×421 em (1594, 394), embaixo do Relative: a fila dá 2056 | 338×484 em (4209, 64), ao lado do Relative |
    | Session | 286×259 em (32, 709) | 329×298 em (32, 1030) |
    | Mapa | 307×212 em (1271, 756), à esquerda do Combustível | 353×244 em (4735, 1084) |
    | Delta | 286×91 em (906, 96), à direita do Standings (o centro, 817, cobriria) | 329×105 em (2395, 96) |
    | Setores | 333×171 em (906, 203) | 383×197 em (2368, 217) |
    | Inputs | 355×132 em (782, 836); partes em (750, 858), (990, 848) e (1080, 848) | 408×152 em (2355, 1176) |
    | Radar | 160×160 em (906, 436) | 184×184 em (2468, 604) |

  - **O Combustível medido vazio** (teste `Fuel_measured_empty_does_not_land_on_the_relative`): antes da L.14 a conta (borda direita − 32 − 352 − 32 − largura) recebia largura 0 e dava x = 1504 em 1080p, em cima do Relative. Tamanho 0 vale a referência, e o `OverlayManager` só mede depois do primeiro `Refresh`.
  - Posição salva não muda (`PlacementMath.SavedPosition`); só perfil novo e o "Padrão" do modo edição usam a padrão.
  - **A posição salva na escala do Windows da tela salva (L.34):** ao abrir, a janela do overlay ainda está na escala de onde nasceu, e lá o corpo fica do tamanho da escala da tela salva. O tamanho medido vai para essa escala (`PlacementMath.InScale`: vezes a escala da tela salva ÷ a da janela, arredondado) antes de prender o canto na área útil, e depois de ir para lá o corpo fica dentro dela (`OverlayWindow.KeepInsideWorkArea`). A parte nova do Inputs separado, que começa onde o Inputs estava, faz a mesma conta. Exemplo (teste `Saved_position_counts_the_size_on_the_scale_of_the_saved_screen`): o Relative salvo a 32 da direita da 1080p a 100 % (x = 1445, y = 64 na área 1920×1032), com a tela passada para 150 % (área 1920×1008): a janela, medida a 100 % com 443×314, conta como 664×471 (664,5 vai para o par), e o canto fica em x = 4480 − 664 = 3816 (com os 443 na conta, ficava em 4005 e passava 189 pixels da tela). O valor salvo no perfil não muda.
- **Tela dos overlays (L.20, decisões do Guilherme de 2026-11-16):** implementação em `PlacementMath` (`MonitorOfWindow`, `TargetMonitor`, `ShouldAskToMove`, `MoveToMonitor`) e `ScreenList`, testes em `OverlayScreenTests` (as telas do PC do Guilherme: a 2K 2560×1440 principal em (0,0), o ultrawide 5120×1440 em (−343,1440) e a 1080p em (2560,360), barra de tarefas de 48 px).
  - **Tela de uma janela** (a do jogo): a que tem a maior área da janela; no empate, a primeira da lista; nenhuma, se a janela não cai em tela nenhuma. Ex.: 1000×800 em (2200, 400) tem 360×800 na 2K e 640×800 na 1080p → a 1080p.
  - **Tela que vale agora:** com uma tela escolhida, ela (achada como uma posição salva: identificador, nome e retângulo, retângulo, tamanho, nome; `PlacementMath.FindMonitor`), também com outra resolução; a principal só quando nenhuma busca a acha (desconectada); em "Na tela do jogo", a da janela do jogo; com o jogo fechado, a principal. A escolhida vale mesmo com o jogo em outra tela.
  - **A pergunta:** só em "Na tela do jogo", ainda não feita, com o jogo numa tela e os overlays (a tela com mais overlays ligados) em outra.
  - **"Trazer todos para esta tela" — a mesma distância da borda** (decisão do Guilherme de 2026-11-16; até ali, a fração da área livre, que levava os 32 px da 1080p a 101 no ultrawide): em cada eixo, a posição a partir da área útil, com três distâncias: até a borda de início, início = x − área.x; até a de fim, fim = área.largura − (x − área.x) − largura (as duas presas em 0 no mínimo); e até o centro, meio = |x − área.x + largura ÷ 2 − área.largura ÷ 2| (do centro do overlay ao da área útil). O overlay se prende à âncora mais perto:
    - **No meio**, se meio < o menor entre início e fim (critério proposto na implementação, `docs/decisoes.md`; dito de outro jeito, o vão maior é menor que 3 vezes o vão menor, porque meio = |início − fim| ÷ 2): o centro fica na mesma fração da área útil, x' = área'.x + arredondar((x − área.x + largura ÷ 2) ÷ área.largura × área'.largura − largura' ÷ 2).
    - **Numa borda**, senão (no empate vale a borda, e entre as duas a de início): o vão continua o mesmo, vezes a escala do Windows nova ÷ antiga: x' = área'.x + arredondar(início × fator) ou x' = área'.x + área'.largura − arredondar(fim × fator) − largura'.
    - O tamanho na tela nova é largura' = arredondar(largura × fator), fator = escala do Windows nova ÷ antiga. O resultado fica preso dentro da área útil (no canto de cima à esquerda, se não cabe). O mesmo para y, com cima e baixo.
    - **Segunda passada, com o tamanho real (L.34, 1ª rodada do teste a 125 %):** na tela com outra escala o WPF mede o conteúdo de novo, e o tamanho fica uns pixels longe da conta (o Relative de 439×284 lógicos ficou com 442×284). Os que estavam na tela, depois de irem para a tela nova, passam uma vez pela mesma regra com o tamanho que têm lá (`PlacementMath.MoveToMonitor(…, tamanho real)`, `OverlayManager.AnchorWithTheRealSize`), e a posição nova fica salva. Exemplo (teste `Edge_gap_uses_the_size_the_overlay_has_on_the_new_screen`): o Relative a 73 da direita da 2K a 100 % (x = 2048) para a 1080p a 125 %: o vão vira 91; com a largura da conta (549) ele ia para x = 3840 e, com os 553 que tem lá, ficava a 87 da borda; com o tamanho real, x = 4480 − 91 − 553 = 3836, a 91. O preso à esquerda não muda (a 64 = 51 × 1,25).
    - Os vizinhos presos à mesma borda mantêm os vãos entre si. Numa tela maior, os presos a bordas opostas se afastam entre si e os do meio se afastam deles; numa tela menor ou mais estreita, todos se aproximam e podem se cobrir.
  - Exemplos (testes `OverlayScreenTests`), da 1080p (área 1920×1032) para o ultrawide (área 5120×1392), os dois a 100 %:
    - O Standings, 858×438 em (32, 64): a 32 da esquerda e a |32 + 429 − 960| = 499 do centro; a 64 do alto e a |64 + 219 − 516| = 233 do centro. Fica em (32, 64).
    - O Relative, 443×314 em (1445, 64): a 32 da direita (1920 − 1445 − 443). No ultrawide, x = 5120 − 32 − 443 = 4645 e y = 64: o vão até a direita continua 32 (com a regra antiga, 101).
    - O Delta centrado, 286×91 em (817, 96): a 0 do centro na largura, x = 0,5 × 5120 − 143 = 2417; na altura, a 96 do alto e a 374,5 do centro, y = 96.
    - O Radar, 160×160 em (906, 436): centro em (986, 516), a 26 e a 0 do centro, no meio nos dois eixos; x = 986 ÷ 1920 × 5120 − 80 = 2549,3 → 2549 e y = 516 ÷ 1032 × 1392 − 80 = 616.
    - O Mapa, 307×212 em (1271, 756), e o Combustível, 294×421 em (1594, 394), lado a lado com 16 de vão: o Mapa está a 342 da direita e a 464,5 do centro, o Combustível a 32 da direita. Ficam em x = 5120 − 342 − 307 = 4471 e 5120 − 32 − 294 = 4794, com os mesmos 16 de vão.
    - Um overlay de 1300 de largura a 32 da esquerda: o centro (682) cai no terço do meio, mas ele está a 32 da borda e a 278 do centro, e fica a 32. Por isso o critério compara distâncias, e não o terço em que cai o centro.
    - Empate: 600 de largura a 330 da esquerda está a 330 da borda e a |330 + 300 − 960| = 330 do centro; fica a 330 da esquerda.
    - Com escalas diferentes: o Relative da 1080p a 100 % para a 2K a 125 % (área 2560×1380): largura 553,75 → 554, vão 32 × 1,25 = 40, x = 2560 − 40 − 554 = 1966 e y = 64 × 1,25 = 80. Da 2K a 125 % para a 1080p a 100 %: 500×300 em (2028, 40), a 32 da direita e a 40 do alto, vira 400×240 em (1920 − 26 − 400, 32) = (1494, 32) (32 × 0,8 = 25,6 → 26).
    - Um overlay que passa da área útil (o rodapé por cima da barra de tarefas, 286×259 em (32, 800) da 1080p, 27 px abaixo dela): o vão de baixo conta 0, e no ultrawide ele fica encostado embaixo, em y = 1392 − 259 = 1133.
    - Tela em pé, da 1080p para 1080×1920 (área 1080×1872): o Relative fica a 32 da direita, em x = 1080 − 32 − 443 = 605, e o Standings a 32 da esquerda, de 32 a 890; os dois a 64 do alto se cobrem, como já acontecia com a regra antiga (x = 7 e 623).
    - 2000×1200 do ultrawide para a 1080p: não cabe, fica no canto de cima à esquerda da área útil.
    - As posições padrão do Completo em 1080p levadas para o ultrawide não se cobrem (`Complete_pack_from_1080p_does_not_cross_on_the_ultrawide`): Standings (32, 64), Relative (4645, 64), Combustível (4794, 605, no meio da altura), Session (32, 1069), Mapa (4471, 1116), Delta (2654, 96), Setores (2694, 203), Inputs (2381, 1196) e Radar (2549, 616). Para uma tela menor ou mais estreita, os presos a bordas opostas se aproximam entre si e os do meio se aproximam deles, e podem se cobrir (a tela em pé, acima); aí a pessoa arruma no modo edição. Os empilhados também não ficam juntos: o Combustível, 16 abaixo do Relative na 1080p, está no meio da altura e fica 227 abaixo dele no ultrawide (decisão do Guilherme de 2026-11-16: fica assim; os "grupos de vizinhos" estão no `docs/roadmap.md`, depois da 0.1.0).
  - **Numeração e miniatura** (`ScreenList`): a principal é a Tela 1, as outras pela borda esquerda e depois pela de cima (no PC do Guilherme: 2K = 1, ultrawide = 2, 1080p = 3). A miniatura reduz a disposição inteira para caber na caixa (240×110), centrada, com a mesma proporção: a disposição de 5120×2880 fica na escala 110 ÷ 2880, com 22,2 de sobra de cada lado. **Duas caixas desde o redesenho de 2026-11-18** (`docs/03` §2 e §7): **410×230** nas Configurações (miniatura grande e clicável) e **230×130** na introdução; a conta é a mesma (reduz a disposição inteira, com a mesma proporção, centrada), só muda a caixa. A caixa de 240×110 acima era a anterior.
- **Exemplos (testes `New_profiles_scale_by_the_logical_height_between_the_floor_and_100_percent`):**

  | Tela | Altura lógica | A conta | O piso | Escala |
  |---|---|---|---|---|
  | 1920×1080 a 100 % | 1080 | 0,85 | 0,85 | 85 % |
  | 1920×1080 a 125 % | 864 | 0,68 → 0,70 | 0,68 → 0,70 | 70 % |
  | 1920×1080 a 150 % | 720 | 0,567 → 0,55 | 0,567 → 0,60 | 60 % (pelo piso) |
  | 2560×1440 a 125 % | 1152 | 0,907 → 0,90 | 0,70 | 90 % |
  | 2560×1440 a 150 % | 960 | 0,756 → 0,75 | 0,60 | 75 % |
  | 1366×768 a 100 % | 768 | 0,604 → 0,60 | 0,85 | 85 % (pelo piso) |
  | 1920×1200 a 100 % | 1200 | 0,944 → 0,95 | 0,85 | 95 % |
  | 2560×1440, 5120×1440 e 3840×2160 a 100 % | 1440 a 2160 | 1,13 a 1,7 | 0,85 | 100 % (o teto) |
  | 3840×2160 a 150 % | 1440 | 1,13 | 0,60 | 100 % (o teto) |
  | 3840×2160 a 200 % | 1080 | 0,85 | 0,425 → 0,45 | 85 % |
  | monitor desconhecido | — | — | — | 100 % |
