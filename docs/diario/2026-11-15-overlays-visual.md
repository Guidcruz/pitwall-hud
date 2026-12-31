# Melhorias dos overlays C: visual (2026-11-15)

Branch `etapa/overlays-visual`. Caixa L.12 do roadmap, aberta até a conferência no jogo, como a L.10 e a L.11. Etapa C
das melhorias que saíram da revisão de produto e design depois das corridas de conferência de 2026-11-14 (treino em
Winton, corrida contra a IA em Oulton Park). Decisões em três linhas novas do `docs/decisoes.md`.

## Dados reais (I3, conferido antes de começar)
Os YAMLs ao lado das gravações (`pw-corrida-20261114-2147` e `pw-corrida-20261114-2225` em `%TEMP%`) trazem as luzes
de troca do carro do jogador em `DriverInfo`. O RPM de cada quadro veio dos `.pwrec`, lidos por um programa no
scratchpad (só leitura, sem janela), com o carro na pista.

| Carro | Marcha lenta | 1ª luz | Troca | Última | Pisca | Limite | Maior RPM | Trocas (mediana) |
|---|---|---|---|---|---|---|---|---|
| Mercedes-AMG GT3 2020 (Oulton, 3 sessões iguais) | 1447 | 6600 | 7200 | 7320 | 7777 | 7900 | 7937 | 7006 (2ª→3ª), 7005 (3ª→4ª) |
| Mazda MX-5 Cup (Winton) | 875 | 5600 | 7200 | 7200 | 7700 | 7525 | 7484 | 7136 a 7284 |

Os valores existem, são coerentes (primeira < troca ≤ última, limite perto do maior RPM) e batem com onde o piloto trocou
de fato. Único estranho: o pisca do MX-5 fica acima do limite e nunca chega; a barra respeita isso (fica vermelha a
partir de 7200 e não pisca). Dado confiável: o I3 seguiu.

