# Redesenho das telas: a especificação (2026-11-18)

Branch `etapa/redesenho-spec`, a partir da `main` em `2e7d38c`. Só documentação; nenhum código C#, XAML ou `.resx` foi
tocado. Aprovado pelo Guilherme em 18/11 ("redesenho em paralelo"), em paralelo com a etapa do hook.

## Fonte
O canvas "PitWall HUD · telas de configurar" (artifact): tela Overlays no lançamento, navegação futura, configurar
Standings, Radar e Mapa, Configurações (Tela dos overlays) e passo 4 da introdução. O `docs/` passa a valer sobre o
mockup antigo (regra 8); os mockups de `design/mockups/` não foram refeitos.

## O que mudou
- `docs/03-telas-app.md`: Estrutura geral (barra superior com o seletor de perfil, navegação de 208 px com o grupo
  Análise, trilho de ícones), §1 Overlays (9 cartões sem rolagem, "Mostrar em" em frase), §2 Configurações (trilho de
  seções com resumo, "Agora" primeiro, miniatura grande), §7 passo 4 (num passo só) e §9 (esqueleto comum dos 9
  overlays, "Quando aparece", Mapa só com a visão escolhida).
- `docs/02-design-system.md`: componentes 7 (selo de apoiador) e 10 a 16 (item de navegação, grupo que recolhe,
  subitem, "em breve", trilho de seções, trilho de ícones, passo numerado e caixa Resultado) e a seção "Tokens e medidas
  do redesenho".
- `docs/09-textos-i18n.md`: seção "Textos novos do redesenho" (pt-BR, en, es) e as chaves antigas marcadas como
  substituídas.
- `docs/decisoes.md` e `docs/roadmap.md` (item "Redesenho das telas do app, implementação", em "Sem versão definida").

## Decisões do Guilherme sobre as dúvidas (2026-11-18, "recomendados"), aplicadas num segundo commit
- **Perfis:** tudo vai para o menu do seletor de perfil: a lista com o "último uso", Novo perfil, Duplicar, Renomear,
  Excluir (com confirmação; o último perfil continua protegido), o contador "N de 5 perfis" no rodapé com a mensagem do
  limite do gratuito e a janelinha "Editar perfil…" (só os carros da troca automática, apoiador; o nome fica com o Renomear). `docs/11` §Perfis
  ajustado (não fala mais em "Gerenciar"). Exportar só o perfil atual segue em Backup.
- **Cor:** sem `#6F7684`; o "em breve" e o "CPU · RAM" usam o `text-muted`. Nenhum token de cor novo.
- **Alvos de clique:** navegação compacta (36 / 30 / 40 px) registrada em `docs/02` como exceção aos 44 px: app de mouse,
  num desktop, e cada item ocupa a largura inteira da navegação.
- **Saiu do menu lateral:** o estado Grátis/Apoiador já está no cartão de status da Ativação; a versão já está no Sobre; as
  taxas de atualização foram acrescentadas em Configurações › Desempenho.
- **`docs/04`:** "Aba" virou "Seção"; o "Aparecer" do Radar passou para "Quando aparece", passo 2; o Mapa mostra só as
  opções da visão escolhida. Regras e números dos overlays não mudaram.
- **Análise no lançamento:** o clique não abre nada; só "em breve", com a dica "Análise (em breve)".
- Textos novos dos perfis entraram no `docs/09` nos três idiomas.

## Correções da revisão (primeira rodada, sem decisão nova do Guilherme)
- `docs/04`: o "Mostrar em" e o atalho saíram da Aparência do Standings, do Relative e do Combustível e foram para a
  seção "Quando aparece"; nova "Seção Destaques e pit" no Standings (os 4 itens que estavam em Classes); "aba" virou
  "seção"; a Distância do Radar fica dentro do cartão marcado e o "Perto de mim" é opção guardada da outra visão.
- `docs/09`: reaproveita as chaves que já existem nos `.resx` (Profiles.*, Cfg.ShowIn, Rad.*, Screen.StatusNoGame) e lista o
  que sai ou muda (Profiles.Manage, Overlays.Features, Nav.Rates, Game.Connected…).
- `docs/03` e `docs/05` §5.23: a miniatura cabe em 410×230 (Configurações) e 230×130 (introdução) mantendo a proporção;
  o passo 3 da introdução sem o nome do jogo; as cinco coisas "a decidir na implementação" ficaram marcadas.
- `docs/02`: só falta o grupo `layout`; as duas barras (app 56 px e overlay 60 px); a Análise desabilitada com a dica
  pelo `ToolTipService.ShowOnDisabled`; "Atalhos globais" é botão, não grupo recolhível.
- `docs/10`: critério "sem rolagem" (tela Overlays a 1440×810 e passo 4 a 1100×720, nos três idiomas).

## Última rodada de decisões do Guilherme (2026-11-18, "recomendados")
- **Alvos de clique:** a exceção dos 44 px do `docs/02` vale também para o "?" de 26 px, o "Restaurar esta seção" de 30,
  o selo de apoiador de 26, o "Configurar →" de 30 e as linhas de opção do Standings de 32 com a caixa de 16. O
  componente 2 do `docs/02` (era 36 px e caixa de 18) passou para as medidas do canvas.
- **Selo com o apoio ativado:** coração cheio laranja e "N extras liberados" ("1 extra liberado"); na tela do overlay, "N
  extras de apoiador liberados". `docs/02`, `docs/03` (§1, §9), `docs/09` (três idiomas); `Overlays.FeaturesUnlocked` não
  serve e fica marcado como "muda".
- **Invenções:** (a) as taxas em Configurações › Desempenho usam o texto do rodapé de hoje (`Nav.Rates`); (b) a caixa
  "Resultado" fica só no Radar; (c) "Editar perfil…" mostra só os carros, o nome fica com o Renomear; (d) o "?" aberto
  destaca a prévia nos 9 overlays, como estava.
- **`docs/00`:** só as linhas das seções ("Grupos recolhíveis"), do selo "N extras" e do "Tudo grátis". A lista de extras
  continua como estava, esperando outra decisão.
- **Canvas no repositório:** os 7 `.dc.html` e o `canvas.json` estão em `design/mockups/redesenho-2026-11-18/` (sem a
  pasta `build/`), citados em `docs/03` e em `design/README.md`; se divergirem, vale `docs/`. O
  `Intro-Passo4.dc.html` tem "iRacing" num texto de interface (a frase "Com o iRacing fechado…"); não mexi no mockup e a
  especificação diz "o jogo" (regra 2).

## O que continua aberto
- **Tokens:** só as medidas de layout (grupo `layout` em `design/tokens.json`: larguras da navegação e dos trilhos,
  alturas da barra e dos itens, opacidade do item apagado).
- **`docs/00`:** só a lista de extras (três no `docs/00`, um no canvas) espera decisão.
- O canvas escreve "iRacing" no texto do passo 4 (regra 2); a especificação diz "o jogo".
- O canvas só desenha 3 dos 9 overlays; as seções dos outros seis seguem a regra de `docs/03` §9.
- **Cópia do contrato:** `docs/13` não mudou; nada a levar para `simracing-tools-web`.
