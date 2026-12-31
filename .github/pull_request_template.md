<!-- Caminho: etapa (completo) | release. O caminho leve (branch `ajuste/`) não abre PR. -->

## O que mudou
<!-- Item do roadmap, seção de docs/ que cobre; "Closes #N" se houver issue. -->

## Regras que o item toca
<!-- Das 10: quais e como foram respeitadas (ex.: "regra 1: conta nova em PitWall.Core, teste com os números de docs/05"). -->

## Build e testes
<!-- dotnet build: avisos. dotnet test: aprovados por projeto. dotnet format no diff. O workflow "Build e testes" (.github/workflows/build-test.yml) repete build e testes em Debug no GitHub a cada commit do PR, e, com a etiqueta `pronto` (posta só no fim, para o merge, depois da tela e do commit dela na nota), também em Release e com o dotnet format; o resultado do check completo, "Build e testes (completo: Debug, Release e format)", vai na tabela de Portões. -->

## Para você conferir
### Testes na tela
<!-- Qual roteiro de tools/qa, com as três variáveis no mesmo comando: PITWALL_DATA_DIR temporário, PITWALL_UPDATE_URL=http://127.0.0.1:1/releases (ou o servidor de releases falso) e PITWALL_SDK_SUFFIX=-sim. Com o "pode rodar", quem roda é o Orquestrador (ou o testador, quando o Orquestrador pede); nos testes com overlays, o VS Code pode ser minimizado antes e é restaurado no fim, no mesmo comando. O olho e a corrida são do Guilherme. -->
### Corrida de conferência
<!-- Pista e sessão sugeridas; o que olhar em cada overlay; prints esperados; o que medir (CPU/RAM se tocou o loop). -->

## Correções e testes de regressão
<!-- Para cada fix: o teste, a falha antes, passou depois. -->

## Portões
| Portão | Veredito |
| --- | --- |
| Revisor (commit `<hash>`) | APROVADO |
| Testador (commit `<hash>`) | PASSOU / PASSOU SEM A TELA / — (etapa só de docs) |
| Workflow "Build e testes", com Release e format (etiqueta `pronto`; na etapa só de docs, só Debug; commit `<hash>`, o último do PR) | verde / vermelho |
| Auditor (só release) | RELEASE LIBERADA / — |

<!-- Commits depois do veredito (C:\Projetos\GuiRacingApps\CLAUDE.md › PitWall HUD › Portões do PitWall): tudo que não for só docs/ ou só roteiro de tools/qa volta ao revisor (só o diff novo) e ao testador (na etapa só de docs, só ao revisor), e os hashes acima são os desse último commit. O que é só de docs/ ou só roteiro de tools/qa pode ficar com o Orquestrador: liste cada um aqui, com o hash e "conferido pelo Orquestrador no diff". Não existe "Testador substituído". -->

## Docs
<!-- roadmap.md marcado; a nota em docs/diario/AAAA-MM-DD-<slug>.md; decisoes.md se houve decisão. -->
