# L.24 Redesenho, o que ficou de fora das telas de configurar (2026-11-21)

Branch `etapa/l24-redesenho-config-resto`, a partir da `main` em `7d7ed04` (com a L.21, a L.22 e a L.23). Aprovado pelo
Guilherme em 21/11 ("pode começar"). Caminho completo (revisor, testador, teste na tela). Especificação: `docs/03` §9 (as
linhas 131, 132, 138, 153 e 159 e "Como ficou na L.22"), `docs/02` (componentes 2, 9 e 16), `docs/04` §1 (formatos por
item), `docs/09` e o canvas em `design/mockups/redesenho-2026-11-18/` (`Config-Standings`, `Config-Radar`, `Config-Mapa`).
Nada rodou na tela (sem "pode rodar").

## O que mudou
- **"alterada" em cada linha** (`ChangedMark`, `PitWall.UI`: 11 px, 600, `acc-hi`, texto `Cfg.Changed`): toda linha diferente
  do padrão do pacote do perfil (sem pacote, de fábrica) o mostra, nos 9. A decisão de qual linha está alterada fica em
  `PitWall.Settings` (`OptionChanges.Summary`, `OptionChanges.ChangedLines`, `OptionChanges.Lines`), sem WPF. A tela só
  liga a marca: as linhas de lista (`OptionEntry`, `SwitchEntry`, `PillRow`) dizem a chave da linha (`IChangeLine`; nos itens
  e colunas, achada pelo próprio registro, `LineKeys.Of`), e o XAML das outras lê `Changes[standings.mode]`.
  - **A conta passou a ser por linha** (`OptionSections.SameLine`), para a soma das marcas de uma seção bater com o "N
    alteradas": uma coluna e o formato dela, o Aparecer e a Distância do Radar, a rotação do Mapa e a rotação por pista são
    uma linha cada. O "N alteradas" só muda quando as duas partes de uma linha mudam juntas (eram 2, agora 1).
  - **Mapa:** em Próximas curvas, como na L.22 (o "Destacar você" e o "Perto de mim" contam e voltam na Visão e levam o
    "alterada" dentro da nota das guardadas, "Destacar você (desligado, alterada)", pelo trecho no acento do `Emphasis`, `^^`).
    Na Pista inteira, os dois contam em Carros e marcas, onde está a linha (`OptionSections.For(id, profile)`); com as
    mesmas opções, o total só muda pela própria Visão. A visão alterada leva a marca no cartão escolhido.
  - O Top por classe (`standings.classTop`) foi para `NotOnScreen`: não tem opção na tela.
- **Botão de formato na linha** (`FormatPicker`, componente 2): 26 px, o formato escolhido e o chevron, antes do "?"; abre
  uma lista (`MenuChoice`) e escolher grava e fecha. Sempre visível, só troca com o item ligado. O **Nome** virou uma linha
  no Standings e no Relative (caixa marcada e apagada, como no canvas), no lugar da linha "Nome do piloto" com pílulas. O
  rótulo das linhas (`OptionItem`) quebra quando a marca e o botão tiram o espaço. O perfil e o que cada formato faz não
  mudaram. A seção Colunas do Standings caiu de 1675–1715 px para 1306–1346 px (sem as pílulas embaixo).
- **Seletor de Sessão** nos 9 (`PreviewSessions`; "Prévia · Sessão [Treino · Quali · Corrida] · Cena […]"): a cena da
  prévia passa para a sessão escolhida (`SampleRace.InSession`), e o overlay de verdade mostra o que muda (Standings e
  Relative: as colunas só de corrida e a Melhor, pelo `TableSessionRules`; Combustível: a conta de treino; Sessão e clima: o
  tipo). Numa sessão desmarcada no "Quando aparece", o desenho fica a 35 % com "Não aparece em treino: Treino não está
  marcado em Quando aparece.". Abre na Corrida (sem ela marcada, a Quali, depois o Treino).
