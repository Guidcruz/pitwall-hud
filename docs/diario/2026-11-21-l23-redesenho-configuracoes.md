# L.23 Redesenho, Configurações por dentro e o passo 4 da introdução (2026-11-21)

Branch `etapa/l23-redesenho-configuracoes`, a partir da `main` em `f42db26` (com a L.21 e a L.22). Aprovado pelo Guilherme
em 21/11 ("pode começar"). Caminho completo (revisor, testador, teste na tela). Especificação: `docs/03` §2 e §7,
`docs/02` (componente 14), `docs/09`, `docs/05` §5.23, `docs/11` §Monitores e o canvas em
`design/mockups/redesenho-2026-11-18/` (`Configuracoes.dc.html`, `Intro-Passo4.dc.html`). Nada rodou na tela (sem "pode
rodar").

## O que mudou
- **Configurações** (`SettingsPage.xaml`, `SettingsPageViewModel`): o cabeçalho de 68 px com "Configurações" (30 px) e
  "Valem para o app inteiro, em todos os perfis"; o trilho de seções de 252 px com as 8 seções e o resumo de uma linha;
  à direita, uma seção aberta por vez, com o título de 24 px e o "?" de 26 px, e o corpo com rolagem própria. Sem grupos
  recolhíveis e sem "Abrir tudo / Fechar tudo". O item do trilho é o mesmo das telas de configurar (o `ConfigSection` e
  o modelo `SectionRailEntry`, que passou do `OverlayConfigPage.xaml` para o `ConfigResources.xaml`); as seções são
  rádios com o título como nome (o UI Automation seleciona pelo `Select`).
- **Os resumos** (`SettingsSummaries`, sem WPF): "Escuro · Laranja · 1440×810", "Na tela do jogo · agora na Tela 2",
  "1 de 4 ligados", "Automático · Português", "°C · km/h · L", "10 Hz · GPU ligada", "2 de 3 ligadas" e
  "Documentos\PitWallHUD", pelos valores de verdade (antes o Desempenho dizia "GPU on/off" em inglês fixo e a pasta era
  um texto fixo).
- **Tela dos overlays** (`ScreenSection.xaml`): a frase de cima, a faixa verde "Agora" com a frase do que vale (a tela em
  negrito) e, à direita, "Escala inicial 115% · a tela tem 1440 px de altura"; os cartões de rádio ("Na tela do jogo"
  com o selo "Padrão" e a nota, uma por tela com o tamanho, "principal" e "o jogo está aqui"); a miniatura grande numa
  caixa de 458 px, com a disposição em 410×230, cada tela um botão com o número, o tamanho, "os overlays nascem aqui" na
  que vale e o nome para o leitor de tela, e a legenda; "Trazer todos para esta tela" com o botão "Trazer todos para a
  Tela N" e a frase com o número; o rodapé da numeração. A escolha, o "Trazer todos" com backup antes e a pergunta da tela
  do jogo continuam os da L.20 (`OverlayScreenService` não mudou).
- **`ScreenPickerViewModel`** ganhou os cartões (`ScreenCard`), a escala da faixa, os textos do "Trazer todos", o resumo
  do trilho e a miniatura com o tamanho da caixa de quem usa (410×230 nas Configurações, 230×130 na introdução); cada
  tela da miniatura tem o comando de escolher. As pílulas da introdução são as mesmas de antes.
- **Passo 4 da introdução** (`OnboardingWindow.xaml`, `ScreenPicker.xaml`): num passo só, com a margem do canvas; o título
  de 34 px e a frase; os três pacotes lado a lado (rádio, nome, "Recomendado", "5 de 9" em mono, a descrição de 2 linhas e
  as 9 siglas, ligadas no acento e desligadas tracejadas, com o nome do overlay na dica); a nota das siglas apagadas; e o
  painel "Em qual tela os overlays nascem?" com as pílulas, a frase do que vale, "Dá para mudar depois…" e a miniatura de
  230×130 com a legenda. O comportamento dos pacotes (L.16, o backup ao rever) não mudou.
- **Textos:** 31 chaves novas, 4 que saíram (`Common.OpenAll`, `Common.CloseAll`, `Onb.ScreenBody`, `Onb.Pack.All`) e
  algumas que mudaram (detalhe em `docs/09`, "Na L.23"). Nenhum texto cita o jogo.
- **Desempenho:** nada no caminho de 60 Hz nem nos overlays; nenhum timer novo. As telas e a janela do jogo continuam
  lidas só quando a seção aparece e depois de uma escolha.

## Decisões da implementação (confirmadas pelo Guilherme em 21/11; `docs/03` §2 e §7, "Como ficou na L.23")
1. O painel da seção nas Configurações segue o canvas: título e "?", sem o cabeçalho de 56 px com borda, sem "N alteradas"
   e sem "Restaurar esta seção" (o `docs/03` §2 não os pede; o `docs/02` dizia o contrário e ganhou a nota).
   Recomendo manter.
2. Ao entrar, a primeira seção (Aparência do app), como nas telas de configurar; depois, a última aberta. O canvas mostra a
   Tela dos overlays aberta, mas não como regra. Recomendo manter.
3. O "?" de cada seção abre uma explicação curta, com oito textos novos (`Settings.Help.*`). Recomendo que o Guilherme leia
   os textos (estão no `docs/09`) e ajuste o que quiser.
4. O resumo da Tela dos overlays diz "Na tela do jogo · agora na Tela N" também com o jogo fechado (a principal); em
   espanhol "Pantalla del juego · ahora la 2", para caber. O do Desempenho ganha "· econômico" no modo econômico. O dos
   Dados do app são as duas últimas partes do caminho de verdade (no PC do Guilherme, "Documentos\PitWallHUD").
   Recomendo manter.
5. A faixa "Agora" é sempre verde, também com a tela escolhida desconectada (o `docs/03` §2 lista essa frase na faixa
   verde). A escala e a altura vão em negrito (no canvas, em mono). Recomendo manter; se o desconectado pedir outra cor,
   é uma linha.
6. Clicar numa tela da miniatura escolhe aquela tela, também quando é a do jogo (a escolha sai de "Na tela do jogo").
   Recomendo manter: é o que o nome do botão diz ("Escolher a Tela 2").
7. No passo 4: as siglas na ordem dos cartões da tela Overlays, com o nome do overlay na dica, no lugar da linha com os
   nomes; o cartão marcado com a borda no acento (canvas); e o texto do Completo em inglês mais curto ("All 9, everything
   on in each. …"), porque o de antes ia a 3 linhas. Recomendo manter.

## Testes novos (`PitWall.App.Tests`)
- `SettingsPageTests` (18 casos): os resumos com os exemplos do `docs/03` (e em inglês e espanhol), os resumos que
  acompanham os valores, o trilho com as 8 seções na ordem e a primeira aberta, uma seção por vez com o "?" dela (que fecha
  ao trocar), o "?" nos três idiomas sem citar o jogo, a seção lembrada, a pasta de verdade no resumo, a faixa "Agora" com a
  escala (115 % no ultrawide do jogo; 100 % e 1152 px na principal a 125 % com o jogo fechado), a miniatura com as medidas
  do canvas (0,0799 px por pixel físico) e os nomes de cada tela, o clique numa tela e num cartão, o "Trazer todos" com
  backup antes e a mensagem (e sem backup), e os pacotes da introdução com a contagem e as 9 siglas.
- `SettingsLayoutTests` (14 casos): as Configurações a 1440×810 nos três idiomas, gratuito e apoiador, com o jogo aberto e
  fechado, cada seção com o "?" fechado e aberto; o passo 4 a 1100×720 nos três idiomas, na primeira abertura e revendo; e
  as provas de que a medida pega o trilho que rola, a seção que rola e o passo 4 que rola.
- `LayoutProbe` (novo, sem testes próprios): a medida sem janela que era do `ConfigPageLayoutTests` (a moldura, o leiaute,
  o texto cortado, o resumo numa linha), agora usada pelos dois. `GameConnector` saiu do `OverlayScreenServiceTests` para
  um arquivo próprio.

## Números (medida sem janela)
- Configurações: área 1216×715 a 1440×810. Trilho: 456 px em 602, sem rolar. Resumo mais largo: 157 px (pt, "Na tela do
  jogo · agora na Tela 2") dos ~209 da linha. Tela dos overlays: 544 a 562 px em 600 (rola no painel só com o "?" aberto);
  as outras seções, de 83 a 299 px.
- Passo 4: área 1084×681 a 1100×720; o passo tem 472 px (pt, es) e 492 px (en) em 561, sem rolar. As descrições em 2 linhas
  e as 9 siglas numa linha nos três idiomas.
- O que não deu para medir sem janela: a escala do Windows acima de 100 % e outra moldura (como na L.21 e na L.22), o foco
  de teclado e o leitor de tela, e o desenho de verdade (as cores e o tracejado das siglas): fica para a tela.

## Roteiro
- `tools/qa/app-screens.ps1`: no `pages-*`, nas Configurações, abre "Tela dos overlays" pelo trilho (`Select`), espera a
  faixa "Agora" e o rodapé da numeração e fotografa (`configuracoes-tela-dos-overlays`); no `intro`, confere "Em qual tela
  os overlays nascem?" no passo 4. Saiu o passo "sem 'Abrir tudo'" das telas de configurar (a chave não existe mais). O
  roteiro não foi rodado nem analisado pelo `Parser` (o hook barrou a análise pela ferramenta; fica para o testador). BOM
  mantido. Nenhum passo novo toca em "Enviar", "Ativar", "Perdeu" ou "claim".

## Pendências e fora do escopo
- O teste na tela (roteiro no relatório ao Orquestrador).
- As fotos das Configurações e do passo 4 foram vistas fora da janela (desenho para PNG num teste temporário, apagado
  antes do commit); não substituem a tela.

## Correções da revisão 1 (segundo commit, sobre o `683d600`)
As 7 decisões acima continuam esperando o Guilherme; nada delas mudou.
- **BLOQUEIA 1, a Tela dos overlays em janela estreita:** com a miniatura fixa de 458 px ao lado, a 1152×648 os cartões
  ficavam com ~128 px (medido: o selo "Predeterminado" e os títulos espremidos) e na largura mínima a miniatura nem cabia.
  Agora a seção tem dois leiautes (`ScreenSection.xaml.cs`, pela largura da seção, que vem do painel e não do conteúdo):
  a partir de 742 px (cartões de 260 + vão de 24 + caixa de 458), o do canvas; abaixo, uma coluna só, com a escala
  embaixo da frase "Agora", os cartões na largura toda, a miniatura embaixo deles (encolhendo num `Viewbox` se o painel
  tiver menos de 458 px) e o botão "Trazer todos" embaixo da frase. Escolhi empilhar, e não encolher a miniatura ao lado,
  porque a ~120 px de cartões ela ficaria ilegível e os cartões continuariam espremidos.
  - Medido (`SettingsLayoutTests`, três idiomas, jogo aberto e fechado): 1440×810 e 1600×900 em duas colunas (cartões de
    426 e 586 px); 1280×720 (738 px de seção), 1152×648 (610) e 980×640 (438) numa coluna, com os cartões nessas
    larguras, a miniatura de 458, 458 e 438 px e nada cortado; a seção rola no painel (de 852 a 995 px).
  - Nessas alturas o trilho rola um pouco (456 px em 440 a 1152×648 e em 432 a 980×640), como a tela Overlays em janelas
    menores; o "sem rolar" do trilho continua exigido a 1440×810.
  - A medida das outras seções na largura mínima achou dois cortes, corrigidos: o "Idioma do app" passou a ter o rótulo em
    cima e as pílulas embaixo (como o Tamanho da janela), e o rótulo do `SwitchRow` (`Styles.xaml`) quebra a linha em vez
    de ser cortado ("Esconder a janela quando nenhum jogo compatível estiver aberto" a 980 px). O `SwitchRow` é usado em
    outras telas também; lá ele só quebra quando falta espaço.
  - Passo 4 na janela mínima da introdução (900×620): rola e as descrições vão a 3 linhas, mas o nome "Essencial" era
    cortado ao lado do selo; agora ele encolhe para caber (`Viewbox`). A 1100×720 nada mudou.
  - Prova nova: com a miniatura presa ao lado a 1152×648 (o leiaute de antes), a medida acusa "cartões espremidos" (128 px).
- **DEVE 1:** trocar de seção volta a rolagem do painel para o topo (`SettingsPage.xaml.cs`, como o
  `OverlayConfigPage.xaml.cs`); teste `Another_section_starts_at_the_top` (rolada a 100 px, a outra seção abre em 0).
- **NITs:** o comentário do `LanguageName` (o nome do idioma nele mesmo); a frase dos idiomas no `docs/03` §2; a altura
  lógica foi para o Core (`InitialOverlayScale.LogicalHeight`, com a proteção da escala que não é número; usada pelo
  `For` e pela faixa "Agora"; teste com 1440 a 1,25 = 1152 e 2160 a 1,5 = 1440); e os itens da miniatura são os mesmos
  enquanto as telas são as mesmas (`ScreenThumbItem` virou objeto observável, como os cartões), para o botão com o foco do
  teclado não ser recriado depois da escolha (teste no `SettingsPageTests`).
- O passo 4 a 1100×720 mede 472 px nos três idiomas desde o encurtamento do texto do Completo em inglês (a primeira
  versão desta nota dizia 492 em inglês, de antes dele).

## Revisão 2 (aprovada, com 2 NITs corrigidos no terceiro commit)
- Os comentários do `ScreenSection` dizem duas colunas a 1440×810 e 1600×900, e uma coluna a 1280×720, 1152×648 e na
  largura mínima; o teste virou `Settings_fit_at_1280x720_and_1600x900` e afirma o leiaute de cada caso. O limite de 742 px
  não mudou: se 1280×720 deve ficar em duas colunas é uma pergunta para o Guilherme.
- Confirmação do Guilherme em 21/11 ("recomendados"): as 7 decisões da implementação ficam como propostas, com os oito
  textos do "?", e a 1280×720 continua numa coluna só, com o limite de 742 px (`docs/decisoes.md`, `docs/03` §2 e §7).
