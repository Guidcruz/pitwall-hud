# L.21 Redesenho, a moldura (2026-11-18)

Branch `etapa/l21-redesenho-moldura`, a partir da `main` em `16fe6bd`. Aprovado pelo Guilherme em 18/11: a
implementação do redesenho entra na 0.1.0 em três partes (L.21, L.22, L.23); esta é a moldura. Caminho completo
(revisor, testador, teste na tela). Especificação: `docs/03` (§Estrutura geral, §1), `docs/02` (componentes 7, 10 a 16,
"Tokens e medidas do redesenho"), `docs/09` ("Textos novos do redesenho"), `docs/11` §Perfis e o canvas em
`design/mockups/redesenho-2026-11-18/` (`Main.dc.html`, `Navegacao-Futura.dc.html`, `Config-Radar.dc.html` para o
trilho).

## O que mudou
- **Navegação** (`MainWindow.xaml`, `NavigationViewModel`): 208 px; em cima Overlays e o grupo Análise (recolhido,
  desabilitado, "em breve" e a dica "Análise (em breve)" pelo `ToolTipService.ShowOnDisabled`; o clique não faz nada);
  embaixo, depois de uma linha, Ativação, Backup, Configurações, Ajuda, Sobre e "CPU · RAM" em mono 11 `text-muted`.
  Sem rótulos de grupo. O grupo que recolhe (`NavGroupViewModel`, estilo `NavGroup`) e o subitem
  (`NavSubitemViewModel`, estilo `NavSubitem`) estão prontos e testados, sem item falso na tela. Os itens são
  RadioButtons com o texto como conteúdo (o UI Automation acha pelo nome, como antes); o `IsChecked` liga nos dois
  sentidos com a página (o `Select` do UI Automation marca sem clicar) e o clique no item ativo volta da configuração.
- **Trilho de ícones** (56 px, botões de 40×40, estilo `NavRailItem`): nas telas de configurar um overlay
  (`MainViewModel.OpenConfig` liga `Nav.IsCompact`); a Análise apagada a 0,55, com a dica. As telas de configurar por
  dentro não mudaram (L.22), fora o selo da barra.
- **Saíram do menu:** o selo Grátis/Apoiador (já estava no cartão de status da Ativação), a versão (já estava no
  Sobre) e as taxas, que foram para Configurações › Desempenho com o texto de antes (`Nav.Rates`), sem redesenhar a
  página.
- **Perfis:** a fileira de pílulas e a lista "Gerenciar" saíram da tela Overlays. O seletor da barra de cima ("PERFIL",
  o nome, a seta) abre um menu (`ProfileMenu.xaml`, `ProfileMenuViewModel`): a lista com o "último uso", e sobre o
  perfil ativo Novo perfil, Duplicar, Renomear (campo no lugar das ações), "Editar perfil…" e Excluir (pede
  confirmação; com um perfil só fica apagado, com a dica); no rodapé, "N de 5 perfis" ou "N perfis · ilimitados" e a
  mensagem do limite ou do erro, com o menu aberto. "Editar perfil…" abre a janelinha `ProfileCarsWindow` com os carros
  da troca automática ("+ Carro atual" só para apoiador, "Limpar"). Lógica, regras e arquivos de perfil iguais
  (`ProfileManager`, `SettingsService`).
- **Tela Overlays** (`OverlaysPage.xaml`): cabeçalho de 52 px com o título, "5 de 9 ligados no perfil X · pacote Y" e
  a caixa compacta da opacidade (pílulas 60/75/85/100 em mono, "Mesma em todos"; desligada, as pílulas apagam com a
  dica); 9 cartões de 150 px em 3 colunas (sigla de 40 px, nome, descrição curta, chave de 44×24; "Mostrar em" em frase
  numa linha inteira, com o modo no Radar; rodapé com o atalho, o selo e "Configurar →" de 30 px); a faixa das regras
  de 52 px; os botões "Atalhos globais" (resumo "13 atalhos · todos no padrão") e "Extras de apoiador" (48 px, borda
  sólida), um fecha o outro.
