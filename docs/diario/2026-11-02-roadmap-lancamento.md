# Roadmap do lançamento (2026-11-02)

Decisões 2 e 3 da auditoria geral de 2026-11-02. O "falta para lançar" do fechamento das respostas não tinha caixas
para contar, e a Etapa 10 estava toda marcada, embora a 0.1.0 ainda não tenha saído. O `docs/roadmap.md` mudou assim:

- **Seção nova "Lançamento"**, dentro da 0.1.0, com as caixas L.1 a L.7: corrida de conferência, regra 6 medida de
  novo, ativação real, site, termos do iRacing para logos e mapas, roteiros de tela refeitos em `tools/qa` e a
  primeira release. O fechamento das respostas conta as caixas abertas daqui.
- **Seção nova "Depois da 0.1.0"**: o 2.6 (tendência de ritmo), o 5.2 (coluna iR/Lic) e o 5.4 ("Você após o pit")
  saíram das Etapas 2 e 5 e foram para lá, com os mesmos números.
- **O 2.7 foi dividido**: a 2.7a (modelo de perda no pit e posição após o pit, com os padrões de pit lane 18 s,
  vazão 4 L/s e pneus 8 s) está feita e marcada; a 2.7b (aprendizado pelas paradas reais em `data/pit-history.json`
  e o fator de safety car do `docs/11` §Amarela) ficou para depois da 0.1.0.
- **Trilha paralela**: uma linha com o estado em 2026-11-02 (A–F no ar desde 2026-10-09; G–H a conferir no
  `simracing-tools-web`).

O Guilherme confirmou que, nas corridas de 09/10 e 15/10, os overlays ficaram por cima do jogo sem roubar o clique.
Por isso a L.1 dá esse ponto como visto e fica com o resto das listas de conferência.

A [nota de 2026-10-08 da Etapa 5](2026-10-08-etapa-5-standings-e-relative.md) diz que o 5.4 depende dos cálculos
2.2/2.7. Essa dependência vale só para a 2.7a, que está feita: o 5.4 não espera pela 2.7b.
