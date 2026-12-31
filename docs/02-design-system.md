# 02 · Design system

Tokens em formato de máquina: `design/tokens.json`. Mockups de referência: `design/mockups/`.

## Personalidade
Escuro, técnico, com um único destaque quente (laranja). Visual de "muro do box": tipografia condensada nos títulos, números em fonte monoespaçada para não "pular" quando mudam.

## Cores — app (tema escuro, padrão)
| Token | Hex | Uso |
|---|---|---|
| `bg` | `#0D0F13` | fundo da janela |
| `surface-1` | `#12151B` | barra superior, menu lateral, painel de opções |
| `surface-2` | `#161920` | cartões, grupos recolhíveis |
| `surface-3` | `#1D2129` | botões secundários, item de menu ativo `#1F2430` |
| `inset` | `#0F1116` | fundo de grupos de pílulas, campos |
| `border` | `#2A2F3A` | bordas de cartões |
| `border-soft` | `#262B35` / `#222731` | divisórias internas |
| `border-strong` | `#343A46` | bordas de botões |
| `text` | `#E8EAEE` | texto principal |
| `text-2` | `#C9CED6` | texto secundário forte |
| `text-muted` | `#9AA1AD` | legendas (contraste ≥ 4.5:1 em surface-2) |
| `text-faint` | `#6C7380` | desabilitado, rótulos de grupo do menu (o mesmo valor no claro, desde a L.36) |
| `success` | `#3DD68C` (fundo `#16241D`, borda `#1F5A3B`) | "Ativo", ganho, conectado |
| `danger` | `#FF7A7A` / `#FF6B6B` | perda, combustível baixo |
| `info` | `#7FBDFF` | chuva, retardatário (volta atrás) |

Tema claro: mesma estrutura, inverter superfícies (`bg #F4F5F7`, `surface-2 #FFFFFF`, `text #14161A`, `text-muted #5A6170`). Definido em Configurações › Aparência do app. Na interface do app nenhuma cor é fixa: toda cor vem de um token do tema (`themes.dark`/`themes.light` em `design/tokens.json`) ou do acento da interface (`AppAcc*`, abaixo), por `DynamicResource`; as cores fixas de `status` e `race` ficam para os overlays (rodada "tema claro", L.36; o `ThemeColorGuardTests` reprova cor fixa nova).

## Cor de destaque (acento)
As 5 cores são de todos (laranja é a padrão). Cada uma tem a família completa:

| Nome | `acc` | `acc-hi` (hover) | `acc-on` (texto sobre acento) | `acc-bg` | `acc-bd` | `acc-bd2` |
|---|---|---|---|---|---|---|
| Laranja | `#FF6A2B` | `#FF8A57` | `#2B0E04` | `#261916` | `#64301C` | `#904020` |
| Azul | `#4DA3FF` | `#8AC2FF` | `#04172B` | `#132235` | `#23466E` | `#2F5F94` |
| Verde | `#3DD68C` | `#7BE8B3` | `#06210E` | `#12261C` | `#1F5A3B` | `#2A7A50` |
| Rosa | `#FF5C8A` | `#FF94B1` | `#2B0612` | `#2A141B` | `#6B2A3D` | `#8F3852` |
| Violeta | `#B58CFF` | `#CFB3FF` | `#1B0B33` | `#1F1830` | `#4A3775` | `#62489C` |

No WPF: `ResourceDictionary` com `SolidColorBrush` dinâmicos (`DynamicResource Acc`, `AccOn`…), trocados em tempo real.

**O acento da interface do app, por tema (L.36, 2026-11-23).** As chaves `Acc*` acima são iguais nos dois temas, porque os overlays (sobre o jogo, sempre escuros) também as usam. A interface do app usa, para o acento sobre as superfícies, as chaves `AppAcc*`, com um valor por tema e acento (`Theme/AppAccents/{tema}/{acento}.xaml`, gerados do `appLight` de cada acento): `AppAccText` (o acento como texto), `AppAccHi`, `AppAccBg`, `AppAccBd` e `AppAccBd2`. No escuro são exatamente `acc`, `acc-hi`, `acc-bg`, `acc-bd` e `acc-bd2`; no claro:

