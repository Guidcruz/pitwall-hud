# L.9, implementação do Mapa em próximas curvas (2026-11-14)

Etapa `etapa/l9-mapa-proximas-curvas`, da caixa L.9 do roadmap. A spec é a de `docs/04` §8 ("Modo próximas
curvas", [nota da spec](2026-11-14-l9-mapa.md)). Durante a implementação o Guilherme mudou duas coisas (borda no lugar
dos arcos, forma redonda); estão na spec e numa linha nova de 2026-11-14 em `docs/decisoes.md`. A forma redonda proposta aqui foi
confirmada por ele no mesmo dia, e a medição de desempenho ficou dentro das metas. A caixa continua aberta até o
portão do Guilherme na tela.

## O que foi feito
- **Contas no Core (regra 1)**, em `Calc/NextTurnsMap.cs`, sem estado entre quadros:
  - o trecho em metros (`Stretch`: alcance à frente e 25 % atrás; numa pista curta, a volta inteira dividida 4:1);
  - a distância com sinal pela linha de chegada (`MapProximity.SignedDistance`; o Radar passou a usar a mesma);
  - quem entra no trecho (`TryOffset`);
  - a escala fixa (`PixelsPerMeter`, `PixelsPerUnit`, pelo perímetro do traçado);
  - a direção "para cima" pela corda do traçado, ±25 m ou um intervalo do traçado (`Heading`);
  - a passagem para a tela (`NextTurnsTransform`);
  - quando a visão vale (`Shows`);
  - o ponto do carro no pit lane ou na linha (`TrackMap.CarAt`).
  
  O nível do aviso do Radar virou `Radar.Alert`, usado pelo Radar e pela borda. Os exemplos numéricos estão no
  `docs/05` §5.15 e são os do `NextTurnsMapTests`.
- **Configurações:** `TrackMapSettings.View` (Próximas curvas no padrão), `AheadMeters` (400; valor fora de 200/400/800
  vale 400), `Shape` (Redonda no padrão) e `SideBorder` (ligado no padrão). Os perfis já salvos, sem esses campos, abrem
  com os padrões: o `System.Text.Json` deixa o valor inicial quando o campo falta, então não precisou de migração de
  esquema (`MapViewTests` lê um perfil antigo).
- **Overlay:**
  - o `TrackMapViewModel` guarda só os carros do trecho e a posição, a direção e a escala;
  - o `TrackMapCanvas` desenha o trecho girado, cortado na borda (retângulo ou círculo): pit lane, linha de chegada e
    setores quando caem no trecho, os carros como na pista inteira e a seta na cor de acento a 1/5 da altura;
  - o lado da borda acende com carro ao lado;
  - o Mapa passou a desenhar o próprio fundo (`IOverlayOwnBackground`, como o Radar), para a forma redonda ter fundo
    em círculo.
- **Tela de configurar:**
  - o grupo "Visão e alcance" tem Visão, Alcance à frente, Forma e Carro ao lado na borda;
  - na pista inteira, Alcance, Forma e Borda ficam desabilitados;
  - em próximas curvas, ficam desabilitados a Rotação, a caixa do Destacar você e a pílula Perto de mim, com o texto
    explicando. As escolhas ficam guardadas.
  
  A prévia ganhou a cena "Carro ao lado" (a cena "left" do Radar sobre o traçado de exemplo).
- **Textos** novos nos três `.resx` (`LocalizationTests` verde).

## Revisão (portão 1)
Aprovada com dois ajustes obrigatórios e cinco sugestões, num commit à parte:
- o `map-shot.ps1` entrou na tabela do `tools/qa/README.md`;
- o `docs/04` §8 diz que a pílula Perto de mim fica desabilitada e que a descrição do "Mostrar" explica por quê (no
  lugar do "?");
- o exemplo do cabeçalho do roteiro usa a forma e a borda;
- o simulador e o app abrem dentro do `try`, para nada ficar aberto se um deles falhar;
- o teste da cena "Carro ao lado" foi renomeado;
- em próximas curvas, os resumos de "Itens" e "Filtro e tamanho" não contam o que está desabilitado (sem o Destacar
  você, sem a rotação, e Perto de mim conta como Todos). Esses resumos não ganharam teste: a tela precisa do
  `SettingsService` e do `OverlayManager`, sem teste de tela hoje;
- a nota ganhou o aviso das pistas longas.

## Mudança do Guilherme no meio (borda e forma)
- Os arcos em volta da seta saíram: o lado esquerdo e/ou direito da borda acende com carro ao lado, nas cores do Radar
  (`RadarColors`, as mesmas brushes do Radar). Na retangular é uma barra no meio da margem; na redonda, um arco de ±45°
  no meio da margem do círculo.
- Com "Fundo: Sem" não há moldura: só o lado aceso, com o contorno do trecho por baixo. Com "Fundo: Com", o lado acende
  sobre a moldura.
- A forma redonda e a borda só valem em próximas curvas. Na garagem, quando o overlay cai na pista inteira, ele volta
  a ser retangular e sem borda, e retoma a forma quando o carro volta à pista.