- **Selo de apoiador** (`SupporterBadge`, estilo `SupporterBadge`): coração de 13 px em `acc-hi` e "N extras" (cheio e
  "N extras liberados" com o apoio); cartão sem recurso pago não mostra selo. Na barra da tela de configurar, o mesmo
  selo ("N extras de apoiador") e "Tudo grátis" em texto simples no lugar do "100% grátis" com borda (a barra inteira
  muda na L.22). O painel dos recursos abre num `Popup` abaixo do selo.
- **Cabeçalho:** "Jogo conectado · 60 Hz" sem o nome do jogo; "Gravação · 60 Hz" também perdeu o nome (mesma barra,
  regra 2). Barra de 56 px.
- **Tokens:** grupo `layout` em `design/tokens.json` (os do `docs/02`, mais `navRailButton` 40 e
  `settingsSectionRailWidth` 252); `tools/gen-theme.py` gera os `sys:Double` em `Sizes.xaml` (o gerador também
  acrescentou `RadiusOverlayBoxEm` e `RadiusOverlayChipEm`, que estavam no JSON e faltavam no XAML).
- **Textos:** detalhe em `docs/09`, "Na L.21". Duas chaves novas fora das tabelas (`Overlays.ShortcutsSummaryChanged`,
  `Overlays.PackName`); as descrições dos cartões (`Ovl.Desc.*`), `Rules.Desc` e `Rule.vr` passaram aos textos curtos
  do canvas e do `docs/03`; 17 chaves sem uso saíram.
- **Testabilidade:** `OverlaysPageViewModel` recebe `setEnabled`/`applyProfile` e um `IHotkeyRecorder` (o
  `HotkeyBinder` o implementa) no lugar do `OverlayManager` e do `HotkeyBinder`, para ser criado nos testes sem
  registrar atalhos no Windows.

## Testes novos (`PitWall.App.Tests`)
- `NavigationTests` (9): item ativo, Select sem clique, o clique que navega uma vez só, o clique no Overlays do trilho, a Análise sem ação, o grupo e o
  subitem prontos.
- `ProfileMenuTests` (17 casos): lista e "último uso" (dias e semanas), a troca fora do menu, Novo, limite de 5 com a mensagem e o menu
  aberto, apoiador ilimitado, Duplicar, Renomear (nome repetido, vazio), não excluir o último (nem pelo comando),
  Excluir com confirmação, trocar e fechar, "Editar perfil…" com os carros (apoiador e gratuito).
- `OverlaysPageTests` (18 casos): o "Mostrar em" nos três idiomas (com o modo do Radar), troca de idioma, o selo do
  cartão e da barra nos três idiomas, a linha do perfil com e sem pacote, o resumo dos atalhos.
- `OverlaysPageLayoutTests` (7 casos): a tela Overlays de verdade (XAML, tema e fontes do app numa thread STA com um
  `Application`, sem janela) medida a 1440×810 menos a moldura do Windows 11 a 100 % (8, 31, 8, 8) e a navegação: sem
  rolagem nos três idiomas, gratuito e apoiador (sobram 17 px), a faixa das regras numa linha, cartões e rodapés sem
  corte; e a prova de que a medida pega um corte e a rolagem numa janela menor.
- `XamlLoadTests` (2): a janela principal, o menu de perfis e a janelinha carregam e se medem com o tema (sem `Show`).
- As classes que trocam o idioma ou leem textos ficaram na coleção `Loc` (não rodam ao mesmo tempo).

## Pendências e decisões para o Guilherme
- **"Mostrar em" do Radar em inglês e espanhol** e **os casos de perfis do roteiro**: decididos pelo Guilherme em 18/11 e
  feitos no terceiro commit (seção abaixo). O `app-screens.ps1` e o `backup-profiles-updates.ps1` trocaram o marcador
  da tela Overlays (`Profiles.Active`, que saiu) por `Overlays.BackgroundOpacity`.
