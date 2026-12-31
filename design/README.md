# design/

## Mockups interativos
A referência visual "viva" está no canvas do Claude:
**https://claude.ai/artifact/TQ1uqAjjzjdUkuqZN2LgJJ** (privado; abra logado na sua conta). Lá cada tela tem botão Play para testar opções e cenários.

Em `mockups/` estão os arquivos-fonte de cada tela (`.dc.html`). Eles **não abrem sozinhos no navegador** (dependem do runtime do canvas), mas são legíveis como HTML + JavaScript e servem de referência exata para:
- **estrutura e textos** de cada tela (o HTML dentro de `<x-dc>`);
- **estilos** (cores, tamanhos em `em`, espaçamentos, raios — tudo inline);
- **lógica de exemplo** (o `<script type="text/x-dc">` de cada arquivo tem os cálculos e estados usados na prévia).

| Arquivo | Tela |
|---|---|
| `Main.dc.html` | Gerenciador: Overlays, Configurações, Ativação, Backup, Ajuda, Sobre |
| `Onboarding.dc.html` | Introdução de 6 etapas |
| `InGame.dc.html` | Overlays sobre o jogo no modo edição |
| `Standings.dc.html` | Configuração e prévia do Standings |
| `Relative.dc.html` | Configuração e prévia do Relative |
| `Fuel.dc.html` | Configuração e prévia do Combustível (inclui estratégia e planejador) |
| `Inputs.dc.html` | Inputs |
| `Session.dc.html` | Sessão e clima |
| `Delta.dc.html` | Delta |
| `Radar.dc.html` | Radar |
| `TrackMap.dc.html` | Mapa da pista |

**Redesenho de 2026-11-18:** em `mockups/redesenho-2026-11-18/` estão as fontes `.dc.html` do canvas "PitWall HUD · telas de configurar" (navegação, tela Overlays, configurar Standings, Radar e Mapa, Configurações, passo 4 da introdução) e o `canvas.json` com os títulos e os post-its. Valem como as de cima (não abrem sozinhas). Se divergirem de `docs/`, vale `docs/` (regra 8). O `Intro-Passo4.dc.html` escreve "iRacing" num texto de interface (regra 2); a especificação diz "o jogo".

Para o Claude Code: ao implementar uma tela em WPF, leia o mockup correspondente para copiar textos, ordem dos elementos e medidas; use `tokens.json` para cores e fontes. Onde mockup e `docs/` divergirem, vale `docs/`.

## tokens.json
Todas as cores (tema escuro/claro, 5 acentos, cores de corrida, licenças), fontes e medidas. Gere `Theme/Colors.xaml` e `Theme/Sizes.xaml` a partir dele.

## Divergências conhecidas (vale `docs/`)
Os mockups não foram refeitos depois das etapas 6 a 10 e dos pedidos de outubro. Onde o mockup e o `docs/` divergem, vale o `docs/` (regra 8); o que já se sabe:
- **Setores:** o 9º overlay não tem mockup (a especificação está em `docs/04` §9).
- **`Inputs.dc.html`:** sem o Inputs separado (Juntos/Separados), sem o formato do volante (redondo, fórmula, protótipo) e sem a barra de RPM acima da marcha (2026-11-15, `docs/04` §4).
- **`TrackMap.dc.html`:** sem "Fundo: Com/Sem" e sem a rotação por pista.
- **`InGame.dc.html`:** mostra encaixe de 32 px e "Snap ligado"; falta o encaixe na grade de 8 px, as guias, as setas, o Ctrl+Z e o "Padrão" na etiqueta (`docs/01` §Modo edição).
- **`Fuel.dc.html`:** a estratégia nasce "Ao lado"; o padrão é "Abaixo" (decisão de 2026-10-09). A caixa de pit fica embaixo e o tanque é o número grande; desde 2026-11-15 a caixa vem logo abaixo do cabeçalho, com o número em 22 px e "no menu: X L" ao lado, e o tanque fica em 15 px (`docs/04` §3).
- **`Delta.dc.html`:** número com 3 casas, volta prevista e setores ligados; desde 2026-11-15 o número tem 2 casas em 30 px e a volta prevista e os setores nascem desligados (`docs/04` §6).
- **`Main.dc.html`:** o acento grátis é o Âmbar `#F5A524`; vale o Laranja `#FF6A2B` (`docs/02`, `tokens.json`).
- **`Radar.dc.html`:** mostra a caixa com faixas laterais e "Mostrar só com carro ao lado"; desde a L.16 a visão de cima é o círculo "redondo esfumado" (fundo radial que some na borda, o lado ocupado aceso numa luz âmbar ou vermelha, o carro chegando na sua coluna) e a opção é "Aparecer: Sempre no carro / Com carro ao lado / Com carro chegando", com a "Distância" (`docs/04` §7). A prévia escolhida pelo Guilherme não está no repositório; vale o `docs/04`.
