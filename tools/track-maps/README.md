# Mapas oficiais das pistas

> **Não rodar mais contra o site do iRacing**, desde a decisão de 2026-11-15 (linha "Mapas oficiais" de
> [`docs/decisoes.md`](../../docs/decisoes.md); [nota](../../docs/diario/2026-11-15-decisoes-logos-mapas.md)): os
> termos do iRacing proíbem obra derivada do conteúdo do site e robôs. O `official-track-maps.json.gz` atual fica como
> está. Uma fonte nova para os traçados (OpenStreetMap, ODbL, com atribuição) seria outra etapa. O texto abaixo
> registra como o arquivo foi gerado.

`build_official_maps.py` gera `src/PitWall.Settings/Resources/official-track-maps.json.gz`, os mapas que o Mapa da
pista mostra antes da primeira volta (docs/04 §8). Até 2026-11-15 a ideia era rodá-lo de vez em quando (pistas novas
no iRacing) e conferir o resultado antes de trocar o arquivo; isso parou (aviso acima).

## Fontes

| O quê | De onde |
|---|---|
| Caminho de pasta de cada configuração (`limerock\2019\gp`) | página do suporte do iRacing "Filepath for active iRacing tracks" (`support.iracing.com/support/solutions/articles/31000176962`), salva como `.html` |
| ID de cada configuração (353 = Lime Rock · Grand Prix) | lista de pistas com `{id, name, config}` (ex.: o arquivo `tracks-*.js` do racingplanner.com, que espelha os dados do iRacing), salva como texto |
| Desenho | `members-assets.iracing.com/public/track-maps/tracks_<pasta sem a última parte, com _>/<id>-<pasta com ->/` → `active.svg` (as duas bordas da pista), `start-finish.svg` (linha e seta), `turns.svg` (números das curvas) |

## Uso

```
python build_official_maps.py suporte.html tracks.js <pasta de cache> official-track-maps.json.gz
```

A pasta de cache guarda os SVGs baixados (rodar de novo não baixa de novo).

## Como converte

1. Linha central entre as duas bordas de `active.svg`, andando pelas duas na mesma ordem (grampos e chicanes não pulam
   para o trecho vizinho).
2. Começa na linha de chegada; o sentido vem dos números das curvas (1, 2, 3… depois da largada) e, sem eles, da seta.
3. 200 pontos igualmente espaçados, normalizados pelo maior lado, com y para cima (fica igual ao mapa do iRacing).

Cada pista é validada (a linha central precisa ficar dentro da faixa desenhada); a que não passa fica de fora e o app
gera o traçado dela na primeira volta. Em 2026-10-09: 215 mapas; Oulton Park Fosters e Lime Rock Grand Prix
conferidos com o traçado gravado na pista (erro de 1,1% e 1,7% do tamanho da pista, linha de chegada no lugar).
