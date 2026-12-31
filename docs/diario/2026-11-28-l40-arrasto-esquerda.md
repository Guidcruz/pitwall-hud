# L.40: o arrasto com a tela escalada à esquerda (2026-11-28)

## Estado final
- Feita pelo desenvolvedor na branch `etapa/l40-arrasto-esquerda`, a partir da main `c99f3e5`, com o "pode começar" do Guilherme de 28/11. Decisão 5 da [auditoria de 27/11](2026-11-27-auditoria.md), achado C2.
- O desenvolvedor não abriu nada na tela: nenhum app nem janela, nenhuma escala nem posição de tela mudada. Rodou só o build, os testes, o `dry-check.ps1`, o `ensure-bom.ps1` e o `set-scale.ps1 -SelfTest`, que não lê nem muda tela nenhuma. Os testes na tela (o da rodada 4 e o que passou) foram do Orquestrador, com o "pode rodar" do Guilherme.
- **O risco existe pela leitura**, com a tela escalada à esquerda ou acima de uma a 100 %. Com a tela escalada à direita ou abaixo, o piscar não acontece; um overlay estreito com a etiqueta mais larga que ele, encostado na divisa, pode ter a janela numa tela e o corpo na outra, e o fim do arrasto cuida disso (B1).
- **Corrigido:** no arrasto do modo edição, a troca de escala do overlay fica para o soltar (`913fa22`). A conta de onde o corpo fica está no `PlacementMath.AfterScaleChange` (`4bda290`), com 5 testes.
- **Rodada 2** (revisão do `5824022`: 1 BLOQUEIA, 2 DEVE, 3 NIT), em `ef67c5e` (o app) e `5f4e374` (o roteiro): o soltar também aplica a escala quando o Windows vê a janela noutra escala que a do WPF (B1, `PlacementMath.ScaleAfterDrag`, com 6 testes novos; o do B1 falha com a regra antiga); a troca pendente espera a janela voltar a aparecer (D1); esta nota sem a frase "à direita, não" (D2); o `DragAnchor`, o comentário do `SendMessage` e o corpo maior que a área útil centrado (NIT). O `-Cross` ganhou o passo do Delta na borda.
- **Rodada 4, o 1º teste na tela** (1920 à direita da 2K a 150 %, no `f450c0e`; correção no `381b764`): RESULTADO FALHOU, por duas medidas do roteiro, e não do app. O B1 passou (o Delta de 172×55 lógicos na borda terminou com 171×55 dentro da 1920), e o `sobre-a-divisa` também. O roteiro agora mede a altura da janela, e não a largura, que carrega a etiqueta; e mede o ponto parado ao soltar já com o encaixe. Aplicado aos CSVs desse teste, o critério novo dá 1 mudança de altura por arrasto, nenhuma com o botão apertado (abaixo, "Rodada 4").
- O comentário do `PlacementMath.MonitorOfBody` agora diz o que o código garante: a tela é a da maior parte do **corpo**. O Windows olha a janela inteira.
- O `edit-mode.ps1 -Cross` vale com a tela de qualquer lado e mede a piscada (`85f5586`). O `set-scale.ps1` e o `dpi-scale.ps1` já achavam a tela pelo tamanho; só os comentários diziam "da direita".
- `dotnet build -warnaserror`: 0 avisos em Debug e em Release (com `--no-incremental` no `5f4e374`; a rodada 4 não tocou em `.cs`, e o build e os testes rodaram de novo no `381b764`).
- `dotnet test` verde nas duas, com as quatro variáveis e uma pasta temporária, no `381b764`: Core 605, Licensing 41, Online 137, Overlays 483 (eram 472), Recording 11, Connectors.IRacing 121, Settings 352, App 650.
- `dotnet format --verify-no-changes --include` nos 4 `.cs` tocados (até a rodada 2; a 3 e a 4 só mexeram em roteiro e nota): limpo. `dry-check.ps1` nos 3 roteiros: OK. BOM nos `.ps1`: sim.
- **Feita em 28/11: o teste na tela passou no `f4b750a`** ("Teste na tela que passou", abaixo). Com a 1920 a 150 % à direita da 2K e à esquerda, em (−1920,360), deu RESULTADO: OK; nas duas os seis arrastos passaram, e o Delta na borda terminou na escala da tela da direita. A medição da L.35 segue na caixa da L.35; o olho do Guilherme fica em "Para o olho".

