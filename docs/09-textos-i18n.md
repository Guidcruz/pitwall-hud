# 09 · Textos e idiomas

- Idiomas: **pt-BR** (base), **en**, **es**.
- Automático: idioma da interface do Windows (`CultureInfo.CurrentUICulture`): `pt*` → pt-BR, `es*` → es, qualquer outro → en. Troca manual em Configurações › Idioma e região e na introdução.
- Todas as strings em `.resx` com chaves estáveis. Números e datas formatados pela cultura escolhida (vírgula decimal em pt/es: "2,84 L/v").
- Tom: direto, amigável, sem jargão de vendas. Falar "apoiar o projeto", nunca "desbloquear"/"pro".

## Chaves principais (pt / en / es)
| Chave | pt-BR | en | es |
|---|---|---|---|
| Nav.Overlays | Overlays | Overlays | Overlays |
| Nav.Settings | Configurações | Settings | Configuración |
| Nav.Backup | Backup | Backup | Backup |
| Nav.Help | Ajuda | Help | Ayuda |
| Nav.About | Sobre | About | Acerca de |
| Nav.Group.Setup (sai no redesenho de 2026-11-18) | Configurar | Setup | Configurar |
| Nav.Group.Data (sai no redesenho) | Conta e dados | Account & data | Cuenta y datos |
| Head.EditMode | Modo edição | Edit mode | Modo edición |
| Common.OpenAll | Abrir tudo | Expand all | Abrir todo |
| Common.CloseAll | Fechar tudo | Collapse all | Cerrar todo |
| Cfg.Restore | Restaurar padrão | Restore defaults | Restablecer |
| Badge.Soon | Em breve | Soon | Pronto |
| Badge.Active | Ativo | Active | Activo |
| Cfg.OpacityGeneral + Cfg.OpacityGeneralSuffix | Opacidade do fundo: … (geral) | Background opacity: … (general) | Opacidad del fondo: … (general) |
| Cfg.OwnOpacity | Ajustar só neste overlay | Adjust this overlay only | Ajustar solo este overlay |
| Cfg.UseGeneral | Voltar a usar a geral | Use the general one | Volver a la general |
| Fuel.Title | COMBUSTÍVEL | FUEL | COMBUSTIBLE |
| Fuel.NextPit | Próximo pit | Next stop | Próxima parada |
| Fuel.ToFlag | Até a bandeirada | To the flag | Hasta la bandera |
| Fuel.Add | Abastecer {0} | Add {0} | Cargar {0} |
| Fuel.FillUp | Encher o tanque (+{0}) | Fill up (+{0}) | Llenar el tanque (+{0}) |
| Fuel.NoStop | Sem parada necessária | No stop needed | No hace falta parar |
| Fuel.CanSave | Dá para chegar poupando | You can make it by saving | Puedes llegar ahorrando |
| Fuel.BoxNowLaps | ENTRE NO BOX NESTA VOLTA · {0} voltas no tanque | BOX THIS LAP · {0} laps in the tank | ENTRA A BOXES ESTA VUELTA · {0} vueltas en el tanque |
| Fuel.Window | Janela: voltas {0}–{1} | Window: laps {0}–{1} | Ventana: vueltas {0}–{1} |
| Fuel.Spare | Sobra ~{0} na bandeirada ({1} voltas de folga) | ~{0} left at the flag ({1} laps spare) | Sobran ~{0} en la bandera ({1} vueltas de margen) |
| Fuel.Cfg.MandatoryShort | parada obrigatória | mandatory stop | parada obligatoria |
| Std.YouAfterPit (futuro: Etapa 5.4, ainda sem chave no `.resx`) | VOCÊ APÓS O PIT | YOU AFTER THE STOP | TÚ TRAS LA PARADA |
| Rel.FasterClass | {0} #{1} chegando · {2}s atrás · ganhando {3}s/volta | {0} #{1} approaching · {2}s behind · gaining {3}s/lap | {0} #{1} llegando · {2}s detrás · ganando {3}s/vuelta |
| Radar.Left | CARRO À ESQUERDA | CAR LEFT | COCHE A LA IZQUIERDA |
| Radar.Both | CARROS DOS DOIS LADOS | CARS BOTH SIDES | COCHES A AMBOS LADOS |
| Onb.WelcomeTitle | Seus dados de corrida, na tela, do seu jeito. | Your race data, on screen, your way. | Tus datos de carrera, en pantalla, a tu manera. |
| Onb.DoneTitleName | Bora pra pista, {0}! | Let's race, {0}! | ¡A la pista, {0}! |

## Textos novos do redesenho das telas (2026-11-18)
Só a especificação: os `.resx` ficam para a implementação. Primeiro o que **já existe** em `src/PitWall.UI/Localization/Strings*.resx` e é reaproveitado (não recriar); depois o que é **novo**; por fim o que **sai** ou **muda**. Os textos vêm do canvas "PitWall HUD · telas de configurar".