- O menu do seletor e a janelinha "Editar perfil…" seguem um desenho da implementação (o canvas não os desenha); ordem e
  detalhes em `docs/03` §Estrutura geral.
- O botão "Extras de apoiador" aberto mostra os três extras de hoje; a lista espera a decisão do `docs/00`.
- Nada roda na tela nesta etapa (sem "pode rodar"): falta o teste na tela.
- **Teste instável do `PitWall.Core.Tests`:** numa de 5 rodadas da solução inteira (`dotnet test PitWallHUD.sln`), 1
  teste do Core falhou uma vez ("Com falha: 1, Aprovado: 528"). Não voltou a falhar em 4 rodadas da solução nem em 3
  só do Core. O Core não foi tocado nesta etapa. **O nome não ficou guardado**: a rodada só mostrou o resumo, e não há
  `TestResults` nem `.trx` no worktree nem no `%TEMP%`. Os dois que já falharam de forma intermitente antes, e são os
  suspeitos, são `DeltaNumberTests.Thirty_hz_frames_with_the_same_hundredth_do_not_allocate` (Core, mede alocação) e
  `ActivationPageTests.Other_pcs_are_numbered_from_one_when_this_pc_is_not_in_the_list` (App). Na próxima vez, rodar
  com `--logger trx` para guardar o nome.

## Correções da revisão (segundo commit)
- O clique num item da navegação mostrava a página duas vezes (a ligação do `IsChecked` e o comando): o comando agora só
  age no item que já estava ativo, e só no trilho. O `Select` dos roteiros continua navegando pela ligação.
- Foco de teclado visível no grupo Análise e no subitem, como no item de navegação.
- Sem cores fixas no menu de perfis e na caixa de 16 px: dois tokens novos por tema, `dangerText` e `dangerBg` (escuro
  `#FF9A9A`/`#3A1414`, claro `#B3261E`/`#FBE9E7`), gerados pelo `gen-theme.py`; a borda da caixa usa o `text-faint`.
- O seletor de perfil se apresenta ao leitor de tela como "Perfil: GT3 Sprint" (`Profiles.SelectorName`).
- O menu pega o foco ao abrir, também pelo mouse, e o Esc o fecha; ao fechar com o foco lá dentro, o foco volta para o
  seletor (conferir na tela).
- O teste do menu usa um relógio fixo (o instante em que o perfil foi aberto).
- **NIT 6 da revisão, feito:** o menu lê a lista dos perfis só ao abrir e depois de cada ação dele; com o menu fechado,
  uma mudança de fora (atalho, troca por carro, outra opção) só atualiza o nome do seletor. Teste novo.
- **Pendências registradas, sem correção agora:** o NIT 7 da revisão (o `OverlaysPageLayoutTests` mede com a moldura e as
  fontes desta máquina, Windows 11 a 100 %; noutra máquina ou escala a sobra muda) e o NIT 9 da revisão (detalhe no
  relatório do revisor).

## Decisões do Guilherme de 18/11 ("recomendados"), terceiro commit
- **"Mostrar em" do cartão em frase curta, numa linha nos três idiomas.** Chaves próprias do cartão, `ShowIn.Card.*` e
  `Rad.CardShort.*` (`docs/09`, "Na L.21"): o espanhol usa "qualy", como o "quali" do português, e o modo do Radar vai
  sem o artigo em inglês ("car approaching") e espanhol ("coche acercándose"). A frase longa, com as chaves de antes, fica
  na dica do cartão (`ShowInTip`) e nas telas de configurar. Só os textos não bastavam em espanhol (261 px em 255): o
  cartão passou a 12 px de lado (eram 16), o olho a 14 px e os espaços em volta do rótulo a 6 px (eram 8), e a página a
  20 px de margem lateral (eram 24). Folga da frase do Radar a 1440×810: pt 18 px (eram 2), en 23, es 10.
- O `OverlaysPageLayoutTests` perdeu a exceção `PendingCuts`: exige o "Mostrar em" numa linha, com pelo menos 8 px de
  folga, e a dica preenchida, nos três idiomas, gratuito e apoiador.