## O risco, pela leitura
O `OverlayWindow.MoveBodyTo` põe a janela com um `SetWindowPos`. Quando a maior parte da janela passa para uma tela com outra escala, o Windows manda o `WM_DPICHANGED` dentro dessa chamada. O WPF troca a escala e aplica o retângulo sugerido (`HwndTarget.OnDpiChanged`, conferido no código do WPF). Depois, o `MoveBodyTo` põe o corpo de novo no ponto do arrasto: o canto de cima à esquerda fica parado, e a janela cresce ou encolhe para a direita e para baixo.

- **Tela escalada à direita ou abaixo:** a janela cresce para dentro da tela nova, ou encolhe para dentro da tela de 100 %. A maior parte continua onde estava. É o caso que a L.34 testou: o piscar não acontece. Um overlay estreito com a etiqueta mais larga que ele, encostado na divisa, pode ter a janela numa tela e o corpo na outra, e o fim do arrasto cuida disso (B1, abaixo).
- **Tela escalada à esquerda:** vale para os dois sentidos. Exemplo, com o Standings do teste a 150 % da L.34: corpo de 1227×612 a 150 % e 818×408 a 100 %; janela de 846×456 a 100 % e de 1269×684 a 150 %.
  - Vindo da 2K, a janela de 846 px passa a ter a maior parte na 1080p e cresce para 1269 px a partir do canto: fica com 451 px na 1080p e 818 na 2K.
  - O Windows troca para 100 % no movimento seguinte, a janela encolhe, a maior parte volta para a 1080p, e assim por diante.
  - A faixa em que isso acontece tem uns 210 px de arrasto, e vale para os dois sentidos.
- **Tela escalada acima:** o mesmo na vertical, numa faixa de uns 114 px.
- Os testes da conta mostram os dois lados, com o `MonitorOfWindow`: crescendo a partir do canto, a janela volta para a outra tela ("era a piscada").

## A correção
- **`OverlayWindow`:**
  - No arrasto do modo edição (mover ou as alças), o `HwndSource.DpiChanged` marca o aviso do Windows como tratado. O WPF fica na escala de onde o arrasto saiu (`HwndSource.OnDpiChanged`). O tamanho, a margem e o `DpiScale` continuam coerentes.
  - Durante o arrasto o overlay não muda de tamanho, e nada pisca.
  - Ao soltar, se o Windows trocou a escala no meio e a tela da maior parte do corpo tem outra escala que a janela, a janela manda o `WM_DPICHANGED` a si mesma, com o dpi da tela e o retângulo da conta. O WPF faz o mesmo que faria com o do Windows. Depois o `MoveBodyTo` põe o corpo no ponto.
  - A troca também é aplicada quando o mouse é tomado no meio do arrasto (`LostMouseCapture`) e quando o modo edição fecha com o botão apertado.
  - Um clique só para selecionar não mexe na escala.
- **A etiqueta:** passou a medir o tamanho lógico na escala em que a janela desenha. Medido pela tela, ele mudaria no meio do arrasto e voltaria ao soltar.
- **`PlacementMath.AfterScaleChange`:** sem WPF, ao lado do `MonitorOfBody`, na exceção registrada da regra 1 (decisão 13 da auditoria). Ao soltar:
  1. o corpo muda de tamanho em volta do ponto parado: o que estava sob o cursor continua sob ele; nas alças, o ponto parado é o canto oposto;
  2. o corpo fica dentro da área útil da tela dele, como quando o conteúdo cresce (`KeepInsideWorkArea`); maior que ela, centrado (rodada 2);
  3. se a maior parte da janela inteira ainda cair numa tela com outra escala (um overlay estreito com a etiqueta mais larga que ele, encostado na divisa), a janela anda para o meio da área útil, em até 8 passos, só no eixo em que passa da tela, até não cair mais.

  Com isso o Windows não troca a escala de volta no soltar em que ela é aplicada. Sobra o caso em que o soltar não aplica nada porque a tela do corpo tem a escala da janela, mas o Windows vê a janela na outra: o B1, abaixo.