- **Sequência do Radar** embaixo da prévia: a decisão é do Core (`RadarAppearCheck`, a mesma regra do
  `VisibilityRules.ShouldShow`, com a distância de entrada) e a frase, do `RadarSequence` (App, com o `.resx`): "Corrida está
  marcada → Carro a 11 m, dentro dos 15 m → O Radar aparece". Refeita ao trocar a sessão, a cena ou uma opção, sem timer nem
  animação. Quando não aparece, o radar fica apagado.
- **"Caber · N%" / "Tamanho real"** no Standings: a porcentagem é a do Core (`PreviewFit`: a menor entre a largura e a
  altura, nunca acima de 1, para baixo), medida pela página no `SizeChanged` da área e do overlay. "Tamanho real" deixa a
  prévia rolar.
- **Textos:** 39 chaves novas e 1 que saiu (`docs/09`, "Na L.24"); os três `.resx` com 1.657 chaves.
- **Desempenho:** nada no loop de 60 Hz nem nos overlays em jogo; nenhum timer novo. As contas do "alterada" rodam a cada
  mudança do perfil com a tela aberta (um JSON do perfil e um da referência, como o "N alteradas" da L.22, agora numa
  chamada só), e a chave de cada linha é achada uma vez, ao montar a tela.

## Decisões da implementação (confirmadas pelo Guilherme em 21/11, com a 2b; `docs/03` §9, "Como ficou na L.24")
Como foram propostas; a 2 virou a 2b (veja "Confirmação", no fim).
1. **A conta por linha** (acima). Recomendo manter: é o que faz a soma das marcas bater com o "N alteradas" sem esconder
   nenhuma mudança, e o "N" da barra fica mais perto do que a pessoa vê (uma coluna com o formato trocado e desligada é uma
   linha mexida).
2. **Mapa na Pista inteira:** o "Destacar você" e o "Mostrar" contam em Carros e marcas. Na regra da L.22 eles contavam na
   Visão "mesmo com a linha em Carros e marcas"; com o "alterada" por linha, a linha mostraria a marca numa seção que não a
   conta (as três exigências do critério não cabiam juntas). Efeito colateral: na Pista inteira, "Restaurar esta seção" da
   Visão não volta esses dois; se a visão voltar a Próximas curvas, eles aparecem como guardados alterados na Visão, e outro
   "Restaurar" os volta. Recomendo manter.
3. **Top por classe** em `NotOnScreen` (a regra do `docs/03`: o que não tem opção na tela não conta). Recomendo manter.
4. **Onde fica o "alterada"** fora das linhas de caixa (ao lado do rótulo, do título do passo, do "Restaurar ordem padrão" ou
   da nota de cima; no cartão da visão; dentro da nota das guardadas). Recomendo manter.
5. **Seletor de Sessão nos 9**, inclusive onde a sessão só muda o "Quando aparece" (Inputs, Delta, Radar, Mapa, Setores): ele
   é igual nos 9 e diz se o overlay apareceria. Recomendo manter; a alternativa é tirá-lo desses cinco.
6. **Sequência do Radar:** sem o passo 2 com a sessão desmarcada; a distância da cena (11 m na "Chegando", o canvas desenhou
   9 m); o radar apagado quando não aparece. Recomendo manter.
7. **"Caber · N%"** só no Standings, para baixo, com a escala do overlay dentro do tamanho real; o tamanho escolhido no
   acento (o canvas usa `nav-active`). Recomendo manter.
8. **Botão de formato** sempre visível e apagado com o item desligado (antes as pílulas sumiam); o **Nome** como linha no
   Standings e no Relative. Recomendo manter.
9. **Barra da prévia:** a Cena desce para a segunda linha quando não cabe (a 1440×810: Combustível nos três idiomas, Radar em
   inglês e espanhol, Mapa e Setores em espanhol). Recomendo manter; a alternativa é encurtar os nomes das cenas.

## Testes novos
- `PitWall.Core.Tests` · `RadarAppearCheckTests` (9): o exemplo do `docs/03` (9 m dentro dos 15 m), a distância de cada
  escolha com a borda (2, 3 e 5 carros = 10, 15 e 25 m, do `docs/05` §5.16), a sessão desmarcada, o gatilho de cada modo e a
  mesma decisão do `VisibilityRules.ShouldShow` em 6 cenas × 3 marcações × 3 modos × 3 distâncias. `PreviewFitTests` (8): o
  exemplo do canvas (656 px para 800 = 82 %), o lado que manda, o arredondamento para baixo e sem medida ainda.
