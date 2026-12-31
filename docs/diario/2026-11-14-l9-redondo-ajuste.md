# L.9: ajuste do Mapa redondo (2026-11-14)

Branch `etapa/l9-redondo-ajuste`, a partir da `main` em `6cc8dde`. É a caixa L.9 do roadmap, que continua aberta
(falta o portão do Guilherme na tela). A decisão do Guilherme está na linha nova de `docs/decisoes.md`.

## O que o Guilherme viu no jogo
Foi num treino em Winton, com 48 carros, usando próximas curvas, a forma redonda e 400 m de alcance.
1. Numa curva, o trecho à frente virava para o lado e saía pela lateral do círculo antes de completar o alcance.
2. A seta parecia colada na borda de baixo. Ela ficava a 1/5 da altura, a posição pensada para a caixa 3:2; no círculo,
   a borda de baixo se fecha.

## O que mudou (só na redonda; a retangular não muda)
- **Seta a 1/3 da altura do círculo**, a partir de baixo: y = 2/3 × H, ou seja, 1/3 do raio abaixo do centro.
- **Escala que cabe:** uma reta do tamanho do alcance cobre 65 % do caminho da seta ao topo do círculo.
  - A fórmula é `px por metro = 0,65 × 2/3 × H / alcance = 0,4333 × H / alcance`, e o alcance vale 0,8667 do raio.
  - A escala continua fixa, sem zoom por curva, como ele já tinha decidido.
- **Por que 65 %:**
  - O pior caso das curvas de até 90° é a pista virar logo na seta e o alcance inteiro ir para o lado. Isso vale para
    qualquer trecho que não volte para trás.
  - Nesse caso, o fim fica a `√(0,8667² + (1/3)²) = 0,9286` do raio, contado do centro.
  - A metade do contorno do traçado é de 6 px a cada 300 de largura, o que dá 0,06 do raio na caixa 3:2.
  - Somando, 0,9886 do raio: o contorno fica dentro.
  - O limite é 65,9 %. Com os 70 % sugeridos como exemplo, o fim ficaria a 0,991 do raio e o contorno seria cortado em
    uns 5 px.
  - Um grampo logo na seta ainda passa da borda e é cortado, como antes.
- **O preço:** a mesma curva fica com 54 % do tamanho que tinha, porque a escala vai de 0,8 × H para 0,4333 × H por
  alcance.
- **Trecho atrás:** continua com 25 % do alcance, na mesma escala.
  - Ocupa 0,2167 do raio, abaixo da seta, num espaço de 0,667 do raio até a borda.
  - Em qualquer direção, fica a no máximo 0,55 do raio do centro.
- **Números** (os do `docs/05` §5.15):
  - caixa M (286 × 190,7; raio 95,33) com 400 m: 0,2066 px/m. A seta fica em y = 127,11. Uma reta de 400 m chega a
    y = 44,49 e os 100 m atrás, a y = 147,77;
  - caixa P com 200 m: 0,3004 px/m;
  - caixa G com 800 m: 0,1314 px/m.

## Código
- `src/PitWall.Core/Calc/NextTurnsMap.cs` (regra 1):
  - `RoundArrowFromBottom` (1/3), `RoundReachShare` (0,65) e `ArrowFromBottomFor(round)`;
  - `PixelsPerMeter` e `PixelsPerUnit` ganharam `bool round = false`;
  - o `NextTurnsTransform`, também com `round = false`, põe a seta a 1/3 na redonda;
  - o Core não conhece o `MapShape` (ele fica no `PitWall.Settings`), por isso a forma entra como `bool`.
- `src/PitWall.Overlays/Map/TrackMapCanvas.cs`:
  - a escala, a transformação e a seta usam a forma do `vm.Round`;
  - a chave do cache de canetas, recortes e seta ganhou a forma, porque a seta muda de altura ao trocar de forma;
  - o recorte, a borda acesa e o "sem fundo" não mudaram.
- **Regra 6:** nada novo por atualização. A forma é um `bool` na tupla da chave do cache, e a seta só é refeita
  quando o tamanho ou a forma mudam.
- **Testes** em `NextTurnsMapTests`:
  - os exemplos da retangular continuam iguais;
  - novo `Round_shape_puts_the_arrow_at_a_third_and_the_reach_at_65_percent_of_the_way_up`, com a seta, as escalas P, M
    e G e as pontas da reta (substitui o teste da seta a 1/5 no círculo);
  - novo `Round_shape_fits_a_90_degree_turn_right_at_the_arrow`, com P/200, M/400 e G/800: o fim a 0,9286 do raio e,
    com o contorno, dentro;
  - novo `Round_shape_keeps_every_point_of_a_90_degree_turn_inside_the_circle`:
    - num quadrado de 4 km, com você 25 m antes de uma curva de 90°, cada metro do trecho (100 m atrás, 400 à frente)
      fica dentro do círculo com o contorno, e o mais longe fica a 0,859 do raio;
    - com a regra antiga (seta a 1/5 e escala da retangular), o mesmo fim ficava a 1,58 do raio, fora: é o que ele viu
      no jogo.

## Fotos com a gravação do treino
- **`tools/qa/map-shot.ps1` ganhou `-Replay <arquivo.pwrec>`:**
  - o app abre com `--replay` e o simulador não abre;
  - continuam a pasta temporária nova, apagada no fim, a porta 1 e a memória `-sim`;
  - o roteiro aborta com o iRacing aberto e recusa a pasta de dados real.
- **E `-TrackMaps <pasta>`:**
  - copia os traçados gravados (`*.json`) para a pasta temporária;
  - Winton (ID 439) não tem mapa oficial: sem o traçado, o Mapa só apareceria depois da primeira volta limpa da
    gravação, por volta de 630 s;
  - o traçado sai da pasta temporária da corrida de conferência (`data\track-maps`), não da pasta real;
  - a gravação é lida no lugar, sem cópia.
- **A gravação**, lida no console a cada 10 s:
  - até 405 s, você está no box;
  - de 410 a 840 s, na pista, com voltas de cerca de 110 s;
  - aos 840 s, sai da pista e volta ao box.
  - Ela toca em tempo real e do começo: `-Wait 420` cai no começo da primeira volta, e 30 fotos a cada 3,5 s cobrem
    uma volta.
- **Status:** ainda não rodou. Precisa do "pode rodar".

## Verificação
- `dotnet build PitWallHUD.sln`: 0 avisos.
- `dotnet test PitWallHUD.sln`: 882 aprovados, por projeto:
  - Core 338, Overlays 219, Settings 140, Online 80;
  - Connectors.IRacing 49, Licensing 38, Recording 11, App 7.
- `dotnet format --verify-no-changes` limpo nos `.cs` tocados.
- O `map-shot.ps1` continua em UTF-8 com BOM, e o `PowerShellEncodingTests` passa.

## Falta conferir
- **Nas fotos da gravação, se:**
  - o trecho fica dentro do círculo nas curvas de Winton;
  - a seta não parece colada embaixo;
  - a curva, menor, ainda é fácil de ler.
- **No jogo:** os grampos, que ainda são cortados na borda.
- **O portão do Guilherme na tela.**
