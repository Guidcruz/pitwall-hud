# Corrida em Oulton Park: Mapa até a borda e TC em cor neutra (2026-11-14)

Branch `etapa/corrida-mapa-borda-tc`, a partir da `main` em `9107657`. São dois ajustes que vieram da corrida de
conferência contra a IA em Oulton Park (build Release, 33 pilotos), aprovados pelo Guilherme nesta conversa. As
decisões estão nas duas linhas novas de `docs/decisoes.md`. A caixa L.9 do roadmap continua aberta (falta o portão do
Guilherme na tela).

## O que o Guilherme viu na corrida
1. **Mapa redondo, 400 m:** "a pista não completa o círculo". Numa reta, o trecho de 400 m parava a uns 2/3 do
   caminho até o topo e o resto do círculo ficava vazio. Era o efeito do ajuste da manhã (escala de 65 %, para a
   curva caber no círculo); o ajuste anterior, com a escala da retangular, deixava a pista sair pela lateral nas curvas.
2. **Inputs:** "o controle de tração está sempre aceso; ele deve ter destaque somente quando entra". O jogo não informa
   quando o TC atua, só a regulagem (`dcTractionControl`), e a pílula "TC n" ficava acesa em azul a corrida inteira.

## 1. Mapa: a pista vai até a borda
- **O que mudou:** o modo próximas curvas desenha a pista sempre até a borda da caixa ou do círculo, para a frente e
  para trás, na mesma escala de antes. O "Alcance à frente" (200/400/800 m) passa a ser o zoom: continua definindo a
  escala pela mesma conta. Os carros aparecem enquanto estão dentro da forma, e não só dentro do alcance.
- **Como (regra 1):** `NextTurnsMap.Visible`, no Core, segue os pontos do traçado (200 por volta) a partir de você,
  para a frente e para trás, e para no primeiro que sai da forma (`MapFrame.Contains`: caixa ou círculo, com a metade
  do contorno de folga, 6 px a cada 300 de largura). O trecho desenhado vai até esse ponto; o recorte da forma corta o
  pedaço que passa da borda.
- **Por que parar no primeiro ponto fora, e não um limite folgado em metros:** o pedido sugeria a diagonal da caixa
  dividida pela escala, com o recorte cortando o resto. Dois problemas: o limite não é um teto (uma sequência de
  curvas dentro da caixa tem mais metros de pista que a diagonal) e o que sai e volta a entrar apareceria como pedaços
  soltos de pista, com carros neles. O teste de "dentro da forma" é simples (um retângulo ou um círculo), então ficou
  ele. Fica registrado em `docs/decisoes.md` como proposta da implementação.
- **Uma volta, no máximo:** para trás, a conta não passa do que falta para a volta; se nenhum ponto sai (pista que
  cabe inteira), é a volta inteira, dividida como o trecho do alcance (4 à frente para 1 atrás).
- **Exemplos** (os do `docs/05` §5.15, nos testes de `NextTurnsMapTests`), caixa M e 400 m:
  - reta (quadrado de 8 km, um ponto a cada 40 m): retangular, 440 m à frente e 120 m atrás (a borda está a 400 e
    100 m); redonda, com a escala de 100 % (abaixo), 440 e 240 m (o topo a 400 m e o fundo a 200 m). Antes, 400 e
    100 m nas duas;
  - na mesma reta, um carro a 430 m à frente entra (antes ficava fora); um a 450 m, não;
  - curva de 90° à esquerda 25 m à frente, na redonda: o trecho vai até 345 m, onde a pista sai pela lateral, e 235 m
    atrás (com os 65 % eram 505 m à frente);
  - círculo de 0,9 km com 800 m: a volta inteira, 720 e 180 m.
- **Overlay:** `TrackMapViewModel` calcula o trecho desenhado (`Visible`) com a mesma seta, direção e escala do
  desenho e filtra os carros por ele; o seu ponto fica guardado para o `Place` não procurar o pit lane duas vezes.
  `TrackMapCanvas` desenha a pista, o pit lane, a linha de chegada e os setores pelo mesmo trecho.
- **Regra 6:** sem alocação nova por atualização. A conta é um laço sobre os pontos do traçado, com structs. O buffer
  de pontos do canvas já tinha `TrackMap.Points + 2` (202) lugares, e o trecho, com no máximo uma volta, usa até 201;
  um `EnsureCapacity(n + 2)` cobre um traçado com mais pontos (não aloca quando já cabe). Com mais pista na tela, o
  desenho tem mais pontos por quadro (até a volta inteira), e a medição na tela entra no portão do Guilherme.