### Reaproveitadas dos `.resx` (nome da chave, texto atual)
| Chave | pt-BR | en | es | Uso no redesenho |
|---|---|---|---|---|
| Profiles.New | + Novo perfil | + New profile | + Nuevo perfil | item do menu do seletor (**muda:** sem o "+") |
| Profiles.Duplicate / Rename / Delete | Duplicar / Renomear / Excluir | Duplicate / Rename / Delete | Duplicar / Renombrar / Eliminar | itens do menu |
| Profiles.ConfirmDelete | Confirmar exclusão | Confirm delete | Confirmar | confirmação de Excluir |
| Profiles.Count | Perfis: {0} | Profiles: {0} | Perfiles: {0} | rodapé do menu (sem limite) |
| Profiles.UsedToday / UsedYesterday / UsedDaysAgo / UsedWeeksAgo / NeverUsed | usado hoje / ontem / há {0} dias / há {0} semanas · nunca usado | used today / yesterday / {0} days ago / {0} weeks ago · never used | usado hoy / ayer / hace {0} días / hace {0} semanas · nunca usado | o "último uso" de cada perfil na lista |
| Profiles.LastProfile | É preciso ter pelo menos um perfil. | You need at least one profile. | Hace falta al menos un perfil. | Excluir o último perfil |
| Cfg.ShowIn | Mostrar em | Show in | Mostrar en | título do passo 1 e rótulo do cartão (no lugar de `Overlays.ShowInLabel`) |
| Cfg.ShowIn.Desc | Em quais sessões o overlay aparece, com as regras automáticas valendo (fora do carro, replay). O warmup conta como treino; … | Which sessions the overlay shows in, with the automatic rules still applying…; Warmup counts as practice… | En qué sesiones aparece el overlay…; El calentamiento cuenta como práctica… | o "?" do passo 1 (no lugar de `When.Step1Note`) |
| Rad.Cfg.Appear | Aparecer | **Show** | Aparecer | título do passo 2 (en é "Show", como no `.resx`) |
| Rad.Cfg.Appear.Always / CarsNearby / CarsApproaching | Sempre / Com carro ao lado / Com carro chegando | Always / With a car alongside / With a car approaching | Siempre / Con un coche al lado / Con un coche acercándose | os três cartões do passo 2 |
| Rad.Card.CarsApproaching / CarsNearby | com carro chegando / com carro ao lado | with a car approaching / with a car alongside | con un coche acercándose / con un coche al lado | o modo do Radar no cartão da tela Overlays, depois de " · " (no lugar de `Overlays.ShowInRadar`) |
| Cfg.Hotkey | Atalho | **Hotkey** | Atajo | rótulo do atalho (en é "Hotkey", não "Shortcut") |
| Cfg.Restore | Restaurar padrão | Restore defaults | Restablecer | botão "Restaurar padrão ▾" |
| Screen.StatusNoGame | Com o jogo fechado, os overlays nascem na tela principal (Tela {0}). Se o jogo abrir em outra tela, o app pergunta uma vez se você quer trazê-los para lá. | With the game closed, the overlays start on the main screen (Screen {0}). If the game opens on another screen, the app asks once whether to bring them there. | Con el juego cerrado, los overlays nacen en la pantalla principal (Pantalla {0}). Si el juego se abre en otra pantalla, la app pregunta una vez si quieres llevarlos allí. | a frase do passo 4 (no lugar de `Onb.ScreenClosed`) |
| Nav.Usage | CPU {0}% · RAM {1} MB | CPU {0}% · RAM {1} MB | CPU {0}% · RAM {1} MB | a linha do menu lateral |
| Onb.GameFound / GameNotFound | Instalado · conecta quando você abrir o jogo / Não encontrado neste PC · … | Installed · connects when you open the game / … | Instalado · se conecta al abrir el juego / … | o cartão do passo 3 |

### Novas (propostas)
| Chave | pt-BR | en | es |
|---|---|---|---|
| Nav.Analysis | Análise | Analysis | Análisis |
| Nav.AnalysisSoonTip (dica do ícone apagado, no trilho, e do item recolhido) | Análise (em breve) | Analysis (coming soon) | Análisis (próximamente) |
| Nav.Soon (texto simples ao lado de um item ou do grupo) | em breve | soon | pronto |
| Profiles.Selector (rótulo do seletor, barra superior) | Perfil | Profile | Perfil |
| Profiles.Edit | Editar perfil… | Edit profile… | Editar perfil… |
| Profiles.AutoCars (janelinha "Editar perfil…", só os carros) | Carros da troca automática | Cars for automatic switching | Coches del cambio automático |
| Overlays.BackgroundOpacity | Opacidade do fundo | Background opacity | Opacidad del fondo |
| Overlays.SameForAll | Mesma em todos | Same for all | La misma en todos |
| Cfg.Sections (rótulo do trilho) | Seções | Sections | Secciones |
| Cfg.RestoreSection | Restaurar esta seção | Restore this section | Restablecer esta sección |
| Cfg.Changed (entrou na L.24) | alterada | changed | modificada |
| Cfg.ChangedCount | {0} alteradas | {0} changed | {0} modificadas |
| Cfg.LiveNote | As mudanças valem na hora, também no overlay sobre o jogo. | Changes apply right away, on the overlay over the game too. | Los cambios se aplican al instante, también en el overlay sobre el juego. |
| When.Title | Quando aparece | When it shows | Cuándo aparece |
| When.Result (só no Radar) | Resultado | Result | Resultado |
| When.ResultRadar | O Radar aparece em {0}, quando um carro chega a {1} carros de distância ou fica ao seu lado. | The Radar shows in {0}, when a car gets within {1} cars or is alongside you. | El Radar aparece en {0}, cuando un coche llega a {1} coches de distancia o está a tu lado. |
| When.Step1Suffix (depois de `Cfg.ShowIn`, com " · ") | em quais sessões | which sessions | en qué sesiones |
| When.Step2Suffix (depois de `Rad.Cfg.Appear`) | dentro dessas sessões | within those sessions | dentro de esas sesiones |
| When.WarmupNote (linha curta embaixo das três caixas) | O warmup conta como treino. | Warmup counts as practice. | El calentamiento cuenta como práctica. |
| When.AutoRules | Por cima disso valem as regras automáticas: esconder fora do carro e durante replay. | The automatic rules still apply on top: hide when out of the car and during replays. | Por encima valen las reglas automáticas: ocultar fuera del coche y durante el replay. |
| When.SeeRules | Ver regras | See rules | Ver reglas |
| When.HotkeyToggle | Atalho para ligar e desligar | Hotkey to turn on and off | Atajo para activar y desactivar |
| Map.StoredFor | Guardadas para {0}: {1}. Voltam quando você trocar de visão. | Kept for {0}: {1}. They come back when you switch views. | Guardadas para {0}: {1}. Vuelven cuando cambies de vista. |
| Overlays.ShortcutsSummary | {0} atalhos · todos no padrão | {0} hotkeys · all default | {0} atajos · todos por defecto |
| Analysis.LocalOnly (faixa das telas de análise, futuras) | Gravado só neste PC. Nada é enviado para a internet. | Stored on this PC only. Nothing is sent to the internet. | Guardado solo en este PC. No se envía nada a internet. |
| Onb.ScreenQuestion (título do painel do passo 4) | Em qual tela os overlays nascem? | Which screen do the overlays start on? | ¿En qué pantalla nacen los overlays? |
| Onb.GameCardTitle (passo 3, no lugar do nome do jogo; regra 2) | Seu jogo | Your game | Tu juego |