## Proposta minha, confirmada pelo Guilherme
- A proposta: a forma redonda é um círculo com o diâmetro da altura da caixa, centrado na mesma caixa 3:2. O
  overlay não muda de tamanho nem de posição ao trocar de forma ou de visão. Fora do círculo a janela fica
  transparente, mas continua sendo a caixa 3:2: no modo edição, a seleção é o retângulo. A escala é a mesma e a seta
  fica a 1/5 da altura também no círculo, 0,3 da altura abaixo do centro. Uma reta do tamanho do alcance chega ao topo
  do círculo, e o trecho atrás, ao fundo. A alternativa era deixar a caixa quadrada só nessa visão, mas aí o overlay
  mudaria de tamanho ao trocar de visão.
- Confirmada pelo Guilherme em 2026-11-14, depois de ver as fotos: o círculo com o diâmetro da altura, centrado na caixa
  3:2, e a seleção do modo edição continua retangular. No `docs/04` §8 e na linha de 2026-11-14 do `docs/decisoes.md`
  ela deixou de ser proposta.

## O que ficou diferente da spec e por quê
- **O "?" do Perto de mim:** as linhas de pílulas da tela genérica não têm o botão "?"; a ajuda delas é a linha de
  descrição embaixo do rótulo. Em próximas curvas, a descrição do "Mostrar" passa a explicar por que o Perto de mim
  não vale, e a pílula fica desabilitada. No Destacar você, que é um item com caixa e "?", só a caixa fica
  desabilitada (propriedade nova `OptionItem.IsCheckEnabled`), e o "?" continua abrindo com o texto de "só na pista
  inteira".
- **"Visão de quem assiste outro carro":** a regra usada é a mesma do "ao volante" do app (`IsOnTrack` e fora da
  garagem). Numa corrida de equipe assistindo o carro da equipe, o Mapa mostra a pista inteira.

## Desempenho (regra 6)
- O conector não mudou; o `SnapshotAllocationTests` continua verde.
- Em próximas curvas, a cada atualização (15 Hz) o canvas cria uma `StreamGeometry` congelada do trecho: de 25 a 200
  pontos, a partir de um `List<Point>` reaproveitado. Com o pit lane no trecho, cria uma segunda. Fora isso, só o que o
  WPF já registra a cada desenho, como na pista inteira.
- Ficam em cache até o tamanho mudar: as canetas, a seta, os recortes e os quatro lados da borda (congelados).
- Os números dos carros usam o cache de textos que já existia. O perímetro do traçado é calculado uma vez por mapa.
- **Medição do Orquestrador** (2026-11-14, com o "pode rodar" do Guilherme):
  - Condições: commit `c43a12a`, Release, `tools/qa/perf.ps1 -Profile all -Drivers 32 -Seconds 360`, sem avisos nem
    erros no log.
  - O Mapa ficou nos padrões: próximas curvas, redonda, 400 m e carro ao lado na borda. O traçado aparece perto dos
    150 s, porque a pista do simulador não tem mapa oficial.
  - CPU média 0,47 % de todos os núcleos (máx 0,60 %), ou 7,50 % de um núcleo (máx 9,53 %).
  - Memória (conjunto de trabalho privado) 67 / 70 / 77 MB (mín / média / máx); heap 14–18,6 MB.
  - Alocação ~4,0–4,9 MB/s; coletas gen0 48–58 por minuto.
  - Contra a L.8, com o Mapa antigo: 7,8 → 7,5 % de um núcleo e 69 → 70 MB. Fica dentro das metas, sem subida depois
    que o traçado aparece e o trecho passa a ser redesenhado a cada atualização. Registrado no `docs/01`
    §Desempenho.
  - Condições diferentes: sem o Inputs separado e em 6 min, contra 10 min com o Inputs separado na L.8. A comparação
    é indicativa; a medição completa fica para a corrida de conferência (L.1).

## Fotos (simulador, `tools/qa/map-shot.ps1`)
O roteiro novo `tools/qa/map-shot.ps1` deixa só o Mapa ligado, com as opções de `-MapJson`. Ele roda o simulador 4×
mais rápido, para o traçado ser gravado na primeira volta (a pista do simulador não tem mapa oficial), e tira uma
rajada de fotos para pegar o carro ao lado (entre 40 e 50 s de cada minuto da sessão). Usa uma pasta temporária nova,
apagada no fim, a porta 1 e a memória `-sim`, e aborta com o jogo aberto. Foram oito aberturas, uma por vez:
- próximas curvas com arcos: duas, de antes da mudança, com as fotos apagadas;
- pista inteira: uma antes da mudança e outra depois, esta com a forma "Redonda" escolhida (continua retangular);
- com a forma e a borda novas: redonda com fundo, redonda sem fundo, retangular com fundo e retangular sem fundo.

Ficou conferido nas fotos:
- o trecho gira e a seta fica fixa;
- os carros aparecem no trecho;
- laranja com um lado, vermelho com os dois, e nada sem carro ao lado;
- sem fundo, só o lado aceso, com contorno.

As fotos foram vistas pelo Guilherme e depois apagadas pelo Orquestrador, a pedido dele.

## Falta conferir
- No jogo, numa pista real:
  - a direção nas curvas fechadas e nos grampos;
  - o pit lane gravado (o simulador não grava pit lane nesta corrida);
  - a linha de chegada e os setores dentro do trecho;
  - a volta inteira numa pista curta;
  - em pistas longas o traçado tem os mesmos 200 pontos (Spa, cerca de 35 m por ponto; Nordschleife, cerca de 100 m),
    então o trecho de 200 m pode parecer poligonal. Uma interpolação suave fica para depois, se incomodar.
- O portão do Guilherme na tela.