- **O B1 (rodada 2):** o Delta, com 286 px de corpo e etiqueta de 620 lógicos, encaixado na borda direita da 2K com a 1920 à direita, tem o corpo na 2K e a maior parte da janela na 1920. O Windows passa a ver a janela a 150 % (o aviso chegou no meio do arrasto e ficou para o soltar, que não aplicou nada: o corpo continuou na 2K). Levado depois para dentro da 1920, o Windows não manda aviso nenhum, nada fica pendente, e o overlay ficava a 100 % numa tela a 150 %. A decisão foi para o `PlacementMath.ScaleAfterDrag`:
  - aplica quando a escala trocou no meio do arrasto **ou** quando o `GetDpiForWindow` discorda da escala do WPF;
  - a escala aplicada é sempre a da tela com a maior parte do corpo; igual à da janela, nada muda (um clique só para selecionar não mexe);
  - com o Windows e o WPF de acordo e nada pendente, as telas nem são listadas (o clique comum continua barato).
- **D1 (rodada 2):** com a janela escondida no soltar, a troca pendente não é mais descartada; o soltar seguinte a aplica, e a discordância do Windows também a pegaria. Um aviso com a escala que o WPF já tem é tratado sem marcar troca pendente.
- **Regra 6:** uma lista de telas (`Monitors.All()`) por soltar, só quando a escala trocou no meio do arrasto ou o Windows discorda do WPF (rodada 2); fora disso, um `GetDpiForWindow` por soltar; nada por quadro.
- **Testes** (`OverlayScreenTests`; a 1080p a 150 % à esquerda da 2K, em (−1920,360), e acima dela, em (320,−1080)):
  - da 2K para a esquerda: o corpo vai para (−1227,480), inteiro na 1080p, e a janela fica com 21 px na 2K;
  - da esquerda para a 2K: o corpo vai para (0,520), e a janela fica com 14 px na 1080p;
  - da 2K para cima: o corpo vai para (380,−660);
  - solto no meio da 2K: o ponto sob o mouse continua sob ele (60 px a 150 % viram 40 a 100 %);
  - o Delta com a etiqueta de 620 lógicos: anda 93 px para dentro da 1080p, só na horizontal;
  - rodada 2: o corpo de 2250 px numa área útil de 1920 fica centrado (165 px de cada lado);
  - rodada 2, a decisão de aplicar: o Delta na borda da 2K com a 1920 à direita tem o corpo na 2K e a janela na 1920; um clique com o Windows e o WPF de acordo não lista as telas; o Delta encaixado na borda fica a 100 %; levado depois para dentro da 1920, passa a 150 % (o B1: falha com a regra antiga, conferido revertendo a condição por um momento); atravessar e voltar, ou fora de todas as telas, não muda nada.
- **O que fica sem teste automático:** o `WM_DPICHANGED` adiado e o mandado ao soltar precisam de janela. Quem confere é o roteiro na tela (abaixo).

## O roteiro (`tools/qa/edit-mode.ps1 -Cross`)
- **O lado da tela:** sai da posição dela em relação à principal: à esquerda, à direita, acima ou abaixo, por um lado inteiro encostado. A tela do `-Monitor 1920x1080` continua achada pelo tamanho.
- **A divisa:** o passo "sobre a divisa" (o Standings com 20 px na principal, contado na tela dos overlays) vale para os quatro lados. A etiqueta é conferida pela conta, em x ou em y.
- **A piscada:** cada arrasto do `-Cross` é medido (`MeasuredDrag`).
  - A janela do Standings é amostrada a cada milissegundo, 30 ms por passo do mouse, mais 400 ms antes de soltar e 1,5 s depois. Cada amostra guarda o retângulo e o `GetDpiForWindow`.
  - A etiqueta é lida a cada passo.
  - Reprova:
    - a escala da janela trocando mais de uma vez num sentido;
    - a altura da janela mudando com o botão apertado, ou mais de uma vez (mais de 6 % ou 8 px entre duas amostras). Até a rodada 4 era o tamanho, com a largura junto (abaixo);
    - o tamanho lógico da etiqueta mudando (2 px mais 2 % de folga);
    - depois de soltar, a janela noutra escala que a da tela com a maior parte do corpo, ou com outro tamanho lógico.
  - As amostras ficam em `<S>\arrasto-<nome>.csv`.