| Nome | `AppAccText` | `AppAccHi` | `AppAccBg` | `AppAccBd` | `AppAccBd2` |
|---|---|---|---|---|---|
| Laranja | `#B34314` | `#963811` | `#FFEDE6` | `#E76129` | `#CB4C17` |
| Azul | `#1567BF` | `#1256A0` | `#EAF4FF` | `#3B8FE9` | `#1877DC` |
| Verde | `#25754E` | `#1F6141` | `#E8FAF1` | `#32A06B` | `#2B885B` |
| Rosa | `#CA1649` | `#AA133E` | `#FFEBF1` | `#EC537E` | `#E51953` |
| Violeta | `#7B3EEA` | `#651DE6` | `#F6F1FF` | `#A075F0` | `#8C57EC` |

No claro, o texto (`AppAccText` e `AppAccHi`) tem pelo menos 4,6:1 e 6,0:1 sobre `bg`, `surface-1/2/3`, `inset`, `nav-active` e o próprio `AppAccBg`; as bordas (`AppAccBd` e `AppAccBd2`), pelo menos 3,0:1 e 4,0:1 sobre `bg`, `surface-2` e `AppAccBg` (`ThemeColorTests`). O `AppAccHi` do claro é mais escuro que o `AppAccText`: no claro, "mais forte" é mais escuro. **O acento como linha e ícone** sobre as superfícies também é o `AppAccText` (decisão do Guilherme de 23/11): o anel e a bolinha do rádio, a borda do item marcado, as bordas de foco e de passar o mouse, as setas, a marca do perfil atual, o ícone e os pontos do Backup, a barra do subitem ativo e o contorno da prévia com o "?" aberto; no claro, pelo menos 4,6:1 sobre as superfícies e 4,9:1 sobre o `AppAccBg` (antes, o `acc` sobre o branco tinha de 1,9:1, no verde, a 2,9:1, no rosa). O trilho da chave ligada também é o `AppAccText` (decisão do Guilherme de 23/11): no claro, 5,6:1 contra o botão branco e pelo menos 4,6:1 sobre as superfícies, nos 5 acentos (antes, o `acc` cheio dava 1,9:1 no verde). Ficam com `Acc` nos dois temas só o preenchimento com `acc-on` por cima (botão principal, caixa marcada, pílula escolhida, o passo atual, o quadrado do logo), com a borda igual ao preenchimento, e a marca da coluna sobre a prévia do overlay com a legenda dela (o desenho do overlay).

## Cores — dados de corrida
| Uso | Hex |
|---|---|
| Classe GTP / 1ª classe | `#E8C547` (texto `#241C02`) |
| Classe LMP2 / 2ª classe | `#4DA3FF` (texto `#04172B`) |
| Classe GT3 / 3ª classe | `#FF5C8A` (texto `#2B0612`) |
| (o app usa a cor de classe enviada pelo jogo; essas são as de exemplo/fallback) | |
| Licença A | fundo `#2B6BE0`, texto `#FFFFFF`, texto solto `#7FAEFF` |
| Licença B | fundo `#2BB34A`, texto `#06210E`, texto solto `#5AD67A` |
| Licença C | fundo `#E8C547`, texto `#241C02` |
| Licença D | fundo `#F28B2B`, texto `#2A1300` |
| Licença R | fundo `#E5484D`, texto `#FFFFFF` |
| Licença Pro/WC | fundo `#1A1A1A`, texto `#FFFFFF`, borda `#9AA1AD` |
| Melhor volta da classe | `#C79BFF` (roxo) |
| Melhor pessoal | `#3DD68C` |
| Ganho (±iR, ritmo) | `#3DD68C` · perda `#FF7A7A` · neutro `#9AA1AD` |
| Volta(s) à sua frente (Relative) | `#FF8F8F` |
| Volta(s) atrás (Relative) | `#8FC4FF` |
| Sua linha | fundo `rgba(255,106,43,0.20)` + contorno interno `rgba(255,106,43,0.55)`, texto `#FF8A57` (segue a cor de destaque) |
| Acelerador / Freio / Embreagem | `#3DD68C` / `#FF6B6B` / `#4DA3FF` |
| Status: OFF / REB / DC | `#F5A524` / `#5A6170` / `#2C323D` |
| Meatball | círculo `#FF8A1F` com ponto `#000` |
| Mapa, próximas curvas (2026-11-15) | pista `text-2` `#C9CED6` com contorno `bg` `#0D0F13`; pontos, setores e linha de chegada com o mesmo contorno; pit lane tracejado `text-muted` `#9AA1AD` sobre faixa `#0D0F13`. A pista inteira segue com `#262B35` e contorno `#5A6170` |
| Barra de RPM (Inputs, 2026-11-15) | normal `text-muted` `#9AA1AD` · perto da troca `warning` `#E8C547` · trocar e piscar `danger` `#FF7A7A`, sobre o trilho `rgba(255,255,255,0.08)` das barras dos pedais |
| Radar "redondo esfumado" (L.16) | fundo radial `bg` `#0D0F13`: a opacidade do overlay no centro, 78 % dela a 55 % do raio, 0 na borda, sem borda · você: só o contorno, no acento · carro ao lado `text-2` `#C9CED6` com contorno `rgba(13,15,19,0.7)` · carro chegando `text-muted` `#9AA1AD` a 60 % · lado aceso: luz radial com o centro na borda e raio de 0,6 da caixa do círculo (opacidade 0,95 em 0, 0,4 em 0,35, 0 em 1), `radarOneSide` `#F5A524` com um lado, `radarBothSides` `#FF6B6B` com os dois ou dois do mesmo lado (as cores da borda do Mapa) |