### Saem ou mudam
| Chave | O que acontece |
|---|---|
| Profiles.Manage ("Gerenciar") | **sai**: a página/lista de gerenciar some; tudo vai para o menu do seletor |
| Overlays.Opacity, Overlays.SameOpacity, Overlays.OpacityUniform ("Opacidade do fundo (todos os overlays)", "Mesma opacidade em todos", "Todos os overlays usam {0}% de opacidade…") | **saem**: dão lugar a `Overlays.BackgroundOpacity` ("Opacidade do fundo") e `Overlays.SameForAll` ("Mesma em todos"); a frase longa saiu da tela |
| Overlays.GeneralLook ("Aparência geral") | **sai**: virou a caixa compacta `Overlays.BackgroundOpacity` + `Overlays.SameForAll` |
| Onb.ScreenBody | **muda**: dividida em `Onb.ScreenQuestion` + `Screen.StatusNoGame` + "Dá para mudar depois em Configurações › Tela dos overlays." |
| Nav.Rates ("Atualização: {0} Hz (inputs) / {1} Hz (tabelas)") | **muda de lugar**: sai do menu lateral e vai para Configurações › Desempenho |
| Game.Connected ("{0} · conectado · {1} Hz") | **muda**: vira "Jogo conectado · {0} Hz" / "Game connected · {0} Hz" / "Juego conectado · {0} Hz", nos três idiomas (sem o nome do jogo, regra 2) |
| Common.OpenAll / Common.CloseAll | **saem** das telas de configurar e das Configurações; ficam só se a Ajuda ainda usar |
| Nav.Group.Setup / Data / Support | **saem** (já marcadas acima) |
| Chaves da tela de licença, dos selos e do limite de perfis (`Nav.Activation`, `Head.Free`, `Act.*`, `Activation.*`, `Profiles.Limit`, os selos e os "N extras") | **saíram no GR-020.1 e no GR-020.2** (tudo é grátis, sem licença); as mensagens do app que sobraram estão nos `.resx` |
| Overlays.ShowInLabel, Overlays.ShowInRadar, When.Step1Note, Onb.ScreenClosed, Profile.* da primeira versão | **não existem**: valem as chaves reaproveitadas da primeira tabela |

Os nomes de sessão ("treino, quali e corrida") vêm das chaves que já existem para o "Mostrar em". A caixa Resultado existe só no Radar (como no canvas); as variantes da frase para "Sempre" e "Com carro ao lado" não estão no canvas e ficam para a implementação, no mesmo molde.

### Na L.21 (moldura, 2026-11-18)
- **Entraram nos `.resx`**, nos três idiomas e com os textos das tabelas acima: `Nav.Analysis`, `Nav.AnalysisSoonTip`, `Nav.Soon`, `Profiles.Selector`, `Profiles.Edit`, `Profiles.AutoCars`, `Overlays.BackgroundOpacity`, `Overlays.SameForAll` e `Overlays.ShortcutsSummary`. As outras novas (`Cfg.Sections`, `When.*`, `Map.StoredFor`, `Analysis.LocalOnly`, `Onb.*`…) entram com as telas delas (L.22 e L.23).
- **Três novas que as tabelas não tinham** (propostas da implementação): `Profiles.SelectorName` ("Perfil: {0}" / "Profile: {0}" / "Perfil: {0}"), o nome do seletor de perfil para o leitor de tela; `Overlays.ShortcutsSummaryChanged` ("{0} atalhos · {1} fora do padrão" / "{0} hotkeys · {1} changed" / "{0} atajos · {1} fuera de lo predeterminado"), o resumo do botão "Atalhos globais" quando algum atalho foi regravado; e `Overlays.PackName` ("pacote {0}" / "{0} pack" / "paquete {0}"), o fim da linha "5 de 9 ligados no perfil GT3 Sprint · pacote Essencial".
- **Mudaram de texto** (mesma chave): `Game.Connected` e `Game.Replay` sem o nome do jogo ("Jogo conectado · {0} Hz", "Gravação · {0} Hz"; regra 2); `Profiles.New` sem o "+"; `Overlays.ActiveCount` ("{0} de {1} ligados no perfil {2}"); `Profiles.Note` só com a troca automática por carro (é a nota da janelinha "Editar perfil…"); `Ovl.Desc.*`, a frase curta de cada cartão como no canvas ("Classificação geral ou por classe", "Quem está perto de você na pista"…); `Rules.Desc` ("Valem para todos os overlays") e `Rule.vr` ("Layout de VR com o headset ativo"), como no canvas e no `docs/03` §1.
- **Saíram** (sem uso): `Nav.Group.Setup/Data/Support`, `Badge.Free`, `Badge.Free100`, `Profiles.Manage`, `Profiles.Active`, `Profiles.Meta`, `Profiles.ActiveSuffix`, `Overlays.GeneralLook`, `Overlays.SameOpacity`, `Overlays.Opacity`, `Overlays.OpacityUniform` e `Overlays.Off`. `Overlays.OpacityEach` ficou como a dica das pílulas apagadas; `Nav.Rates` foi para Configurações › Desempenho; `Common.OpenAll`/`CloseAll` continuam nas telas de configurar até a L.22.
- **Frase curta do cartão (decisão do Guilherme de 2026-11-18, "recomendados"):** com os textos longos, a frase do Radar no cartão não cabia numa linha em inglês e espanhol (302 px em 272 e 344 em 255). O cartão da tela Overlays passou a ter chaves próprias, curtas, como o "quali" do português; a frase longa (`ShowIn.Sum.*` e `Rad.Card.*`, que não mudaram) fica na dica do cartão e no resumo das telas de configurar. Chaves novas:

  | Chave | pt-BR | en | es |
  |---|---|---|---|
  | ShowIn.Card.All | Treino, quali e corrida | Practice, qualifying and race | Práctica, qualy y carrera |
  | ShowIn.Card.PracticeQualify | Treino e quali | Practice and qualifying | Práctica y qualy |
  | ShowIn.Card.PracticeRace | Treino e corrida | Practice and race | Práctica y carrera |
  | ShowIn.Card.QualifyRace | Quali e corrida | Qualifying and race | Qualy y carrera |
  | ShowIn.Card.Practice / Qualify / Race | Só em treino / Só em quali / Só em corrida | Practice only / Qualifying only / Race only | Solo en práctica / Solo en qualy / Solo en carrera |
  | ShowIn.Card.None | Em nenhuma sessão | In no session | En ninguna sesión |
  | Rad.CardShort.CarsApproaching | com carro chegando | car approaching | coche acercándose |
  | Rad.CardShort.CarsNearby | com carro ao lado | car alongside | coche al lado |

  Em português e inglês a sessão continua igual; só o espanhol usa "qualy", e o modo do Radar em inglês e espanhol vai sem o artigo. Com o cartão de 12 px de lado e 6 px em volta do rótulo "Mostrar em", a frase do Radar sobra 18 px em pt, 23 em en e 10 em es a 1440×810; o `OverlaysPageLayoutTests` exige uma linha com pelo menos 8 px de folga nos três idiomas.