- **A varredura da divisa:** depois do "de volta", o Standings vai para 20 px antes da divisa, no meio da faixa comum das duas áreas úteis. Atravessa devagar, uns 12 px por passo, até ficar inteiro na principal, e volta. Cada sentido é medido à parte. Foto `edit-7-divisa.png`.
- **O corpo no cursor (`Compare-Ends`):** agora espera o vão vezes a escala nova ÷ a antiga, porque a escala troca ao soltar, em volta do ponto que o mouse segura. Desde a rodada 4, o vão é o medido ao soltar, e não o de quando o mouse pegou (abaixo).

## Rodada 4: o 1º teste na tela (2026-11-28)
Com a 1920 à **direita** da 2K a 150 %, no `f450c0e`, pelo Orquestrador, com o "pode rodar" do Guilherme. Fotos e CSVs em `%TEMP%\pitwall-qa-shots\l40-direita-150`. O resultado foi FALHOU, pelas duas medidas abaixo.
- **O que passou:**
  - o B1: o Delta na borda tinha o corpo na 2K a 100 % e a janela vista a 150 %; dentro da 1920, ficou com 171×55 lógicos, e eram 172×55 na borda;
  - o `sobre-a-divisa`.
- **Falha 1, a largura da janela (`para-a-principal`, `de-volta`, `divisa-para-a-principal` e `divisa-para-a-tela-dos-overlays`).** A medida estava errada; o app estava certo.
  - Nos CSVs, a altura fica a mesma o arrasto todo com o botão apertado e muda uma vez ao soltar, na razão 1,5. No `para-a-principal`, 439 até soltar e depois 293 e 291.
  - Só a largura muda com o botão apertado, e não na razão 1,5: 778 → 891 ao apertar, 880, 901, 912 e 855.
  - **A causa está no código.** A janela tem `SizeToContent` (`OverlayWindow.cs:89`), e o `_frame` leva o corpo (`_box`, `:46`) e a etiqueta (`_label`, `:118-119` e `:500-502`) na mesma grade, com a margem do modo edição (`EditPadding`, `:37`, 14 dos lados e 34 em cima).
    - A largura da janela é a maior entre o corpo e a etiqueta, mais 28 lógicos.
    - A etiqueta só aparece no selecionado (`ApplyVisualState`, `:414`): no clique, 778 virou 891.
    - O texto dela muda com os dígitos de x e de y (`UpdateCoords`).
    - As pílulas são refeitas ao trocar de tela (`BuildScalePills`, "Tela · 60%" com 85, 100 e 115 %, ou "Tela · 100%" com 85 e 115 %). Por isso 912 virou 855 quando o corpo passou para a 2K.
    - A altura não depende da etiqueta: ela fica dentro da margem de cima (`Margin` −28 nos 34) e não muda a altura da grade. A altura é (corpo + 48 lógicos) × a escala em que o WPF desenha. Confere: 291 a 100 % e 439 a 150 % dão 243 e 244,7 lógicos de corpo, os 243 da etiqueta.
  - **O critério novo** mede a altura: no máximo uma mudança por sentido, nenhuma com o botão apertado. A largura fica no registro.
  - **Ele ainda pega a piscada.** A piscada é o WPF trocando de escala e voltando, e a cada troca a altura inteira da janela pula 1,5 vez, muito acima dos 6 % ou 8 px:
    - trocar e voltar no meio do arrasto dá duas mudanças, as duas com o botão apertado;
    - trocar e voltar depois de soltar dá duas mudanças.
    Nos dois casos reprova. A escala do Windows continua contada à parte (no máximo uma troca), e a etiqueta lida a cada passo continua tendo de mostrar o mesmo tamanho lógico.
  - Aplicado aos CSVs desse teste, o critério novo dá: 1 mudança de altura em cada arrasto, nenhuma com o botão apertado, e no máximo 1 troca de escala. O `sobre-a-divisa` não teve nenhuma. Pela largura, eram 2 ou 3 mudanças, 1 ou 2 com o botão apertado.
