# Logos e mapas: termos do iRacing conferidos (L.5, 2026-11-15)

Branch `ajuste/decisoes-logos-mapas`. Só documentação; nada do app mudou. A pesquisa abaixo não é parecer jurídico:
é a leitura dos termos públicos, para o Guilherme decidir.

## O que vai no instalador
- **Logos de fabricantes:** 50 PNGs em `src/PitWall.Overlays/Assets/Logos`, baixados do servidor de imagens do
  iRacing; alguns foram clareados ou recortados.
- **Mapas oficiais convertidos:** `src/PitWall.Settings/Resources/official-track-maps.json.gz`, a linha central de
  200 pontos de ~215 configurações, gerada pelo `tools/track-maps/build_official_maps.py` a partir dos SVGs de
  `members-assets.iracing.com`. Não leva as imagens do iRacing: o app desenha no estilo próprio.

## Fontes
- Artigo do suporte do iRacing
  ([31000176114](https://support.iracing.com/support/solutions/articles/31000176114)): "You are not allowed to use the
  Logos, Marks or IP for any of our licensed partners under any circumstances."
- EULA de outubro de 2026, §6.1 b/f e §6.2, e as condições de uso do site, de julho de 2025: proíbem copiar,
  redistribuir e criar obra derivada do conteúdo, e proíbem robôs.

## Riscos avaliados
- **Logos:** alto, para pouco ganho. São marcas dos parceiros licenciados, copiadas e às vezes alteradas, que o
  artigo do suporte proíbe "under any circumstances".
- **Mapas:** médio. O arquivo não traz as imagens, mas é obra derivada de conteúdo baixado do site por robô.

## Opções levantadas
- Logos: manter; trocar por texto (a marca escrita, no estilo do app); pedir autorização ao iRacing.
- Mapas: manter a linha central; tirar os mapas (o app gera o traçado na primeira volta); pedir autorização; uma
  fonte própria (OpenStreetMap).

## Decisões do Guilherme
1. **Logos:** ficam como estão na 0.1.0, com o risco aceito.
2. **Mapas:** fica a linha central convertida, que o app desenha no estilo próprio; o instalador não leva nenhuma
   imagem do iRacing; o `build_official_maps.py` não roda mais contra o site do iRacing (aviso no topo do
   `tools/track-maps/README.md`).
3. **Para depois:** traçados de referência próprios, do OpenStreetMap (licença ODbL, com atribuição), em
   "Depois da 0.1.0" no roadmap.

As duas linhas estão em `docs/decisoes.md`; a L.5 foi marcada no roadmap.

## Propostas que não entraram
- Trocar os logos por texto.
- Tirar os mapas.
- Pedir autorização ao iRacing.
- Incluir o aviso BSD-3 do SDK no `THIRD-PARTY-NOTICES.txt`.

Ficam registradas aqui para uma decisão futura; nenhuma foi feita nesta branch.