### Na L.22 (telas de configurar, 2026-11-18)
- **Em números:** 66 chaves novas e 47 que saíram, nos três idiomas (os três `.resx` com as mesmas chaves).
- **Entraram nos `.resx`**, com os textos das tabelas acima: `Cfg.Sections`, `Cfg.RestoreSection`, `Cfg.ChangedCount`, `Cfg.LiveNote`, `When.Title`, `When.Result`, `When.Step1Suffix`, `When.Step2Suffix`, `When.WarmupNote`, `When.AutoRules`, `When.SeeRules` e `When.HotkeyToggle`.
- **Negrito no `.resx`:** o trecho entre `**` sai em negrito (600) na tela (`Emphasis`, em `PitWall.UI`). Cada idioma põe o destaque onde a frase pede.
- **`When.ResultRadar` virou três chaves**, uma por modo, e o lugar das sessões virou uma frase própria (com "em" ou "só em", que não cabiam num `{0}` só). As de "Sempre" e "Com carro ao lado", que o canvas não desenha, seguem o mesmo molde (confirmadas pelo Guilherme em 18/11):

  | Chave | pt-BR | en | es |
  |---|---|---|---|
  | When.ResultRadar.CarsApproaching | O Radar aparece {0}, quando um carro chega a **{1} carros de distância** ou fica ao seu lado. | The Radar shows {0}, when a car gets within **{1} cars** or is alongside you. | El Radar aparece {0}, cuando un coche llega a **{1} coches de distancia** o está a tu lado. |
  | When.ResultRadar.CarsNearby | O Radar aparece {0}, só quando um carro fica **ao seu lado**, e some 1 s depois. | The Radar shows {0}, only when a car is **alongside you**, and hides 1 s later. | El Radar aparece {0}, solo cuando un coche está **a tu lado**, y desaparece 1 s después. |
  | When.ResultRadar.Always | O Radar aparece {0}, **o tempo todo**, com ou sem carro perto. | The Radar shows {0}, **all the time**, with or without a car nearby. | El Radar aparece {0}, **todo el tiempo**, con o sin coches cerca. |
  | When.Sessions.All · PracticeQualify · PracticeRace · QualifyRace | em **treino, quali e corrida** · em **treino e quali** · em **treino e corrida** · em **quali e corrida** | in **practice, qualifying and race** · in **practice and qualifying** · in **practice and race** · in **qualifying and race** | en **práctica, clasificación y carrera** · en **práctica y clasificación** · en **práctica y carrera** · en **clasificación y carrera** |
  | When.Sessions.Practice · Qualify · Race · None | **só em treino** · **só em quali** · **só em corrida** · **em nenhuma sessão** | **only in practice** · **only in qualifying** · **only in race** · **in no session** | **solo en práctica** · **solo en clasificación** · **solo en carrera** · **en ninguna sesión** |
  | Rad.Cfg.Appear.Always.Desc · CarsNearby.Desc · CarsApproaching.Desc | Fica na tela o tempo todo · Só quando alguém emparelha · some 1 s depois · Antes de emparelhar, pela frente ou por trás · some 2 s depois (canvas) | Stays on screen all the time · Only when someone pulls alongside · hides 1 s later · Before pulling alongside, from ahead or behind · hides 2 s later | Se queda en pantalla todo el tiempo · Solo cuando alguien se pone al lado · desaparece 1 s después · Antes de ponerse al lado, por delante o por detrás · desaparece 2 s después |