## O que mudou
- **M1, Mapa em próximas curvas.** Asfalto `text-2` (#C9CED6), 10 unidades do mockup (eram 7, #262B35), contorno `bg`
  (#0D0F13) de 2,5 de cada lado. Conferindo o contraste sobre a pista clara:
  - pontos dos carros: o neutro ("Cores por classe" desligado) é o próprio #C9CED6, e o amarelo (#E8C547) e o verde
    (#3DD68C) das classes ficam quase da cor da pista. Ganharam um contorno #0D0F13 de 0,12 em;
  - marcas de setor (#7FBDFF): o mesmo contorno;
  - pit lane: era #C9CED6 a 45 %, igual à pista nova. Agora uma faixa #0D0F13 de 6 com o tracejado #9AA1AD opaco de 3:
    no fundo escuro aparece o tracejado; sobre a pista, a faixa escura;
  - linha de chegada branca: uma faixa #0D0F13 de 5 por baixo;
  - seta do jogador: a borda escura passou de 1,4 para 2, porque com o acento verde ela ficaria quase da cor da pista;
  - sem fundo: o contorno escuro separa a pista do jogo; o lado aceso da borda (carro ao lado) usa o mesmo contorno
    (antes #5A6170, o da pista).
  - Tudo com pincéis e canetas congelados em cache (`PrepareNextTurns`): o desenho não ganhou alocação por
    atualização; a única por atualização continua a geometria do trecho, como antes.
  - **A pista inteira não mudou.** Fica uma diferença: ao cair na pista inteira (garagem, sem posição) a pista passa de
    clara para escura. Não achei incoerente o bastante para mudar sem pedir: na pista inteira o traçado é pequeno e o
    destaque são os pontos. Fica registrado para o Guilherme decidir depois das fotos.
  - Sem cor nova: todas são tokens do `docs/02` (tabela de dados de corrida ganhou a linha do Mapa); o
    `design/tokens.json` não muda.
- **Escala inicial pelo monitor.** `InitialOverlayScale.For(alturaPx, escalaWindows)` no Core: altura lógica = física ÷
  escala do Windows; com 1440 ou mais, **115 %**; abaixo, 100 %. Exemplos no `docs/05` §5.23 e nos testes (5120×1440 a
  100 % → 115 %; 1920×1080 → 100 %; 2560×1440 a 125 % → 100 %; 3840×2160 a 150 % → 115 %).
  - 115 % porque é o passo que já existe na tela de configurar e no modo edição (90/100/115 %): com 120 % ou 125 %,
    nenhuma pílula ficaria marcada e a pessoa não voltaria ao valor com um clique.
  - Onde vale: `SettingsStore` recebe a função da escala (o App passa o monitor principal, `Monitors.Primary()`) e a usa
    em todo perfil criado do zero (`NewProfile`): primeira execução, arquivo de perfil que não abre, "Restaurar
    padrões". `Profile.CreateDefault(nome, escala)` põe a escala nos 9 overlays e, quando não é 100 %, também nas 3 partes
    do Inputs separado (senão elas nasceriam a 100 %). Um perfil salvo mantém a sua; overlay que falta num perfil salvo
    continua a 100 %; "+ Novo perfil" copia o ativo.
  - O log de abertura diz: "Perfil novo: overlays a 115% pelo monitor principal (5120x1440 a 100%)".
  - Introdução: o passo 6 (Pronto) já tem um resumo; na primeira abertura ele ganhou a linha "Tamanho dos overlays: 115% ·
    pela altura da sua tela; muda no modo edição". Sem tela nova; revendo a introdução, a linha não aparece. Textos
    `Onb.Scale` e `Onb.ScaleValue` nos três `.resx`.
  - O botão "Padrão" do modo edição continua voltando a 100 % (o `docs/03` §8 diz "posição inicial a 100%"). Proposta:
    fazer o "Padrão" usar a mesma regra do monitor onde o overlay está. Não fiz, por estar fora do pedido.
- **I3, barra de RPM do Inputs.**
  - Conector: `DriverCarIdleRPM`, `DriverCarRedLine`, `DriverCarSLFirstRPM`, `DriverCarSLShiftRPM` e
    `DriverCarSLBlinkRPM` no `SessionInfoDocument` (o recorte do YAML sai das próprias classes, então entraram no
    `SessionInfoYamlFilter` sozinhas); o parser monta `PlayerCarInfo.ShiftLights` por `ShiftLight.Create`. O
    `DriverCarSLLastRPM` ficou de fora (a barra não usa).
  - Core (`Calc/ShiftLight.cs`): `Create` confere os valores (sem primeira luz ou troca, nulo: não inventa); `Fraction`
    da marcha lenta ao limite; `StateOf` normal / perto / trocar / piscar; `IsLit` pisca 4 vezes por segundo pelo relógio
    da sessão. Modelo `ShiftLightRpm` no `SessionInfo.cs`.
  - Overlay: uma barra de 0,3 em acima da marcha (trilho #14FFFFFF, o das barras dos pedais), cinza `text-muted`,
    amarela `warning`, vermelha `danger`, piscando no topo. A largura (em passos de 0,5 %) e a cor são escritas pela
    View só quando mudam, com valores prontos do `RpmBarPresenter` (a largura vem de uma tabela de objetos: escrever o
    double pelo binding criava um objeto por quadro). Sem as luzes do carro, a barra some. Na parte do volante, no modo
    Separados.
  - Opção "Barra de RPM" nos itens do Inputs (`InputsItems.RpmBar`), textos nos três `.resx`. **Ligada no padrão**,
    também em perfil salvo sem o campo: o Inputs já mostra a marcha e a velocidade, o giro é o que falta para saber
    quando trocar, e ela só aparece quando o carro tem os valores.
  - Prévia: o carro de exemplo tem as luzes da Mercedes, e o RPM das cenas sai da velocidade e da marcha (a barra muda de
    cor nas cenas "brake" e "exit"). O `SdkSimulator` publica as luzes da Mercedes (o RPM dele vai de 4500 a 8000).

## Alocação (regra 6)
- `ShiftLight`: 0 bytes em 20 mil quadros (`ShiftLightTests`).
- `InputsViewModel.Update` + `RpmBarPresenter`, com o RPM mudando a cada quadro: 0 bytes em 900 quadros
  (`InputsRpmBarTests.Sixty_hz_frames_do_not_allocate`). O teste pegou 32 bytes por quadro que eram do próprio teste
  (a função das unidades criava um `UnitSettings` a cada chamada; no app ela devolve a instância das Configurações).
- O que a View escreve no WPF: a largura sai pré-convertida e a cor é um pincel congelado, só quando mudam. O
  redesenho do WPF em si não entra no teste (precisa de janela); a medição na tela fica com o `perf.ps1`.
- Mapa: canetas novas criadas só quando o tamanho, os pontos ou a forma mudam; nada novo por atualização.
- `SnapshotAllocationTests`: 5,391 KB por quadro com 32 carros, igual (teto 8 KB). Reenvio igual do SessionInfo de
  81 KB: 0 bytes (`SessionInfoCacheTests`), com as cinco chaves novas no recorte; o parse do recorte, 1,13 MB (teto 2 MB).

## Testes
- Core: `ShiftLightTests` (Mercedes e MX-5, estados, frações, valores estranhos, pisca, alocação),
  `InitialOverlayScaleTests` (12 monitores e os inválidos).
- Conector: `SessionInfoParserTests` (luzes da Mercedes nas 3 sessões de Oulton, o bloco do MX-5 de Winton, sem luzes
  no YAML de exemplo).
- Settings: `NewProfileScaleTests` (perfil novo a 115 % no ultrawide, 100 % no 1080p, sem monitor; perfil salvo com 100 %
  e 90 % abre igual e com tudo o resto; barra de RPM ligada em perfil sem o campo, desligada fica desligada),
  `InputsPartsTests` (a barra fica na parte do volante).
- Overlays: `InputsRpmBarTests` (estados e cores, sem luzes some, item desligado, só a parte do volante, prévia, o
  presenter só avisa mudanças, alocação).

## Docs
`docs/02` (tipografia e duas linhas na tabela de dados de corrida), `docs/03` §7, `docs/04` (convenções, §4 e §8),
`docs/05` §5.19, §5.22 e §5.23 (novos), `docs/06` (tabela do SessionInfo e a seção "Luzes de troca"), `docs/11`
§Monitores, `design/README.md` (o mockup do Inputs não tem a barra), `docs/decisoes.md`, `docs/roadmap.md` (L.12).

## Falta
- **Na tela** (sem "pode rodar" nesta branch):
  - Mapa com a gravação de Winton pelo `map-shot.ps1 -Replay` (com `-TrackMaps` da pasta da corrida): redonda e
    retangular, com e sem fundo, com "Cores por classe" ligado e desligado; conferir a pista clara, os pontos, o pit lane
    (se a gravação passar por ele), a linha de chegada, os setores e a seta.
  - Escala num perfil novo: abrir o app numa pasta de dados vazia; o resumo do passo Pronto diz "115%", o log diz o
    monitor, e no modo edição a etiqueta mostra "115%" com a pílula marcada.
  - Barra de RPM: na prévia do Inputs (cenas "brake" e "exit") e com o simulador. Com o simulador acelerado, o pisca
    fica rápido demais (ele segue o relógio da sessão); no jogo e no `--replay`, 4 vezes por segundo. As gravações
    antigas não guardam as luzes de troca: a barra não aparece no `--replay` delas.
- **Conferir no jogo (corrida de F1600):** os valores de troca do carro no YAML da gravação nova; a barra amarela e
  vermelha junto com as luzes do painel do carro e o pisca no limitador; o Mapa claro com carros por perto e no pit lane.
- **Fora desta etapa:** I1, I2, I4, SE1 a SE4, RA1 a RA3, M2 a M4, C3, C4, D3, SC1, SC3 e SC4; o "Padrão" do modo edição
  pela regra do monitor (proposta acima); a cor da pista inteira (acima).
- **Já existia na `main`:** o `dotnet format --verify-no-changes` reclama de quatro linhas do
  `SessionInfoParser.cs` (177, 178, 183 e 184, comentários dentro da lista de argumentos do `Driver`); confirmado com a
  versão da `main`. Não mexi.

## Ajustes da revisão
- **B1, posições padrão a 115 %.** O `PlacementMath.DefaultPosition` somava a largura do Relative (352) e a altura do
  Delta (150) de 100 %, e o lado a lado das partes do Inputs somava a largura de 100 % de cada parte. Num perfil novo em
  1440p, com tudo a 115 %, o Combustível nascia ~21 px por cima do Relative (no pacote Essencial, o padrão da
  introdução), o Delta cobria ~6 px do Setores (Completo) e o gráfico do Inputs separado cobria ~25 px dos pedais.
  - Agora o `DefaultPosition` recebe a escala do vizinho (`PlacementMath.NeighborOf`: Relative para o Combustível, Delta
    para o Setores), e o `PlacementMath.SideBySide` multiplica a largura de cada parte pela escala dela. O
    `OverlayManager` lê a escala da janela (no modo edição já tem o que ainda não foi gravado); a posição do Inputs
    inteiro, de onde as partes partem, também usa a escala dele.
  - Testes no `PlacementMathTests`: sem sobreposição a 115 % em 5120×1440 e em 2560×1440, nos três pacotes, com os
    tamanhos do teste de 1080p vezes 1,15 (mais o Setores, 330×160); o vão de 32 px entre Combustível e Relative e de
    16 px entre Delta e Setores continua; as contas a 100 %, a 115 % e a 150 % do Windows; as partes do Inputs com 10 px
    entre elas. Conferido: os testes novos falham com a conta antiga (5 falhas) e passam com a nova.
  - Visto ao conferir os vizinhos, e que já existia na `main`: em 1080p a 100 %, no pacote Completo, o Setores
    (330×160, de 262 a 422 px) encosta 12 px no Radar (de 410 a 630 px), os dois centralizados. O Radar só aparece com
    carro ao lado, e o teste de 1080p não inclui o Setores. Não mexi: ficou na caixa L.13 do `docs/roadmap.md`.
- **D1, perfil salvo com a coluna do volante desligada.** Com a barra ligada no padrão, um perfil de antes desta branch
  com Volante, Marcha, Velocidade e ABS/TC desligados passaria a mostrar uma coluna vazia (ou a janela "Inputs · volante"
  vazia no modo Separados) num carro sem luzes de troca. O perfil passou para a versão 3: o `SettingsMigrator`, para
  versão < 3 sem nenhum desses quatro itens, grava a barra desligada. Vale também para perfis que vêm de um backup.
  Testes no `NewProfileScaleTests`: o JSON antigo sem a coluna não mostra a parte do volante (falha sem a migração,
  conferido); com qualquer um dos quatro ligado, ganha a barra; um perfil já na versão 3 com só a barra fica como está.
- **N1.** A linha "Tamanho dos overlays · pela altura da sua tela" da introdução só aparece quando o perfil nasceu nesta
  abertura (`SettingsService.StartedWithNewProfile`: não havia arquivo do perfil ativo). Com o `settings.json` apagado e
  o perfil ainda lá, a introdução volta, mas a escala é a salva e a linha não aparece. Teste `NewProfileStartTests`
  (App).
- **N2.** O `docs/05` §5.23 diz que o "Restaurar padrão" de um overlay e o "Padrão" do modo edição voltam a escala para
  100 %.
- **N3.** O `App.NewProfileScale` roda dentro do carregamento do perfil, na abertura; sem monitor, o
  `Monitors.Primary()` lança. Agora um `try` devolve 100 % e registra um aviso no log.