- **Falha 2, o corpo no cursor no `de-volta` ("(68,39) do cursor, esperado (64,56)").** Também da medida.
  - O app pôs o corpo onde a âncora manda (`DragAnchor` e `PlacementMath.AfterScaleChange`). O esperado é que estava errado.
  - O `Compare-Ends` esperava o vão de quando o mouse pegou, (43,37) a 100 %, vezes 1,5, com 13 px de folga do encaixe.
  - Antes de soltar, o encaixe da grade mexeu o corpo: na última amostra com o botão apertado, a janela estava em (2609,456) a 100 %, o corpo em (2623,490), e o cursor a (46,26) do corpo, já não a (43,37). Os 11 px de diferença na vertical cabem na grade de 8 lógicos da tela a 150 % (12 px).
  - Depois de soltar, a janela foi para (2579,426) a 150 %, com o corpo em (2600,477): o cursor a (69,39), exatamente (46,26) × 1,5.
  - O ponto sob o mouse ao soltar continuou sob ele. É o 26 × 1,5 = 39, e não o 37 × 1,5 = 56 que o roteiro esperava.
  - No `para-a-principal` o encaixe quase não mexeu: o cursor estava a (64,56) do corpo a 150 % ao soltar, e depois a (43,37) a 100 %, que é (64,56) ÷ 1,5. Por isso passou.
  - **A correção:** o `MeasuredDrag` mede o ponto parado ao soltar, pela janela menos a margem na escala em que ela desenhava. Compara o vão da última amostra com o botão apertado (já com o encaixe) com o da última depois de soltar, vezes a escala nova ÷ a antiga, com 3 px de folga. O `Compare-Ends` usa esse resultado, e o vão desde o pegar fica só no registro. Nos arrastos que terminam na borda, a âncora não vale (o app prende o corpo na área útil) e fica só no registro.
  - Sem teste novo no app: não houve defeito dele.
- **NIT do testador:** o `$first = LabelSize $el` foi para dentro do `try`. Se a leitura falhar com o botão apertado, o `finally` solta o botão.
- Os comandos do teste na tela não mudaram.

## Teste na tela que passou (2026-11-28, no `f4b750a`)
Rodado pelo Orquestrador com o "pode rodar" do Guilherme de 28/11. A escala foi posta e tirada pelo `set-scale.ps1`. A mudança de posição da 1920 foi feita pelo Guilherme nas Configurações do Windows (o hook bloqueou o comando do Orquestrador, como devia). No fim, a escala voltou a 100 % e o Guilherme devolve a 1920 a (2560,360). Fotos e CSVs em `%TEMP%\pitwall-qa-shots\l40-direita-150-r4` e `l40-esquerda-150-r4`.
- **A 1920 à direita da 2K, a 150 % (17:42): RESULTADO: OK.**
  - Os seis arrastos em PASSOU: `para-a-principal`, `de-volta`, `divisa-para-a-principal`, `divisa-para-a-tela-dos-overlays`, `sobre-a-divisa` e `delta-para-dentro`.
  - A altura da janela teve 1 mudança, ao soltar, e nenhuma com o botão apertado.
  - O ponto parado deu True nos dois arrastos do `Compare-Ends`.
  - O Delta na borda (o caso do B1) terminou dentro da 1920 a 150 %: 172×55 lógicos na borda, 171×55 dentro, "corpo na escala da tela da direita: True".
- **A 1920 à esquerda da 2K, em (−1920,360), a 150 % (18:08): RESULTADO: OK.**
  - Saiu "a tela dos overlays fica à esquerda da principal", e os mesmos seis arrastos passaram.
  - O Delta na borda teve o corpo na 1920 a 150 % e a janela vista a 100 %. Terminou dentro da 2K a 100 %: 171×55 lógicos na borda, 172×55 dentro, True.
- **O ponto parado do `divisa-para-a-tela-dos-overlays` deu False nas duas.** À direita deu (262,182), com esperado (357,182); à esquerda, (465,182), com esperado (362,182). Desde a rodada 4 essa linha é só registro nos arrastos que terminam na beirada, e a leitura do código confirma por quê:
  - Esse arrasto termina com o corpo a 20 px da divisa, ainda no tamanho da escala de onde saiu (100 %). Ao soltar, ele cresce 1,5 vez em volta do cursor, que fica no meio do corpo, e a borda do lado da divisa avança por cima dela.
  - O `PlacementMath.AfterScaleChange` prende o corpo dentro da área útil da tela dele (a função `Inside`). O corpo anda para longe da divisa, e o cursor fica mais longe da borda de onde o corpo foi empurrado.
  - À direita, a tela da 1920 começa na divisa: o corpo foi empurrado 95 px para a direita, e o vão em x caiu de 357 para 262.
  - À esquerda, a 1920 termina na divisa: o corpo foi empurrado 103 px para a esquerda, e o vão subiu de 362 para 465.
  - O y bateu nas duas (182), porque só o eixo da divisa é preso.
  - É o "dentro da área útil" da conta, e não uma âncora errada.