- **`Map.StoredFor` virou duas chaves**, porque o artigo muda com a visão ("a Pista inteira", "as Próximas curvas"): `Map.Stored.WholeTrack` ("**Guardadas para a Pista inteira:** {0}. Voltam quando você trocar de visão." / "**Kept for Whole track:** {0}. They come back when you switch views." / "**Guardadas para Pista completa:** {0}. Vuelven cuando cambies de vista.") e `Map.Stored.NextTurns` ("**Guardadas para as Próximas curvas:** …" / "**Kept for Next corners:** …" / "**Guardadas para Próximas curvas:** …"), com `Map.Stored.Item` ("{0} ({1})"), `Map.Stored.Filter` ("{0} › {1}") e `Common.ListAnd` ("{0} e {1}" / "{0} and {1}" / "{0} y {1}") para a lista "a, b e c".
- **Outras novas** (pt / en / es): `Cfg.ChangedCountOne` (1 alterada / 1 changed / 1 modificada); a barra, `Cfg.BarChanged` ({0} opções alteradas / {0} options changed / {0} opciones modificadas), `Cfg.BarChangedOne`, `Cfg.BarNothing` (Nada alterado / Nothing changed / Nada modificado), `Cfg.BarPack` ({0} · padrão do pacote **{1}** / {0} · **{1}** pack default / {0} · predeterminado del paquete **{1}**) e `Cfg.BarFactory` ({0} · **padrão de fábrica** / **factory default** / **predeterminado de fábrica**); o menu "Restaurar padrão ▾": `Cfg.RestoreAllPack`, `Cfg.RestoreAllFactory`, `Cfg.RestoreSectionNamed` (Restaurar a seção {0}), `Cfg.RestoreSectionDesc` e `Cfg.RestoreButton` (Restaurar); `Cfg.SwitchOverlay` (Trocar de overlay / Switch overlay / Cambiar de overlay); `Cfg.Off` (Desligado / Off / Desactivado), `Cfg.OnLower` e `Cfg.OffLower` (ligado / desligado, nas opções guardadas); `Cfg.OpacityGeneralShort` e `Cfg.OpacityOwnShort` (opacidade geral / opacidade {0}, no resumo da Aparência); `Cfg.HelpTarget` ({0}: a opção com o "?" aberto); `When.HotkeyRecord` (Regravar o atalho {0}, o nome do botão para o leitor de tela); `Map.Cfg.CarsMarks` (Carros e marcas), `Map.Cfg.ViewOptions` (Opções de {0}), `Map.Cfg.NextTurns.Desc` e `Map.Cfg.WholeTrack.Desc` (as frases dos dois cartões, do canvas), `Map.Cfg.Sum.Items` ({0} de {1} itens); `Cfg.Sum.ColumnsOn` ({0} de {1} ligadas / {0} of {1} on / {0} de {1} activadas), `Std.Cfg.Sum.All` e `Std.Cfg.Sum.Mine` (Todas / Só a minha), `Fuel.Cfg.PlannerShort` (Planejador / Planner / Planificador) e `Ses.Cfg.WindSection` (Vento e unidades / Wind and units / Viento y unidades). Para o resumo caber numa linha do trilho (revisão da L.22): `When.Sum.All` (Todas as sessões / All sessions / Todas las sesiones), `Cfg.Sum.OrderDefault` e `Cfg.Sum.OrderCustom` (Ordem padrão / Default order / Orden predeterminado; Ordem personalizada / Custom order / Orden personalizado), `Cfg.Sum.Info` ({0} em cima · {1} embaixo / {0} top · {1} bottom / {0} arriba · {1} abajo), `Fuel.Cfg.Sum.Avg` (média de {0} voltas / {0}-lap average / media de {0} vueltas) e `Fuel.Cfg.Sum.AvgRace` (média da corrida toda / whole-race average / media de toda la carrera); as outras sessões do "Quando aparece" usam as frases curtas do cartão (`ShowIn.Card.*`).
- **Mudaram de texto:** `Cfg.Preview` ("Prévia" / "Preview" / "Vista previa", sem o "ao vivo", como no canvas), `Cfg.PreviewNote` ("Dados de exemplo.": a frase de que as mudanças valem na hora foi para o pé do trilho, `Cfg.LiveNote`) e `Std.Cfg.Highlights` ("Destaques e pit" / "Highlights and pit" / "Destacados y pit", o nome da seção).
- **Saíram** (sem uso): os títulos das abas e dos painéis (`Std.Cfg.HeadClasses`, `HeadColumns`, `HeadInfo`, `HeadLook`, `Rel.Cfg.Head`, `Fuel.Cfg.Head`, `Inp.Cfg.Head`, `Ses.Cfg.Head`, `Dlt.Cfg.Head`, `Rad.Cfg.Head`, `Map.Cfg.Head`, `Sec.Cfg.Head`), os grupos `Cfg.Visual`, `Cfg.Behavior`, `Rad.Cfg.Mode`, `Map.Cfg.ViewGroup` e `Map.Cfg.Options`, as linhas só de leitura `Std.Cfg.SortPractice(Value)` e `Std.Cfg.ClassColors(Value)`, `Cfg.Profile`, os resumos `Std.Cfg.ActiveCount`, `Cfg.ItemsSummary`, `Fuel.Cfg.ItemsSummary`, `Fuel.Cfg.GeneralOpacity` e `Ses.Cfg.OptionsSummary` (com `Ses.Cfg.WindCarShort`/`WindNorthShort`), `Map.Cfg.Item.me.NextTurns` e `Map.Cfg.Rotation.NextTurns` (o Mapa esconde a opção da outra visão em vez de explicar por que está apagada) e `Rad.Cfg.Distance.Desc`. Na revisão, com o resumo de uma linha e a Aparência do Standings sem a taxa: `Cfg.Font`, `Std.Cfg.LimitsSummary`, `Std.Cfg.OrderDefault`/`OrderCustom`, `Rel.Cfg.InfoSummary`, `Fuel.Cfg.CalcSummary`/`CalcSummaryRace`, `Fuel.Cfg.MandatoryShort`, `Fuel.Cfg.Sum.Early`/`Late`/`Save`/`None`/`Side`/`Below` e `Map.Cfg.OptionsSummary`. `Common.OpenAll`/`CloseAll` saíram das telas de configurar e ficam só nas Configurações até a L.23. `Cfg.Changed` ("alterada" em cada opção) não entrou: a marca por opção ficou para depois (`docs/03` §9).