Fundo dos overlays: `rgba(13,15,19, opacidade)` — opacidade geral padrão **85%** (Overlays › Aparência geral), com exceção por overlay.

## Tipografia
| Papel | Fonte | Uso |
|---|---|---|
| Display | **Barlow Condensed** 600/700 | títulos de tela, nomes de grupo, chips de classe, "RELATIVE", "COMBUSTÍVEL" |
| Interface | **Barlow** 400/500/600 | textos, botões, nomes de pilotos |
| Números | **JetBrains Mono** 500/700 | tempos, gaps, iRating, litros, atalhos |

Fontes livres (SIL OFL) — embutir no app (`Resources/Fonts`).
Tamanhos (app): título de tela 34 px; título de grupo 19–20 px; texto 15 px; legenda 12–13 px; rótulo maiúsculo 11–15 px com `letter-spacing 0.06–0.1em`.
Overlays: base **13 px × escala** (pílulas "Tela · N%", 85, 100 e 115 %; de 50 a 250 % pelas alças do modo edição) e todo o resto em `em`, para escalar junto. Num perfil novo a escala nasce com 85 % × altura lógica da tela ÷ 1080, nunca com o texto abaixo de uns 11 px reais e nunca acima de 100 % (docs/05 §5.23; decisão do Guilherme de 2026-11-27, no lugar dos 115 % em telas de 1440 px lógicos).

Degraus de texto dos overlays (L.17, decisões de 2026-11-16; antes havia cinco tamanhos para a mesma função, de 9 a 10,66 px):
| Papel | Tamanho | Cor | Onde |
|---|---|---|---|
| Título | Barlow Condensed 700, **14,3 px (1,1 em)**, caixa alta | `text` | "RELATIVE", "COMBUSTÍVEL", "SETORES"; no Standings, o tipo de sessão em cima; no Sessão, o nome da pista. Delta, Inputs, Radar e Mapa não têm título |
| Legenda | Barlow, **11,7 px (0,9 em)** | `text-muted` (ou a cor do aviso) | linhas de largura inteira que explicam: "terços da volta", a volta ideal, a janela de pit e a conta da parada, o resumo da classe ("12 carros · SOF 2,4k"), a frase de espera do Mapa |
| Rótulo | Barlow, **10,4 px (0,8 em)** | `text-muted` | o nome de um valor (grades do Combustível e do Sessão, cabeçalhos das tabelas e do Setores, EMB/FRE/ACE, a referência e a escala do Delta), os selos (ABS, TC, PIT, OFF) e a linha embaixo do número nas grades (a 11,7 px, "▲ +3° nos últimos 20 min" não cabe na coluna do Sessão) |

