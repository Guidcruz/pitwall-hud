# Comparação com o GripPace (2026-11-16)

Branch `ajuste/grippace-ideias`, só de docs, sem prioridade: o Guilherme pediu para deixar tudo anotado. O site do
GripPace (https://grippace.pro) foi lido no navegador em 16/11. Aqui vai só a nossa descrição e a nossa avaliação; nada
de texto nem de visual deles foi copiado. As ideias viraram entradas em "Depois da 0.1.0" no `docs/roadmap.md`, sem
prioridade nem prazo.

## O produto
- Um pacote pago. Os overlays custam €46,90 por ano, com 7 dias grátis.
- A conta é feita pelo Discord.
- Os planos maiores somam telemetria com análise por IA, replay 3D, um "engenheiro de setup" por IA, um pit wall ao
  vivo no navegador, equipes com pasta de setups compartilhada, um editor de dash (na tela e no volante, pelo SimHub)
  e moedas para gastar na IA.
- Hoje só o iRacing; outros simuladores aparecem como "em desenvolvimento".
- Anunciam 23 overlays; vimos 21.

## "Live standings"
Não é um overlay à parte: é o Standings deles, com o grid inteiro por classe (gaps, ritmo, iRating, licença, pit). O
nosso Standings já cobre isso; o ritmo é a nossa coluna Tendência (apoiador).

## O que nós já temos
- Standings e Relative.
- Combustível.
- Inputs: cobre os deles de pedais e de traço dos pedais ("Driving" e "Input trace").
- Mapa.
- Radar: o "Spotter" deles.
- Vento e clima: no Sessão e nas barras do Standings e do Relative.
- Dash, em parte: o Inputs mostra marcha, velocidade e RPM.

## O que não temos, com a nossa avaliação
| Ideia | O que faz | Avaliação |
|---|---|---|
| Histórico de voltas | Tempo e combustível de cada volta. | Fácil: os dados já existem. |
| Ajudante de sessão | Próxima sessão, contagem até a quali, largada no grid. | Fácil: sai do SessionInfo. |
| Luzes do box | Distância até a entrada do box; vermelho na hora de frear. | Média: precisa do pit lane gravado, que o Mapa já guarda. |
| Rivais fixados | Até 4 rivais escolhidos e onde eles estão. | Média: daria para fixar no Standings e no Relative. |
| Velocidade por curva | Mínima em cada curva contra a sua melhor. | Média ou difícil: precisa detectar as curvas. |
| Pneu que a pista pede | Qual composto usar nas condições do momento. | Incerto: não sabemos o que o jogo informa. |
| Colegas de equipe | Combustível e stint de quem é do time. | Só com dados do time; o jogo não dá tudo. |
| Chat da live, patrocinadores, quem do time está vendo | Coisas de stream e de comunidade. | Ficam de fora: precisam de internet ou são de stream (regra 3). |

## Fora dos overlays
- **Temas, cores e fontes por bloco, e um modo para OBS:** estudar junto com o redesenho das telas.
- **"Onde tirar o pé" para bater um consumo alvo:** ideia para o Combustível; precisa de telemetria por volta.
- **IA, nuvem e pit wall no navegador:** ficam de fora (regra 3).

## Para o roadmap
Entradas novas em "Depois da 0.1.0", todas como ideia: histórico de voltas; ajudante de sessão; luzes do box; rivais
fixados; velocidade por curva; temas, cores e fontes, e modo OBS (com o redesenho das telas); "onde tirar o pé" no
Combustível; pneu que a pista pede e colegas de equipe (só se o jogo informar; investigar antes).