### Na L.23 (Configurações por dentro e o passo 4 da introdução, 2026-11-21)
- **Em números:** 31 chaves novas e 4 que saíram, nos três idiomas (os três `.resx` com as mesmas 1.619 chaves).
- **Entraram**, da tabela "Novas": `Onb.ScreenQuestion`.
- **Novas da implementação** (pt / en / es):

  | Chave | pt-BR | en | es |
  |---|---|---|---|
  | Settings.Subtitle | Valem para o app inteiro, em todos os perfis | They apply to the whole app, in every profile | Valen para toda la app, en todos los perfiles |
  | Settings.HelpName (nome do "?") | Ajuda: {0} | Help: {0} | Ayuda: {0} |
  | Settings.Help.appearance | A janela encolhe mantendo a proporção 16:9 quando não cabe no monitor. A cor de destaque pode ser qualquer uma das 5. | The window shrinks, keeping 16:9, when it doesn't fit the monitor. The accent color can be any of the 5. | La ventana se achica manteniendo 16:9 cuando no cabe en el monitor. El color de acento puede ser cualquiera de los 5. |
  | Settings.Help.screens | Em "Na tela do jogo", na primeira vez que o jogo abre numa tela diferente da dos overlays, o app pergunta uma vez se você quer trazê-los. A escala inicial (85 % numa tela de 1080 px de altura, proporcional à altura, nunca acima de 100 %) é medida na tela que vale. | With "On the game's screen", the first time the game opens on a screen other than the overlays', the app asks once whether to bring them over. The starting size (85 % on a 1080 px tall screen, in proportion to the height, never above 100 %) is measured on the screen in use. | Con "En la pantalla del juego", la primera vez que el juego se abre en una pantalla distinta de la de los overlays, la app pregunta una vez si quieres llevarlos. La escala inicial (85 % en una pantalla de 1080 px de alto, proporcional a la altura, nunca más de 100 %) se mide en la pantalla que vale. |
  | Settings.Help.startup | Com "Fechar para a bandeja", o X esconde a janela e o app continua no ícone ao lado do relógio do Windows; de lá dá para abrir a janela, entrar no modo edição e sair. | With "Close to tray", the X hides the window and the app stays in the icon next to the Windows clock; from there you can open the window, enter edit mode and quit. | Con "Cerrar a la bandeja", la X oculta la ventana y la app sigue en el icono junto al reloj de Windows; desde ahí puedes abrir la ventana, entrar al modo edición y salir. |
  | Settings.Help.language | "Automático" segue o idioma do Windows: português e espanhol abrem nesses idiomas, os outros em inglês. A troca vale na hora, sem reiniciar o app. | "Automatic" follows the Windows language: Portuguese and Spanish open in those languages, any other in English. The change applies right away, without restarting the app. | "Automático" sigue el idioma de Windows: portugués y español abren en esos idiomas, los demás en inglés. El cambio se aplica al instante, sin reiniciar la app. |
  | Settings.Help.units | Valem para todos os overlays e perfis: temperaturas da pista e do ar, velocidade e combustível. | They apply to every overlay and profile: track and air temperatures, speed and fuel. | Valen para todos los overlays y perfiles: temperaturas de pista y aire, velocidad y combustible. |
  | Settings.Help.performance | As tabelas redesenham na taxa escolhida. O modo econômico limita as tabelas a 5 Hz e os inputs a 30 Hz. A aceleração por GPU vale ao reabrir o app. | Tables redraw at the chosen rate. Low-CPU mode caps tables at 5 Hz and inputs at 30 Hz. GPU acceleration applies after reopening the app. | Las tablas se redibujan a la tasa elegida. El modo ahorro limita las tablas a 5 Hz y los inputs a 30 Hz. La aceleración por GPU vale al reabrir la app. |
  | Settings.Help.notifications | O aviso de atualização nunca aparece durante uma sessão. | The update notice never shows during a session. | El aviso de actualización nunca aparece durante una sesión. |
  | Settings.Help.data | Perfis, configurações, consumo salvo e backups ficam nesta pasta, só neste PC. "Restaurar padrões" grava um backup antes. | Profiles, settings, saved fuel use and backups live in this folder, on this PC only. "Reset to defaults" saves a backup first. | Perfiles, configuración, consumo guardado y copias de seguridad están en esta carpeta, solo en este PC. "Restablecer valores" guarda una copia antes. |
  | Settings.Sum.GpuOn / GpuOff | GPU ligada / GPU desligada | GPU on / GPU off | GPU activada / GPU desactivada |
  | Settings.NotifyCount | {0} de {1} ligadas | {0} of {1} on | {0} de {1} activadas |
  | Screen.Now | Agora | Now | Ahora |
  | Screen.ScaleNote | Escala inicial **{0}%** · a tela tem **{1}** px de altura | Starting size **{0}%** · the screen is **{1}** px tall | Escala inicial **{0}%** · la pantalla tiene **{1}** px de alto |
  | Screen.GameNote | O app acha a tela quando o jogo abre. Com o jogo fechado, vale a principal (Tela {0}). | The app finds the screen when the game opens. With the game closed, the main one is used (Screen {0}). | La app encuentra la pantalla cuando el juego se abre. Con el juego cerrado, vale la principal (Pantalla {0}). |
  | Screen.DefaultBadge | Padrão | Default | Predeterminado |
  | Screen.Number | Tela {0} | Screen {0} | Pantalla {0} |
  | Screen.GameHere | o jogo está aqui | the game is here | el juego está aquí |
  | Screen.BornHere | os overlays nascem aqui | the overlays start here | los overlays nacen aquí |
  | Screen.ChooseName (nome do botão da miniatura) | Escolher a Tela {0}, {1}×{2} | Choose Screen {0}, {1}×{2} | Elegir la Pantalla {0}, {1}×{2} |
  | Screen.Layout (nome da miniatura) | Disposição das telas | Screen layout | Disposición de las pantallas |
  | Screen.LegendTarget / LegendGame | tela que vale agora / tela do jogo | screen in use now / game's screen | pantalla que vale ahora / pantalla del juego |
  | Screen.ClickToChoose | Clique numa tela para escolher | Click a screen to choose it | Haz clic en una pantalla para elegirla |
  | Screen.BringAllTo | Trazer todos para a Tela {0} | Bring all to Screen {0} | Traer todos a la Pantalla {0} |
  | Screen.Numbering | A Tela 1 é a principal do Windows; as outras são numeradas da esquerda para a direita. | Screen 1 is the Windows main screen; the others are numbered from left to right. | La Pantalla 1 es la principal de Windows; las demás se numeran de izquierda a derecha. |
  | Screen.SumGame (resumo do trilho) | Na tela do jogo · agora na Tela {0} | Game's screen · now Screen {0} | Pantalla del juego · ahora la {0} |
  | Onb.ScreenLater | Dá para mudar depois em Configurações › Tela dos overlays. | You can change it later in Settings › Overlay screen. | Puedes cambiarlo después en Configuración › Pantalla de los overlays. |
  | Onb.PackCount | {0} de {1} | {0} of {1} | {0} de {1} |