- Nada abaixo de 10,4 px e **nenhum texto em `text-faint`** (`#6C7380`, abaixo do contraste de 4,5:1): a escala do Delta, a nota do Setores, o "—" do setor sem tempo, o ABS e o TC apagados passaram a `text-muted`. O teste `OverlayTypographyTests` confere os XAML e o código dos overlays (os `FontSize` dos XAML; no código, `size:` das células, `FontSize = x * Em` e `FontSize = x`). Exceção explícita no teste: as duas letras-ícone do Standings, a 0,62 em (a letra do composto no anel do pneu e as iniciais da marca no quadrado sem logo), que não são texto para ler. O número dentro do ponto do Mapa (0,42 do ponto) é desenhado no canvas e fica fora da conta.
- Nas barras do Standings e do Relative, o rótulo em `text-muted` e o valor em `text` ("Pista **38°C**").

## Espaçamento e forma
- Grade base 4 px; espaços comuns 6, 8, 10, 12, 14, 16, 20, 24 px.
- Raios: cartões 12 px; botões 8 px; pílulas 999 px; grupos de pílulas 9 px; overlays 0.6 em.
- Cantos dentro dos overlays (L.17): **0,6 em (7,8 px) por fora** (a caixa do overlay, o contorno do combustível baixo, o planejador, o Mapa), **0,35 em (4,55 px) nas caixas internas** (a caixa de pit, o cartão do planejador, os cartões da estratégia, a plaquinha de espera do Mapa, o aviso do Radar) e **0,25 em (3,25 px) nos chips** (número do carro, selos, chip da classe, pílula iR/Lic, células do Setores e do Delta, ABS e TC). As barras de preenchimento (tanque, delta, RPM, pedais, zonas do Radar) continuam com as pontas redondas, meia altura.
- Alvos de clique ≥ 44 px de altura (botões, linhas de opção). **Exceção do redesenho de 2026-11-18 (decisão do Guilherme):** os itens de navegação (36 px), os subitens (30 px) e os botões do trilho de ícones (40 px) ficam compactos, abaixo dos 44 px, porque o app é de mouse, num desktop, e cada item ocupa a largura inteira da navegação (o alvo é largo, só não é alto); a navegação inteira cabe em 810 px. **A exceção vale também para as telas novas** (decisão de 2026-11-18, medidas como no canvas): o "?" de 26 px, o "Restaurar esta seção" de 30 px, o "Configurar →" de 30 px e as linhas de opção do Standings de 32 px, com a caixa de 16 px (componente 2). O teclado e o `AutomationProperties.Name` continuam valendo.
- Grade do modo edição: linhas a cada 32 px; encaixe a cada 8 px e nas bordas e centros dos outros overlays e da tela (guias na cor de destaque).