- `PitWall.Settings.Tests` · `OptionChangesTests` (+24): a coluna e o formato numa linha, a rotação numa linha, a Pista
  inteira (contas e "Restaurar"), o Top por classe, cada linha numa seção só e contando uma vez (os 9, Essencial e Completo,
  e o Mapa na Pista inteira) e as linhas juntas na mesma seção. `ProfileMutations` (ajudante, ligado também no
  `PitWall.App.Tests`): muda uma linha pelo JSON, sem lista de valores à mão. Mudou: o "Quando aparece" do Radar com as
  sessões, o Aparecer e a Distância conta 2 (eram 3).
- `PitWall.App.Tests` · `ConfigChangedMarksTests` (20): na tela de verdade, sem janela, cada linha de cada seção dos 9 muda
  sozinha e a seção mostra exatamente uma marca a mais, e a soma das marcas é o "N alteradas" (Essencial, Completo e o Mapa
  na Pista inteira); a prova de que uma marca esquecida é achada. `ConfigPreviewTests` (19): a Sessão nos 9 (abre na Corrida,
  troca a cena), as colunas de corrida em treino, o desenho apagado e a frase, a sequência do Radar nos casos e nos três
  idiomas, o "Caber · 82%", o botão de formato (o formato, o nome para o leitor de tela, escolher grava e fecha, o idioma), o
  Nome nas duas tabelas e o formato sozinho marcando a linha. `ConfigPageLayoutTests` (+28): os 9 nos três idiomas com
  todas as linhas alteradas, a barra da prévia e a sequência do Radar em todas as medidas, a porcentagem do "Caber" igual à
  conta das medidas e a prova de que a barra quebrada é achada. `ConfigPagesTests`: a nota das guardadas com o "alterada".

## Números (medida sem janela, a 1440×810)
- Barra da prévia: 700 px. Standings: "Prévia" e a Sessão em 489 a 530 px, e o tamanho em 158 a 199 px, numa linha. Os
  outros sem Cena (Relative) e os com Cena que cabe (Inputs, Delta, Sessão; Radar em português; Mapa e Setores em português e
  inglês): numa linha; os outros, a Cena na segunda.
- "Caber" no Standings do Completo: 67 % (área 652×485 a 652×501, overlay 968×445). Com as linhas alteradas (menos colunas),
  100 %.