- **Os quatro casos de perfis do `tools/qa/backup-profiles-updates.ps1` refeitos para o menu**, sem rodar (sem "pode
  rodar"). O menu é um `Popup` e a janelinha uma `Window`: as duas são janelas de primeiro nível do processo, e a busca
  parte da raiz (`AppWindows`). O seletor se acha pelo nome "Perfil: <nome>" e abre pelo Toggle do UI Automation, com a
  janela principal trazida para a frente antes (o `Popup` fecha quando o app perde o mouse). Saíram o código morto da
  lista antiga (`Profiles.Manage`, a pílula, `EditWithValue`) e a chave `Profiles.Note` da lista de textos do roteiro.
  Nenhum caso toca em "Enviar", "Ativar", "Perdeu" ou "claim" (o roteiro não tem esses botões). A primeira rodada na
  tela confere se o menu abre pelo UI Automation com o app em segundo plano.
- Testes rodados com `--logger trx` (duas rodadas), para guardar o nome de qualquer falha intermitente.

## Roteiro de perfis depois da rodada na tela (quarto commit)
- Na rodada do coordenador no `3f8bd03`, `dry-check`, `app-screens -Case pages` (156 passos), `-Case backup` (27) e
  `-Case updates` (33) passaram; `-Case profiles` falhou nos quatro casos em "o seletor abre o menu". O Guilherme abriu
  o menu à mão e tudo funcionou: a falha era do roteiro.
- Causa, pela leitura: o `Popup` com `StaysOpen=False` pega o mouse ao abrir e fecha na hora com a janela do app em
  segundo plano; o Toggle do UI Automation não ativa a janela, e o `SetFocus` dele roda dentro do app, por trás, e o
  Windows recusa o `SetForegroundWindow`.
- Correção: o roteiro ativa a janela por conta própria (`[Q65Win]::Activate`, com `AttachThreadInput` ligado à janela da
  frente, sem mouse nem teclado), espera o menu nas janelas do processo e tenta até 3 vezes; só depois disso, um clique
  conferido no centro do seletor, com o cursor voltando para onde estava. O passo diz por qual caminho abriu.
- O "Não é possível chamar um método em uma expressão de valor nulo" vinha de procurar um botão no menu que não abriu;
  agora os botões do menu passam por `RequireMenu`/`MenuButton`, e o caso para com "o menu do seletor de perfil não
  abriu (<motivo de cada tentativa>)". Sintaxe conferida pelo `Parser.ParseFile`; o roteiro não foi rodado.
- Segunda rodada (no `a0d2f12`): "tentativa 3: janela do app na frente = True; o menu não apareceu; clique: ok" nos
  quatro casos. Hipótese, pela leitura: o menu abria (o seletor fica marcado, o `IsChecked` liga com o `IsOpen`) e a
  busca não o enxergava, porque só olhava os filhos do desktop do processo; o conteúdo do `Popup` pode estar exposto só
  pela janela dele (pelo HWND) ou na árvore da janela dona. E a ordem antiga piorava: com o menu aberto e não achado, o
  roteiro desmarcava o seletor e, no fim, o clique fechava o menu. Quinto commit: a busca olha os três lugares e diz onde
  achou; com o seletor marcado o roteiro não desmarca nem clica; e cada tentativa que falha grava um diagnóstico
  (`<caso>-menu.log` e uma foto da tela inteira do monitor do app). O roteiro não foi rodado.
- Terceira rodada (no `6e9a8c7`): a hipótese se confirmou, e o menu foi achado pelo HWND (`profiles-supporter` passou
  inteiro). O diagnóstico mostrou duas coisas. (1) Com o campo do Renomear aberto as ações do menu somem, "Novo
  perfil" inclusive, e a busca, que reconhecia o menu por esse botão, não o achava mais: nem o campo (o texto nunca foi
  escrito, o `SetValue` não chegou a ser chamado), nem o Salvar, nem a reabertura ("seletor marcado = True"). (2) A
  janelinha "Editar perfil…" (janela com dono) também não aparece como filho do desktop, como o `Popup`. Sexto commit:
  o menu se reconhece pelo rodapé "N de 5 perfis" / "N perfis · ilimitados" e é procurado primeiro pelo HWND; a
  janelinha também, pelo título do Win32; o texto do Renomear entra pelo `ValuePattern`, conferido lendo de volta, com
  o teclado (`SendKeys`, com a janela na frente) como reserva, e o passo diz o caminho. O "Editar perfil." do log é o
  console sem o "…": o `.resx` é lido em UTF-8 e o texto procurado está certo. O roteiro não foi rodado.