## Componentes (app)
1. **Grupo recolhível**: cabeçalho 52 px com chevron no acento (gira 90° aberto), título Barlow Condensed 19 px, resumo à direita (ex.: "3 de 5 ativas"). Desde o redesenho de 2026-11-18 as telas de configurar um overlay e as Configurações **não usam mais** grupos recolhíveis nem os botões "Abrir tudo / Fechar tudo": trocaram pelo **trilho de seções com resumo** (componente 14). O grupo recolhível fica onde ainda há uma lista que abre e fecha (as perguntas da Ajuda). O "Atalhos globais" da tela Overlays **não** é grupo recolhível: é um botão de 48 px com título de 18 px.
2. **Linha de item com caixa + "?"** (medidas do canvas de 2026-11-18, app de mouse; ver a exceção em Espaçamento e forma): linha de **32 px** de altura, caixa de **16 px** (acento quando marcada, check `acc-on`), rótulo 14 px, exemplo em mono 12 px `text-muted`, botão "?" redondo de **26 px** que expande a explicação abaixo (a linha aberta ganha borda `acc-bd2` e fundo `surface-2`). Se o item tem formato, o botão de formato (26 px) fica na mesma linha e as pílulas de formato aparecem logo abaixo quando ele está ligado. **Na L.24 (2026-11-21)**, como no canvas: à direita do rótulo e do exemplo, nesta ordem, o **"alterada"** (11 px, 600, `acc-hi`, só com a opção diferente do padrão do pacote), o **botão de formato** (26 px, raio 6, borda `border-strong`, fundo `inset`, o formato escolhido em 12 px e o chevron de 11 px; abre uma lista com o escolhido marcado no acento) e o "?". Sem pílulas embaixo: o botão fica sempre visível e só troca com o item ligado. O rótulo quebra a linha quando a marca e o botão tiram o espaço. Fora das linhas de caixa, o "alterada" vai ao lado do rótulo (pílulas, passos, limites) ou dentro da frase, no acento (as guardadas do Mapa).
3. **Chave (switch)**: 44×24 (50×28 em telas grandes), trilho acento/`#3A404C`, botão branco. (Os valores do escuro; por tema, desde as decisões do Guilherme de 23/11: ligada, o `AppAccText`, que no escuro é o próprio acento e no claro o tom escuro dele, de 5,6:1 contra o botão branco; desligada, o `switchOff`, `#3A404C` no escuro e `#848B97` no claro, de 3,4:1 contra o botão branco.)
4. **Grupo de pílulas**: fundo `inset`, selecionada = fundo acento + texto `acc-on`.
5. **Rádio em cartão**: usado em modos (multiclasse, conjuntos de overlay, idioma).
6. **Selo de destaque**: 10 px, maiúsculo, fundo `acc-bg`, texto acento (o selo de apoio saiu no GR-020.1). **"Em breve"**: fundo `#262B35`, texto `#C9CED6`. **"Ativo"**: fundo `#16241D`, texto `#3DD68C`. (Os valores do escuro; na L.36 viraram tokens por tema: `AppAccBg` e `AppAccText`; `chipBg` e `text2`; `chipSuccessBg` e `successText`.)
7. *(Retirado no GR-020.1.)* Não há mais selo, "N extras" nem "Tudo grátis" nos overlays: tudo é de todos (`docs/00`). O número fica para não mudar as referências dos outros docs.
8. **Aviso de opacidade geral** dentro de Aparência de cada overlay: "Opacidade do fundo: 85% (geral)" + botão "Ajustar só neste overlay" / "Voltar a usar a geral".
9. **Prévia ao vivo**: área `preview-backdrop` `#39414F` (simula o jogo atrás) com o overlay em escala real; seletor de **sessão** e, onde cabe, de **cena** (pílulas) acima. **Na L.24 (2026-11-21):** a barra é "Prévia" (22 px) · "Sessão" (13 px, `text-muted`) e as pílulas Treino · Quali · Corrida · "Cena" e as da cena, cada grupo numa caixa `inset` com borda `border` e raio 9; a Cena desce para a linha de baixo quando não cabe ao lado. No Standings, à direita, "Caber · N%" / "Tamanho real" (no canvas o tamanho escolhido é `nav-active`; no app, o acento, como as outras pílulas). Numa sessão desmarcada o overlay fica a 35 % de opacidade, com uma frase numa pílula escura (`bg` a 85 %) embaixo. No Radar, a sequência embaixo do desenho: pílulas de 30 px (`bg` a 85 %, 13 px) com ✓ verde (`success`) ou ✗ (`danger-text`), setas de 14 px entre elas e o resultado no acento ("O Radar aparece", texto `acc-on` 600) ou em `surface-3` ("O Radar não aparece").
10. **Item de navegação** (menu lateral de 208 px): botão de 36 px de altura, raio 8, espaço de 12 entre ícone e texto, margem lateral de 10; ícone de 18 px (traço 2,2, `text-muted`; no item ativo, no acento) e texto de 15 px. Inativo: texto `text-2`, fundo transparente. Ativo: fundo `nav-active`, texto `text` 600. Linha separadora de 1 px `divider` entre o bloco de cima e o de baixo; "CPU · RAM" em mono 11 px.
11. **Grupo de navegação que recolhe** (a "Análise"): o mesmo botão do item de navegação, com uma **seta** de 14 px (traço 2,4, `text-muted`) à direita: aponta para a direita recolhido e para baixo aberto (`aria-expanded`). Sem opção pronta, o grupo fica recolhido e leva "em breve" (componente 13) antes da seta. No lançamento o rótulo "Análise" usa `text-muted`, o botão fica **desabilitado** (o clique não faz nada) e a dica "Análise (em breve)" aparece mesmo assim (`ToolTipService.ShowOnDisabled`).
12. **Subitem de navegação**: 30 px de altura, 14 px, recuado 40 px à esquerda. Ativo: fundo `nav-active`, texto `text` 600 e uma **barra de 3×14 px** no acento (raio 2) à esquerda. Pronto: texto `text-2`. Ainda não pronto: texto `text-muted`, sem clique (`aria-disabled`), com "em breve" à direita.
13. **"em breve" (texto) e selo "Em breve"**: na navegação, "em breve" é texto simples de 11 px, sem fundo, à direita do item. Em cartões e linhas de opção segue o selo "Em breve" do componente 6.
14. **Trilho de seções com resumo** (telas de configurar um overlay, 188 px, e Configurações, 252 px): coluna de `surface-1` com borda direita `border`, padding 12×10, 4 px entre os itens. Rótulo "SEÇÕES" (11 px, 600, maiúsculo, `letter-spacing` 0,1 em, `text-muted`). Cada item: botão de largura inteira, padding 8×10, raio 8; **título** de 15 px 600 (`text`), **resumo** de uma linha, 12 px, `text-muted`, e, se há, **"N alteradas"** de 12 px em `acc-hi`. Selecionado: fundo `nav-active`, borda `border-strong`, título em `acc-hi`. Uma seção aberta por vez; o painel da seção tem cabeçalho de 56 px (título Barlow Condensed 22 px; 24 px nas Configurações), borda inferior `divider` e o botão "Restaurar esta seção" (30 px, borda `border-strong`). **Nas Configurações (L.23, 2026-11-21)** o painel segue o canvas e o `docs/03` §2: o título de 24 px com o "?" de 26 px à direita, sem a borda de 56 px, sem "N alteradas" e sem "Restaurar esta seção"; o item do trilho é o mesmo (`SectionRailEntry`, em `ConfigResources.xaml`).
15. **Trilho de ícones** (a navegação nas telas de configurar): 56 px de largura, botões de 40×40 com raio 8, 4 px entre eles, ícone de 18 px; ativo com fundo `nav-active`; desabilitado com opacidade 0,55 e `cursor: default` (a "Análise"). Cada botão tem `title` e `AutomationProperties.Name` com o nome da página ("Análise (em breve)" no desabilitado).
16. **Passo numerado** ("Quando aparece"): bolinha de 22 px (`surface-3`, borda `border-strong`, número em mono 12 px) + título de 15 px 600 + o "?" de 26 px. Cartão de marcar/rádio de 40–44 px: raio 8, borda `border` e fundo `surface-1`; marcado, borda `acc-bd2` e fundo `acc-bg`. A caixa **Resultado** (só no Radar, como no canvas; os outros 8 não têm): `surface-2`, borda `border`, raio 8, rótulo "RESULTADO" (11 px, maiúsculo, `text-muted`) e a frase em 15 px com os valores em 600. **Na L.22 (2026-11-18):** o texto dos cartões de marcar Treino · Quali · Corrida ficou em 13 px, com 10 px de lado e 6 px entre a caixa e o texto (14, 12 e 8 no canvas), para o "Clasificación" do espanhol caber nos três cartões do painel de 440 px (`ConfigPageLayoutTests`). **Na L.24:** o "alterada" do passo (componente 2) fica entre o título e o "?"; o do passo 2 do Radar vale pelo Aparecer e pela Distância.