- **O Delta na borda (rodada 2, B1):** com a tela dos overlays à esquerda ou à direita da principal. O Delta vai para a tela da esquerda, 400 px antes da divisa, e é encaixado na borda direita dela; o roteiro confere que o caso se formou (o corpo numa tela e o `GetDpiForWindow` na escala da outra) e leva o Delta, medido, para 300 px dentro da tela da direita. Tem de terminar na escala dela, com o mesmo tamanho lógico; sem a correção, ficava na de onde saiu. O `-Cross` antes só arrastava o Standings, que não forma esse caso.
- **Uma armadilha evitada:** o `Sequence` é palavra reservada no PowerShell 5.1 (workflow). O `dry-check.ps1` acusou, e a função virou `Chain`.

## Para o testador
- **Sem janela:**
  - `dotnet build` e `dotnet test` em Debug e em Release, com as quatro variáveis;
  - os 11 testes novos do `OverlayScreenTests` (5 da rodada 1, 6 da rodada 2);
  - o `dry-check.ps1` nos três roteiros;
  - o `set-scale.ps1 -SelfTest`.
- **Na tela, com o "pode rodar" do Guilherme e o iRacing fechado:**
  1. O Guilherme põe a 1920×1080 à esquerda da 2K (Configurações › Sistema › Tela), com a 2K principal.
  2. O Orquestrador roda `tools/qa/set-scale.ps1 -Monitor 1920x1080 -Scale 150`.
  3. O Orquestrador roda `tools/qa/edit-mode.ps1 -Monitor 1920x1080 -Cross` (**usa o mouse e o teclado**). Tem de sair "a tela dos overlays fica à esquerda da principal", com os arrastos `para-a-principal`, `de-volta`, `divisa-para-a-principal`, `divisa-para-a-tela-dos-overlays` e `sobre-a-divisa` em PASSOU: escala com 1 troca no máximo, altura da janela com 1 mudança, nenhuma com o botão apertado, e a etiqueta sem mudar. Depois, "Delta na borda: … o corpo numa tela e a janela na outra (o caso do B1)" e o arrasto `delta-para-dentro` em PASSOU, com "Delta dentro da tela da direita: … corpo na escala da tela da direita: True" (à esquerda da 2K, a tela da direita é a 2K: o Delta termina a 100 %). A prova do B1 é o `delta-para-dentro` em PASSOU pelo tamanho lógico (o do corpo na borda igual ao de dentro da tela da direita, cada um pela escala da sua tela). O `GetDpiForWindow` sozinho não prova nada: no caso do B1 ele já estava na escala da tela da direita antes da correção. No fim, "RESULTADO: OK".
  4. A mesma rodada com a 1920 de volta à **direita** da 2K, ainda a 150 %: o lado de sempre continua certo, e é o caso do B1 da revisão. O Delta encaixado na borda direita da 2K (y entre 360 e 1440), com o corpo na 2K e a janela na 1920, e depois arrastado para dentro da 1920, termina a 150 %, com o mesmo tamanho lógico.
  5. No fim, `set-scale.ps1 -Scale 100`, e o Guilherme volta a tela para (2560,360).
- **Para o olho:** o Guilherme arrasta um overlay pela divisa com a mão. Ele não pisca, fica com o tamanho de onde saiu até soltar, e ao soltar cresce ou encolhe em volta do mouse.

## Fora do escopo (propostas)
- **As setas sobre a divisa:** cada seta é um `MoveBodyTo` sem arrasto, e a escala troca na hora. Com a tela escalada à esquerda, uma seta que passa a maior parte da janela pela divisa pode trocar a escala e voltar a cada toque. O efeito é menor que no arrasto, porque é um passo de 1 ou 8 lógicos por toque. Proposta: a mesma conta ao fim de cada seta, numa etapa própria.
- **A medição da L.35** (decisão 26), que também está na caixa da L.40, não foi pedida nesta parte.