- Quarta rodada (no `835047e`): 69 de 70 passos; Renomear e os nomes repetido e vazio por `ValuePattern`, e os dois
  `car-switch-*` inteiros. A falha: "o menu do seletor de perfil não abriu ()", com o motivo vazio e sem diagnóstico,
  logo depois da foto `confirmar-exclusao`. O log do app não tem a troca de perfil que a exclusão faz: a parada foi no
  próprio "Confirmar exclusão". O menu tinha fechado entre o pedido e a confirmação (a foto não o mostra), o `OpenMenu`
  o tinha achado aberto e não preenchia o motivo, e o `RequireMenu` não o achou mais. Sétimo commit: menu já aberto
  conta como aberto; cada ação procura o botão no menu que acabou de achar e reabre se ele fechou; se a confirmação
  sumiu, o roteiro diz, grava o diagnóstico e pede de novo; todo caminho de falha grava o diagnóstico e para com motivo;
  e as fotos com o menu pegam a união da janela principal e do menu. Por que o menu fecha ali ainda não se sabe; o
  diagnóstico "antes-de-confirmar" deve mostrar na próxima rodada. O roteiro não foi rodado.

## Rodadas do roteiro de perfis na tela (`-Case profiles`, pelo coordenador, com o "pode rodar")
- Rodada 1, no `3f8bd03`: FALHOU (8), "o seletor abre o menu" nos quatro casos. Causa: o `Popup` com `StaysOpen=False`
  fechava na hora com a janela do app em segundo plano, e o `SetFocus` do UI Automation não a trazia para a frente.
- Rodada 2, no `a0d2f12`: FALHOU (6), com a janela na frente e o clique dado. Causa: o menu abria, mas a busca só
  olhava os filhos do desktop, onde o `Popup` não aparece; e o roteiro desmarcava o seletor e clicava, fechando-o.
- Rodada 3, no `6e9a8c7`: FALHOU (15), com o menu achado pelo HWND. Causas: com o campo do Renomear aberto, o "Novo
  perfil" some e o menu deixava de ser reconhecido; e a janelinha "Editar perfil…" (janela com dono) só era procurada
  nos filhos do desktop.
- Rodada 4, no `835047e`: FALHOU (1) em 70 passos, no "Confirmar exclusão", com o motivo vazio. Causa: o menu fechou
  entre o pedido e a confirmação, e esse caminho não preenchia o motivo nem rodava o diagnóstico.
- **Rodada 5, no `a5436a0`: OK, 80 passos.** O menu abriu na tentativa 1, achado pelo HWND; o texto do Renomear entrou
  por `ValuePattern` (sem teclado); o "pedir a exclusão de novo" não aconteceu (o menu ficou aberto até confirmar);
  as fotos com o menu saíram certas, com a janela e o menu juntos.
- Depois da rodada 5, pela revisão (oitavo commit): o teclado só digita com a janela da frente sendo do app (senão, não
  digita e o passo diz "teclado não usado"); o clique de reserva passa pelo `Guard` e só sai se o elemento no ponto for
  o seletor (`AutomationElement.FromPoint`); o menu fechar entre Excluir e Confirmar virou um passo que falha, com o
  diagnóstico, antes de pedir de novo; e o README diz que o roteiro pode usar um clique e o teclado só como reserva, e
  que a foto de diagnóstico pega o monitor inteiro (fica só na pasta local).