## Componentes (overlays)
- **Linha de tabela**: altura 2.3 em (compacta 1.85 em); colunas com largura fixa em `em`, **centralizadas** (exceto nome, à esquerda); cabeçalho com o mesmo grid e texto 0.8 em maiúsculo (o rótulo; era 0,78 no Standings e 0,75 no Relative).
- **Número do carro**: caixa 3.2×1.45 em na cor da classe.
- **Pílula iR/Lic**: cor da licença, `Lic · iR · ±iR` (±iR num mini-selo escuro `rgba(8,10,14,0.55)` com largura mínima de 3 caracteres, para todas as pílulas terem a mesma largura).
- **Linha "Você após o pit"**: tracejada no acento, fundo `rgba(acc,0.08)`.
- **Faixas de alerta**: "ENTRE NO BOX NESTA VOLTA" (vermelho `#FF7A7A`, texto `#2B0606`); "classe mais rápida chegando" (amarelo `#E8C547`).

## Ícones
Traço 2–2.6 px, cantos arredondados (estilo Lucide). Nunca emoji. Logos de fabricantes **não** são desenhados pelo app: vão embutidas como imagem (`src/PitWall.Overlays/Assets/Logos`, as do servidor de imagens do iRacing, reduzidas; decisão de 2026-10-09), escolhidas pela marca que aparece primeiro no nome do carro (`CarBrands`); sem logo conhecida, um quadrado tracejado com as iniciais da marca. Bandeiras de países também embutidas (`Assets/Flags`, domínio público).