- Sequência do Radar: numa linha, de 437 px ("Race is checked → Show: always → The Radar shows") a 605 px ("Clasificación está
  marcada → Coche a 11 m, dentro de los 15 m → El Radar aparece") em ~650.
- Seção mais alta com todas as linhas alteradas: Standings, Colunas, 1094 a 1138 px (sem mudança, 1306 a 1346); Relative,
  Informações, 957; Radar, Quando aparece, 551 a 560; Combustível, Estratégia, 520 a 534. A barra do overlay, de 737 a
  1012 px em 1328.
- O que não deu para medir sem janela: a lista dos formatos (Popup, fora da árvore medida), o desenho de verdade (as cores,
  o apagado de 35 %), a escala do Windows acima de 100 %, o foco de teclado e o leitor de tela.

## Roteiro
- `tools/qa/app-screens.ps1 -Case pages`: em cada "Configurar →", confere "Sessão" com Treino · Quali · Corrida na barra da
  prévia; no Standings, "Tamanho real"; no Radar, que a sequência termina em "O Radar aparece" ou "O Radar não aparece".
  Só lê a tela (nenhum clique novo); nenhum passo novo toca em "Enviar", "Ativar", "Perdeu" ou "claim". BOM mantido; não
  rodou.

## Pendências e fora do escopo
- O teste na tela (roteiro no relatório ao Orquestrador).
- O selo "só em corrida" nas linhas (`docs/03` §9, "Seção aberta"): não estava na lista da L.24; com o seletor de Sessão ele
  ajudaria a ler a prévia em treino. Proposta para depois.

## Revisão 1 (aprovada, com 6 NITs corrigidos no segundo commit, depois do merge da `main` em `dbc266d`)
- As 9 decisões continuam esperando o Guilherme. Correções: a frase da L.22 no `docs/03` §9 (em Próximas curvas a Visão
  conta e volta…), o "total só muda pela própria Visão" no lugar de "o mesmo nas duas visões" (que não valia para a
  `map.view`), a rotação guardada só em outra pista ("Rotação (0°, outras pistas com rotação própria, alterada)", e a frase
  no fim da descrição da Rotação; 2 chaves novas; teste `A_rotation_saved_only_for_another_track_says_so_next_to_the_mark`),
  as guardas da cobertura, das opções divididas e das linhas juntas também na Pista inteira, e os comentários da sessão
  inicial e dos 11 m.

## Confirmação (terceiro commit)
- O Guilherme confirmou as 9 decisões em 21/11 ("recomendados"), com a 2 na forma **2b**: na Pista inteira, o "Restaurar
  esta seção" da Visão também volta o "Destacar você" e o "Perto de mim" (só esse valor; o "Minha classe" fica), para a
  Visão ficar zerada também depois que a visão volta para Próximas curvas. Some o efeito colateral da decisão 2. A conta não
  mudou: na Pista inteira os dois contam e levam a marca em Carros e marcas, e o "Restaurar" de Carros e marcas continua
  voltando os dois.
- Como ficou: `OptionSection.AlsoRestores` (o que o "Restaurar" volta sem contar na seção), só na Visão do Mapa da Pista
  inteira, com `map.items.highlightMe` e `map.filter@Near`. Nenhuma guarda de `OptionSections`/`OptionChanges` contradiz:
  as linhas e as contas não mudam, e o "Restaurar" sem mudança continua devolvendo o mesmo JSON.
- Testes: `Restoring_the_view_on_the_whole_track_leaves_the_view_at_zero` (o cenário do revisor: a Visão a 0 em Próximas
  curvas, os dois no padrão, o "Minha classe" fica e Carros e marcas como antes) e
  `What_a_section_also_restores_is_counted_in_another_section` (guarda: o que se volta sem contar conta em outra seção), no
  `PitWall.Settings.Tests`; `Restoring_the_map_view_on_the_whole_track_clears_the_view_and_the_marks_still_add_up` no
  `PitWall.App.Tests`, que aperta o "Restaurar" da tela e confere as marcas de cada seção antes e depois.

## Revisão 2 (aprovada, com 1 DEVE corrigido no quarto commit)
- A rotação fora da tela (`MapConfigViewModel.RotationOutside`, que devolve um `RotationContext`) separa os casos: outra pista
  com rotação própria ("outras pistas com rotação própria"); a pista aberta com a própria e a geral outra, diferente de 0 ("a
  geral é 90°"); só a pista aberta com a própria, em 0° ("própria desta pista", senão o 0° ficaria com o "alterada" sem
  motivo); e, sem rotação própria na pista aberta nem em outra, nada a mais (antes, a geral diferente de 0 com uma pista aberta
  sem a própria dizia "outras pistas" à toa). Juntos: "Rotação (180°, outras pistas com rotação própria, a geral é 90°,
  alterada)". O mesmo vale para as frases no fim da descrição da Rotação. 4 chaves novas, e a `Map.Stored.RotationOthers`
  perdeu o "{0}, ". Testes: os casos no `A_rotation_saved_only_for_another_track_says_so_next_to_the_mark` e uma varredura
  das combinações (`The_rotation_never_shows_the_default_with_the_mark_and_no_reason`).

## Revisão 3 (aprovada; o testador passou sem a tela no `50d195b`; 2 NITs no quinto commit)
- "A geral é N°" só aparece quando a geral é diferente da própria da pista aberta (com as duas em 90° não diz nada), com o
  caso no teste e na varredura (que também confere que o 0° com "alterada" segue sempre com o porquê); no `docs/09`, a frase
  dos motivos juntos saiu do meio da tabela e foi para depois dela.