- **Escala da redonda: de 65 % para 100 %** (`RoundReachShare` = 1). A seta continua a 1/3 da altura.
  - Proposta da implementação, escolhida pelo Guilherme no mesmo dia, depois do primeiro commit da branch.
  - Por quê: os 65 % existiam para o alcance inteiro caber no círculo numa curva de 90° logo na seta. Com a pista até
    a borda, ela enche o círculo de qualquer jeito, e esse motivo acabou.
  - Com 100 %, uma reta do tamanho do alcance chega ao topo do círculo, como na retangular chega à borda de cima: o
    alcance quer dizer o mesmo nas duas formas.
  - As curvas ficam 1,54 vez maiores (83 % do tamanho da retangular, contra 54 %).
  - O preço: numa curva de 90° logo na seta, a pista para na borda lateral a alcance/√2 (283 m com 400, contra uns
    436 m com 65 %); atrás, numa reta, 200 m com 400, contra 308 m. Quem quiser mais pista escolhe 800 m.
  - Números: caixa M com 400 m, 0,3178 px/m (era 0,2066); caixa P com 200 m, 0,4622 (era 0,3004); caixa G com 800 m,
    0,2022 (era 0,1314). Uma reta de 400 m chega a y = 0 e os 100 m atrás, a y = 158,89.
  - Testes: "a seta a 1/3 e o alcance no topo"; a curva de 90° logo na seta deixou de "caber inteira" e agora confere
    que o fim do alcance fica a 1,374 do raio, fora, que a borda lateral fica a alcance/√2 e que os 25 % atrás, de
    lado, ficam a √2/3 do raio; o teste do quadrado de 4 km mede, a cada metro, que todo ponto até o último ponto
    dentro cabe no círculo com o contorno, e que o trecho para em 345 m à frente e 235 m atrás.

## 2. Inputs: o nível de TC em cor neutra
- A pílula "TC n" deixa de acender em azul (`#4DA3FF`): fica com o fundo da pílula apagada e o texto em `text2`
  (`#C9CED6`, o cinza claro da velocidade logo acima), legível como texto ativo e sem cor de destaque.
- O destaque fica reservado para a atuação, se um dia der para detectá-la (investigação à parte; nada de detecção
  aqui).
- "TC ×" continua apagado, com o cinza do ABS apagado (`#6C7380`). O ABS não muda: acende em amarelo quando age.
- `TractionControl.IsOn` manteve o nome: ele diz se o TC está ligado (nível 1 ou mais), o que continua certo; mudaram
  os comentários e os nomes de dois testes que falavam em "acesa". A prévia usa a mesma view, com o "TC 3" da corrida
  de exemplo, e acompanha sozinha. Os textos do `.resx` não dizem que o TC acende e ficaram como estão.

## Texto do "?" do alcance (revisão)
- `Map.Cfg.Ahead.Desc` dizia "quantos metros de pista aparecem à frente, mais um quarto disso atrás", o que deixou de
  valer com a pista até a borda. Ficou, nos três idiomas:
  - pt: "Define o zoom: uma reta deste tamanho chega à borda de cima. A pista continua até a borda, à frente e atrás.
    Só em Próximas curvas";
  - en: "Sets the zoom: a straight this long reaches the top edge. The track continues to the edge, ahead and behind.
    Next corners only";
  - es: "Define el zoom: una recta de este largo llega al borde de arriba. La pista sigue hasta el borde, adelante y
    atrás. Solo en Próximas curvas".
- Vale nas duas formas: a seta fica a 0,8 × H do topo na retangular e a 2/3 × H na redonda, e a escala é essa
  distância dividida pelo alcance, então uma reta do alcance chega à borda de cima nas duas.
- O tamanho é o das frases vizinhas (cerca de 125 caracteres, contra 120 antes).

## Docs
- `docs/04` §4 (TC em cor neutra) e §8 (a pista até a borda, o alcance como zoom, os carros enquanto estão na forma,
  o trecho atrás até a borda de baixo);
- `docs/05` §5.15 (trecho desenhado, com os exemplos) e §5.21 (a pílula sem "acesa");
- `docs/decisoes.md`: duas linhas de 2026-11-14;
- `docs/roadmap.md`: o ajuste citado na L.9 e o link desta nota na lista de depois da auditoria.

## Verificação
- `dotnet build PitWallHUD.sln`: 0 avisos.
- `dotnet test PitWallHUD.sln`: tudo verde, por projeto:
  - Core 343 (um a menos depois da escala de 100 %, que juntou dois testes da curva de 90°);
  - Overlays 219, com o `LocalizationTests`;
  - Connectors.IRacing 49, com o `SnapshotAllocationTests`;
  - Settings 140, Online 80, Licensing 38, Recording 11, App 7.
- `dotnet format --verify-no-changes --include` nos `.cs` tocados: limpo.
- Sem "pode rodar" nesta etapa: o app não foi aberto. As fotos (o Mapa pela gravação da corrida, com o `-Replay` do
  `tools/qa/map-shot.ps1`, e o Inputs com o `tools/qa/overlay-shot.ps1`) ficam para o Guilherme liberar.