## Tokens e medidas do redesenho (2026-11-18)
Os componentes 10 a 16 usam só tokens que já existem em `design/tokens.json` (`surface1`, `surface2`, `surface3`, `navActive`, `border`, `borderStrong`, `divider`, `text`, `text2`, `textMuted`, `accHi`, `accBg`, `accBd2`, `previewBackdrop`, `success*`, `neutralChipBg`). O "em breve" e o "CPU · RAM" usam o `text-muted` (decisão do Guilherme de 2026-11-18; o `#6F7684` do canvas não entra). **Só falta o grupo `layout`** em `design/tokens.json`, com: `navWidth` 208, `navRailWidth` 56, `sectionRailWidth` 188 (252 nas Configurações), `optionsPanelWidth` 440, `appBarHeight` 56 (a barra do app) e `overlayBarHeight` 60 (a barra do overlay, **uma embaixo da outra** nas telas de configurar), `navItemHeight` 36, `navSubitemHeight` 30 e `disabledOpacity` 0,55. O tamanho dos ícones (18 px, traço 2,2) e da seta (14 px, traço 2,4) segue a seção "Ícones" abaixo e não tem token. **Na L.21 (2026-11-18)** o grupo `layout` entrou em `design/tokens.json` com essas medidas, mais `navRailButton` 40 (o botão do trilho) e `settingsSectionRailWidth` 252 (o trilho das Configurações, separado do de 188); o `tools/gen-theme.py` gera cada uma como `sys:Double` em `src/PitWall.UI/Theme/Sizes.xaml` (`NavWidth`, `NavRailWidth`, `NavRailButton`, `AppBarHeight`, `NavItemHeight`, `NavSubitemHeight`, `DisabledOpacity`…), lidas no XAML como `StaticResource`. Não há teste de tokens; o `Sizes.xaml` é gerado. Também na L.21, dois tokens de cor por tema para as ações de perigo do menu de perfis ("Excluir" e "Confirmar exclusão"), no lugar de cores fixas: `dangerText` (escuro `#FF9A9A`, claro `#B3261E`) e `dangerBg` (escuro `#3A1414`, claro `#FBE9E7`); a borda da caixa de 16 px usa o `text-faint`.

**Na L.25 (2026-11-23)**, seis tokens de cor por tema para a pílula do status do jogo na barra de cima, no lugar das cores fixas (`neutralChipBg`, `successBg`, `successBd`, `success` e `info`, de `status`): no tema claro ela ficava escura, com o "Aguardando o jogo…" em `text2` claro sobre o `neutralChipBg`, com contraste de 1,09:1. São `chipBg` e `chipBd` (aguardando e reproduzindo; escuro `#262B35` e a borda transparente, `rgba(38,43,53,0)`, como antes; claro `#E6E9EE` e `#D9DDE3`), `chipSuccessBg` e `chipSuccessBd` (jogo conectado; escuro `#16241D` e `#1F5A3B`, claro `#E4F5EC` e `#A8DCC0`), `successText` (escuro `#3DD68C`, claro `#0E7342`) e `infoText` (escuro `#7FBDFF`, claro `#1D5FA8`), que pintam o texto e a bolinha. No escuro, as cores de antes. O texto fica com 9,0, 8,6 e 7,2:1 no escuro e 10,7, 5,2 e 5,3:1 no claro (aguardando, conectado, reproduzindo; `GameStatusPillTests`).

