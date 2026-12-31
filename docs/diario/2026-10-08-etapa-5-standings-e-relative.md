# Etapa 5 — Standings e Relative (2026-10-08)

Migrada do `docs/08-roadmap-etapas.md` em 2026-11-02, sem reescrever.

_Andamento (2026-10-08): overlay do Standings igual ao mockup nos recursos gratuitos — topo/rodapé com os itens padrão, cabeçalho alinhado, classes com SOF e ocultos, Top N ±N, separadores, sua linha, todas as colunas e formatos (`StandingsSettings` no perfil; `StandingsLayout` monta colunas na ordem salva). Conferido com o `SdkSimulator` (multiclasse, status, pneu de chuva). Falta:_
- _5.1b e 5.3: setas e "Restaurar ordem" nas telas do Standings e do Relative (`ColumnOrderEditor`, `InfoEditor`)._
- _5.2: modos grátis prontos (pílula ou separadas, formatos); montador de apoiador (ordem, "na pílula", empilhado, cor) depois da Etapa 9._
- _5.4 depende dos cálculos 2.2/2.7; ritmo (apoiador) depende do 2.6; Broadcast (apoiador) junto com a Etapa 9._
- _5.5 depende dos componentes da Etapa 4.2 (grupo recolhível, "?", pílulas, prévia com cenários)._
- _5.6: overlay do Relative pronto (ordem física, gap com virada de volta, cores por volta, PIT esmaecido, aviso de classe mais rápida, título e informações; iR/Lic seguem o Standings; `RelativeSettings` no perfil). Conferido com o `SdkSimulator` multiclasse. Falta a tela de configuração (junto com a 5.5) e o ritmo (2.6, apoiador). O "ganhando X s/volta" usa a diferença entre as melhores voltas até existir o histórico de voltas (2.1)._
- _Overlays que crescem depois de posicionados (ex.: as linhas chegam) são empurrados de volta para dentro da área útil do monitor._
