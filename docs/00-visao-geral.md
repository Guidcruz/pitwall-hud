# 00 · Visão geral do produto

## O que é
**PitWall HUD** (nome provisório) é um app para Windows que desenha overlays por cima de simuladores de corrida. Começa com o iRacing e é preparado para receber outros jogos (cada jogo é um "conector").

O usuário:
1. abre o app (ou ele abre com o Windows, minimizado na bandeja);
2. escolhe quais overlays quer e configura cada um numa tela própria, com prévia ao vivo;
3. posiciona os overlays sobre o jogo no **modo edição** (Ctrl+Shift+E);
4. corre — os overlays aparecem e somem sozinhos conforme regras (no carro, na garagem, replay…).

## Princípios
1. **Leve.** Não pode pesar no FPS. Uso típico alvo: < 10 % de um núcleo de CPU (cerca de 1 % no Gerenciador de Tarefas) e < 80 MB de RAM com todos os overlays, numa corrida de 32 carros.
2. **Tudo é grátis, para sempre, e o código é aberto** (GR-020, decisão do Guilherme de 18/12/2026). Não há versão paga, chave de licença nem ativação, conta nem recurso travado. O código é GPL-3.0 ou posterior (`LICENSE`).
3. **Doar é gratidão, não pedágio.** Quem quiser doa no Ko-fi, pelo link discreto do Sobre; a doação não libera nada. Nada de lembrete nem de pop-up.
4. **Configurável, mas com bons padrões.** Cada opção tem um "?" explicando o que faz. Seções com resumo (uma aberta por vez), prévia ao vivo, "Restaurar padrão".
5. **Independente de jogo.** Overlays leem um modelo comum; o que um jogo não oferece simplesmente não aparece.
6. **Honesto com os dados.** Quando algo é estimativa (ganho de iR, voltas restantes em corrida por tempo, idade de pneu), o app diz que é estimativa.

## Overlays (9 de corrida, todos grátis)
| # | Overlay | Atalho | Mostrar em (padrão) | No roadmap (fora da tela até ficar pronto) |
|---|---|---|---|---|
| 1 | Standings | Ctrl+Shift+1 | Treino, quali e corrida | Projeção após o pit, Tendência de ritmo, Coluna iR/Lic personalizada (ordem/pílula/cor), Estilo Broadcast |
| 2 | Relative | Ctrl+Shift+2 | Treino, quali e corrida | Tendência de ritmo, Configuração iR/Lic própria (diferente do Standings) |
| 3 | Inputs | Ctrl+Shift+3 | Treino, quali e corrida | — |
| 4 | Combustível | Ctrl+Shift+4 | Treino, quali e corrida | — (a Estratégia e o Planejador pré-corrida são de todos) |
| 5 | Sessão e clima | Ctrl+Shift+5 | Treino, quali e corrida | — |
| 6 | Delta | Ctrl+Shift+6 | Treino, quali e corrida | — |
| 7 | Radar | Ctrl+Shift+7 | Treino, quali e corrida; Aparecer: com carro chegando (3 carros; L.16) | — |
| 8 | Mapa da pista | Ctrl+Shift+8 | Treino, quali e corrida | — |
| 9 | Setores | Ctrl+Shift+9 | Treino, quali e corrida | — |

**Mostrar em** (L.19, decisões do Guilherme de 2026-11-17): três marcações livres em cada overlay, **Treino · Quali ·
Corrida**, no lugar das três escolhas fixas de antes ("Sempre no carro", "Quali e corrida", "Só em corrida"). Num perfil
novo, as três ligadas nos 9 (o Standings era "Quali e corrida"). O warmup conta como treino; numa sessão que o app não
reconhece, o overlay aparece se houver alguma marcada. As regras automáticas continuam valendo por cima (fora do carro,
na garagem, replay). O Radar tem também o **Aparecer** (sempre, com carro ao lado, com carro chegando), que vale dentro
das sessões marcadas. Perfil salvo é convertido sem perder nada (versão 5 do perfil). A regra fica em
`VisibilityRules.InSession`.

**O que ainda não existe fica fora da tela** (GR-020, decisão 3 do Guilherme de 18/12/2026): os 4 do Standings e os 2
do Relative da tabela acima e a Análise de ritmo e rival não aparecem nas telas de configurar nem na tela Overlays; cada
um tem caixa em "Depois da 0.1.0" no `docs/roadmap.md` e entra na tela quando funcionar, para todos. A tendência de ritmo
continua guardada no perfil (`columns.trend`), fora das contas do "N alteradas" (`OptionSections.NotOnScreen`). O Kit de
transmissão e o Endurance em equipe saíram da lista na auditoria de 2026-11-23 (decisão 12).

## Tudo grátis (tabela oficial)
Desde o GR-020.1 (18/12/2026) tudo é de todos, com os padrões de sempre (decisão 2). Desde o GR-020.2 (19/12) não
há licença nem servidor de apoio.

| Recurso | Para todos |
|---|---|
| Os 9 overlays de corrida, com todas as opções que já funcionam | ✓ |
| Combustível: estratégia (cedo/tarde/poupar) e planejador pré-corrida | ✓ (ligados de fábrica) |
| Perfis | sem limite |
| Troca de perfil por carro | ✓ |
| Backup, exportar e importar | ✓ |
| Backup automático | ✓ (desligado de fábrica) |
| Cores de destaque do app | as 5 |
| Atualizações e o canal Beta (pré-versões) | ✓ |

### Regras de exibição
- Nenhum selo, nenhum "N extras" nem "Tudo grátis": não há o que distinguir.
- O que ainda não funciona não aparece (decisão 3); o "Em breve" que fica na tela não é de apoio (a regra de VR, a
  Análise na navegação, os outros jogos na introdução).
- A doação é um link discreto, "Apoiar no Ko-fi", nos links do Sobre, com o bloco "Doações" nos Créditos (decisão 4).
  Nada de lembrete, aviso ou pop-up pedindo doação. Doar não libera nada.

## Código aberto (GR-020.3)
- Licença: **GPL-3.0 ou posterior** (decisão 8), texto oficial no `LICENSE`. O botão "Código-fonte" do Sobre abre o
  repositório `Guidcruz/pitwall-hud`.
- Ficam fora da GPL: o nome e o logo "Gui Racing Apps" e "PitWall HUD", e os logos de fabricantes e os mapas de pistas
  de terceiros (`THIRD-PARTY-NOTICES.txt`). Quem copiar o código e distribuir outro app tira o nome e o logo.
- Contribuir: problemas e ideias viram issues (`bug.yml` e `ideia.yml` em `.github/ISSUE_TEMPLATE`), que os botões da
  Ajuda abrem no navegador; código, por pull request. O app só fala com a internet para buscar atualizações no GitHub.
- Dependência nova entra só com licença compatível com a GPL-3.0 (regra 7 do `CLAUDE.md`, desde o GR-020.8: MIT, BSD, Apache-2.0, LGPL e GPL-3.0; nada GPL-2.0-only nem com licença comercial), registrada no `Directory.Packages.props` e no `ThirdPartyNoticesTests`.

## Público e idiomas
Pilotos de sim racing; idiomas **pt-BR, en, es**, automático pelo idioma do Windows (pt/es → próprio; qualquer outro → en), com troca manual.