- **Mudaram de texto:** `Screen.Desc` (a frase do `docs/03` §2; a escala inicial foi para a faixa "Agora"), `Screen.BringAllDesc` (com o número da tela, "Leva os overlays do perfil para a Tela {0}. …"), `Screen.StatusGame`, `Screen.StatusNoGame`, `Screen.StatusChosen` e `Screen.StatusMissing` (o "Tela {0}" entre `**`, em negrito), `Onb.OvLater` (com a frase das siglas apagadas) e, só em inglês, `Onb.Pack.Complete.Desc` ("All 9, everything on in each. Great to explore the app and turn off what you don't need.", para caber em 2 linhas).
- **Saíram** (sem uso): `Common.OpenAll` e `Common.CloseAll` (a Ajuda não usava), `Onb.ScreenBody` (dividida em `Onb.ScreenQuestion`, `Screen.StatusNoGame` e `Onb.ScreenLater`) e `Onb.Pack.All` (a linha dos nomes dos overlays do cartão do pacote virou as siglas). O `tools/qa/app-screens.ps1` deixou de pedir `Common.OpenAll`.

### Na L.24 (o resto das telas de configurar, 2026-11-21)
- **Em números:** 39 chaves novas e 1 que saiu, nos três idiomas (os três `.resx` com as mesmas 1.657 chaves). Nenhum texto cita o jogo.
- **Entrou**, da tabela "Novas": `Cfg.Changed` (alterada / changed / modificada), o "alterada" de cada linha.
- **Novas da implementação** (pt / en / es):

  | Chave | pt-BR | en | es |
  |---|---|---|---|
  | Cfg.FormatOf (nome do botão de formato) | Formato de {0}: {1} | {0} format: {1} | Formato de {0}: {1} |
  | Cfg.PreviewSession / Cfg.PreviewScene (rótulos da barra da prévia) | Sessão / Cena | Session / Scene | Sesión / Escena |
  | Cfg.PreviewSessionName / Cfg.PreviewSceneName / Cfg.PreviewSize (nomes para o leitor de tela) | Sessão da prévia / Cena da prévia / Tamanho da prévia | Preview session / Preview scene / Preview size | Sesión de la vista previa / Escena de la vista previa / Tamaño de la vista previa |
  | Cfg.PreviewFit / Cfg.PreviewReal | Caber · {0}% / Tamanho real | Fit · {0}% / Actual size | Ajustar · {0}% / Tamaño real |
  | Cfg.PreviewHidden.Practice | Não aparece em treino: Treino não está marcado em Quando aparece. | Hidden in practice: Practice isn't checked in When it shows. | No aparece en práctica: Práctica no está marcada en Cuándo aparece. |
  | Cfg.PreviewHidden.Qualify | Não aparece na quali: Quali não está marcada em Quando aparece. | Hidden in qualifying: Qualifying isn't checked in When it shows. | No aparece en clasificación: Clasificación no está marcada en Cuándo aparece. |
  | Cfg.PreviewHidden.Race | Não aparece na corrida: Corrida não está marcada em Quando aparece. | Hidden in the race: Race isn't checked in When it shows. | No aparece en carrera: Carrera no está marcada en Cuándo aparece. |
  | Rad.Seq.Marked.Practice / Qualify / Race | Treino está marcado / Quali está marcada / Corrida está marcada | Practice / Qualifying / Race is checked | Práctica / Clasificación / Carrera está marcada |
  | Rad.Seq.NotMarked.Practice / Qualify / Race | Treino não está marcado / Quali não está marcada / Corrida não está marcada | Practice / Qualifying / Race isn't checked | Práctica / Clasificación / Carrera no está marcada |
  | Rad.Seq.Always | Aparecer: sempre | Show: always | Aparecer: siempre |
  | Rad.Seq.Alongside / NoneAlongside | Carro ao seu lado / Ninguém ao seu lado | Car alongside / Nobody alongside | Coche a tu lado / Nadie a tu lado |
  | Rad.Seq.Within | Carro a {0} m, dentro dos {1} m | Car {0} m away, within {1} m | Coche a {0} m, dentro de los {1} m |
  | Rad.Seq.Beyond | Carro a {0} m, além dos {1} m | Car {0} m away, beyond {1} m | Coche a {0} m, más allá de los {1} m |
  | Rad.Seq.NoneNear | Ninguém a menos de {0} m | Nobody within {0} m | Nadie a menos de {0} m |
  | Rad.Seq.Shows / Hides | O Radar aparece / O Radar não aparece | The Radar shows / The Radar stays hidden | El Radar aparece / El Radar no aparece |
  | Rad.Cfg.PreviewCaption (legenda da prévia do Radar, do canvas) | Dados de exemplo, radar ampliado. Troque a sessão e a cena para ver quando ele aparece e quando some. | Sample data, radar enlarged. Switch the session and the scene to see when it shows and when it hides. | Datos de ejemplo, radar ampliado. Cambia la sesión y la escena para ver cuándo aparece y cuándo se oculta. |
  | Map.Stored.ItemChanged / Map.Stored.FilterChanged (a guardada alterada, com o "alterada" no acento em {2}) | {0} ({1}, {2}) / {0} › {1} ({2}) | iguais | iguais |
  | Map.Stored.RotationOthers (revisões 1 e 2: depois do valor da Rotação nas guardadas, quando outra pista tem a própria) | outras pistas com rotação própria | other tracks with their own rotation | otras pistas con rotación propia |
  | Map.Stored.RotationGeneral (a pista aberta tem a própria e a geral é outra, diferente de 0) | a geral é {0}° | the general one is {0}° | la general es {0}° |
  | Map.Stored.RotationOwn (só a pista aberta tem a própria, em 0°) | própria desta pista | saved for this track | propia de esta pista |
  | Map.Cfg.Rotation.Others (os mesmos três casos, no fim da descrição da Rotação) | Outras pistas têm rotação própria guardada. | Other tracks have their own saved rotation. | Otras pistas tienen su propia rotación guardada. |
  | Map.Cfg.Rotation.General | A rotação geral é {0}°. | The general rotation is {0}°. | La rotación general es {0}°. |
  | Map.Cfg.Rotation.Own | Esta pista tem rotação própria guardada. | This track has its own saved rotation. | Esta pista tiene su propia rotación guardada. |
  | Std.Cfg.Col.name / Rel.Cfg.Col.name (a linha do Nome) | Nome | Name | Nombre |
  | Std.Cfg.Col.name.Desc / Rel.Cfg.Col.name.Desc | Sempre aparece. O botão escolhe o formato: completo, inicial e sobrenome, só o sobrenome ou a sigla. | Always shown. The button picks the format: full, initial and last name, last name only or the abbreviation. | Siempre aparece. El botón elige el formato: completo, inicial y apellido, solo el apellido o la sigla. |

  Os motivos da rotação juntos, na nota: "Rotação (180°, outras pistas com rotação própria, a geral é 90°, alterada)".