**Na rodada "tema claro" (L.36, 2026-11-23)**, o resto da interface do app saiu das cores fixas (a lista na [nota](diario/2026-11-23-tema-claro.md)). Os tokens da pílula passam a servir a todo o app: `chipBg` (o selo "Em breve" e o chip "Classe" da Ordem das colunas, no lugar do `neutralChipBg`), `chipSuccessBg` e `chipSuccessBd` (o selo "Ativo", a faixa "Agora" da Tela dos overlays, as mensagens de sucesso e as marcas da introdução, no lugar de `successBg` e `successBd`) e `successText` (bolinhas, marcas e o "Grátis", no lugar do `success`). Seis tokens novos por tema; no escuro, a cor fixa de antes; no claro, o contraste mínimo sobre as superfícies em que aparecem (`ThemeColorTests`):

| Token | Escuro | Claro | Uso | Contraste no claro |
|---|---|---|---|---|
| `errorBg` | `#2A1414` | `#FBE9E7` | fundo das mensagens de erro (Backup, Ajuda, faixas de aviso) | `text` 15,4:1 (antes, 1,0:1: o texto sumia) |
| `errorText` | `#FF7A7A` | `#B3261E` | texto de erro (atalho em uso, tela, "Gravando" do diagnóstico), no lugar do `danger` | 5,6:1 sobre `bg`, `surface-2` e `errorBg` |
| `dangerBd` | `#7A2E2E` | `#D85F57` | borda do `Button.Danger` (o "Excluir") | 3,1:1 sobre `bg`, `surface-2` e `dangerBg` |
| `controlBd` | `#5A6170` | `#848B97` | caixa e anel desmarcados | 3,0:1 sobre `bg`, `surface-2/3` e `inset` |
| `fastestLapText` | `#C79BFF` | `#8C41EA` | melhor volta no painel de diagnóstico, no lugar do `race.fastestLap` | 4,7:1 sobre `bg` e `surface-2` |

O botão de perigo usa o `dangerBg` e o `dangerText` da L.21 (5,6:1 no claro); o "Em breve" fica com `text2` sobre `chipBg` (10,7:1) e o chip "Classe" com `text-muted` (5,1:1). No escuro, `controlBd` fica com 2,8:1 sobre `surface-2`, como antes. Pelas decisões do Guilherme de 23/11, dois tokens do claro mudaram, com o escuro igual: o `textFaint` passa de `#8A919D` (2,9:1 sobre o `bg`) a `#6C7380` (4,4:1 sobre o `bg`, 4,8:1 sobre o branco, 4,2:1 sobre `inset` e `surface-3`; pelo menos o 4,0:1 do escuro), e o `switchOff`, o trilho da chave desligada, passa de `#C9CED6` (1,6:1 contra o botão branco) a `#848B97` (3,4:1 contra o botão branco e a `surface-1/2`, 3,1:1 sobre o `bg`, 3,0:1 sobre `inset` e `surface-3`). O `chipSuccessBd` claro (`#A8DCC0`, 1,5:1) fica: a borda da faixa "Agora" e da pílula é decorativa, e o fundo verde-claro já marca a faixa. As exceções, de propósito (a lista no `ThemeColorGuardTests`): a prévia do overlay na introdução (o desenho do overlay, escuro nos dois temas; a sua linha segue a cor de destaque, como no overlay), a marca da coluna sobre a prévia do Standings e a legenda dela (`AccBd`) e o botão branco das chaves (componente 3).

## Acessibilidade
- Contraste de texto ≥ 4.5:1 (≥ 3:1 acima de 24 px).
- Nunca diferenciar só por cor: ganho/perda também têm ▲/▼ e sinal +/−.
- Navegação por teclado no gerenciador; leitores de tela com `AutomationProperties.Name`.
