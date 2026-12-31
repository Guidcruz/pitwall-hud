# Pendências do jogo (2026-11-02)

O que só a corrida de conferência confirma e estava só na memória do Claude Code até a migração do processo.
Os outros pontos "conferir no jogo" estão nas notas migradas do `docs/08`, na mais recente de cada etapa:
- a lista "Conferir no jogo antes de lançar" (janela sem bordas, modo edição a 125–150 %, garagem e replay, amarela,
  equipe, fechar o jogo e voltar, CPU e RAM em 10 min, os pontos "verificar" do `docs/06`):
  [Etapa 10](2026-10-09-etapa-10-polimento-e-lancamento.md);
- o overlay sobre o jogo em borderless, sem roubar clique: [Etapa 3](2026-10-08-etapa-3-janela-e-modo-edicao.md);
- o pneu de chuva (`CarIdxTireCompound`): [Etapa 5](2026-10-09-etapa-5-standings-e-relative.md);
- o `SeriesID` em sessões hospedadas e de liga: [Etapa 6](2026-10-09-etapa-6-combustivel.md);
- a direção do `YawNorth`, o sentido do `WindDir` e do volante: [Etapa 7](2026-10-09-etapa-7-demais-overlays.md);
- os setores do `SplitTimeInfo`, o sentido do volante e o batente: [pedidos de 2026-10-24](2026-10-24-pedidos.md).

## Na próxima corrida
- **Mapa**: o encaixe do traçado gravado no oficial em Navarra. A correção de 2026-10-23 (o mapa girava ~90° ao
  trocar o oficial pelo gravado) não foi vista no jogo.
- **Inputs sem o painel de diagnóstico**: atraso.
- **Inputs**: a embreagem.
- **Inputs separado** (2026-10-24): gráfico, pedais e volante nas três janelas, sobre o jogo.
- **Volante** (2026-10-24): o formato automático pelo nome do carro.
- **Setores** (2026-10-24): o layout vertical.
- **Gap para o líder**.
- **A caixa "Border" das opções gráficas**.

## No lançamento
- **Ativação real** com uma licença de produção: até hoje o app só conferiu caminhos sem efeito (chave inexistente,
  `/claim` com e-mail inexistente, mural vazio). O roteiro está no `CLAUDE.md` (Licença), com a doação do
  Guilherme ou um apoiador manual no painel.