- **Mudou de texto:** `Std.Cfg.PreviewCaption` ganhou a frase do canvas sobre as sessões ("… · 15 carros. Em treino e quali, as colunas de corrida somem sozinhas e a Melhor volta entra.").
- **Saiu** (sem uso): `Std.Cfg.NameFormat` ("Nome do piloto"): o formato do nome é o botão da linha Nome, no Standings e no Relative. O `tools/qa/app-screens.ps1` passou a pedir `Cfg.PreviewSession`, `Cfg.PreviewReal`, `Rad.Seq.Shows` e `Rad.Seq.Hides`.

### Na L.34 (escala do Windows acima de 100 %, 2026-11-27)

Decisões do Guilherme de 27/11: a escala inicial nova, o "Restaurar" e o "Padrão" com a escala da tela, e as pílulas de escala com a da tela primeiro.

| Chave | pt | en | es |
|---|---|---|---|
| `Scale.ScreenPill` (nova: a primeira pílula de escala, no modo edição e na Aparência; `{0}` é a escala da tela do overlay) | Tela · {0}% | Screen · {0}% | Pantalla · {0}% |
| `Cfg.RestoreAllPack` (mudou: era "O tamanho volta a 100 %") | Todas as seções voltam ao padrão do pacote {0}. O tamanho volta ao padrão da tela e a posição na tela fica. | Every section goes back to the {0} pack default. The size goes back to the screen default and the position on screen stays. | Todas las secciones vuelven al predeterminado del paquete {0}. El tamaño vuelve al predeterminado de la pantalla y la posición en pantalla se mantiene. |
| `Cfg.RestoreAllFactory` (mudou, o mesmo) | Todas as seções voltam ao padrão de fábrica. O tamanho volta ao padrão da tela e a posição na tela fica. | Every section goes back to the factory default. The size goes back to the screen default and the position on screen stays. | Todas las secciones vuelven al predeterminado de fábrica. El tamaño vuelve al predeterminado de la pantalla y la posición en pantalla se mantiene. |
| `Help.Guide.position.Body` (mudou a frase das pílulas; o resto fica) | … Na etiqueta do selecionado dá para trocar a escala (a da tela, 85, 100 ou 115%) e voltar à posição e à escala padrão. … | … The label of the selected one lets you change the scale (the screen's, 85, 100 or 115%) and go back to the default position and scale. … | … En la etiqueta del seleccionado puedes cambiar la escala (la de la pantalla, 85, 100 o 115%) y volver a la posición y la escala predeterminadas. … |
| `Settings.Help.screens` (mudou a frase da escala inicial; acima, na tabela da L.23) | … A escala inicial (85 % numa tela de 1080 px de altura, proporcional à altura, nunca acima de 100 %) é medida na tela que vale. | … The starting size (85 % on a 1080 px tall screen, in proportion to the height, never above 100 %) is measured on the screen in use. | … La escala inicial (85 % en una pantalla de 1080 px de alto, proporcional a la altura, nunca más de 100 %) se mide en la pantalla que vale. |

Os textos com `{0}%` do resumo da introdução (`Onb.ScaleValue`) e da faixa "Agora" (`Screen.ScaleNote`) servem com valores abaixo de 100 % nos três idiomas e não mudaram.

Textos completos de cada tela, "?" de cada item e FAQ estão em `docs/03-telas-app.md`, `docs/04-overlays.md` e nos mockups (`design/mockups/`). Ao implementar uma tela, extraia os textos para o `.resx` e traduza para en/es.
