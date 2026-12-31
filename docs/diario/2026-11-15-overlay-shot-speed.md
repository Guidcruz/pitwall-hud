# Fotos de overlay em velocidade e o `-MapJson` sem aspas (2026-11-15)

Branch `ajuste/overlay-shot-speed`. Só roteiros de teste (`tools/qa`); nada do app mudou.

## Por quê
- O teste na tela de hoje não chegou à caixa de pit do Combustível em 4 min: o `overlay-shot.ps1` rodava o simulador
  sempre em tempo real, e a caixa só aparece depois de algumas voltas válidas (o Delta também precisa de uma volta de
  referência).
- O `map-shot.ps1 -MapJson`, chamado de dentro do PowerShell 5.1 por `powershell -File`, perdeu as aspas duplas três
  vezes: o app recebeu um JSON inválido, criou um perfil novo sem o Mapa e o roteiro disse "overlay map não encontrado".

## O que mudou
- `overlay-shot.ps1` ganhou `-Speed` (padrão 1, o comportamento de antes), repassado ao `SdkSimulator` com
  `InvariantCulture`, como no `map-shot.ps1`. No simulador, o 1º argumento é a duração em segundos de relógio
  (`Stopwatch`) e o 2º a velocidade (cada quadro avança `velocidade / 60` s de sessão). Por isso o `$Wait + 60` de
  antes já cobre a foto em qualquer velocidade e ficou como estava. A bandeirada vem aos 2700 s de sessão: a 10×, com
  270 s de relógio.
- `tools/qa/README.md`: o `-Speed` na linha do roteiro e uma dica sobre as aspas: no PowerShell 5.1, cada aspa dupla
  vai com barra (`'\"view\": \"NextTurns\"'`); pelo Git Bash, as aspas simples bastam.

## Pendente
- A dica das aspas segue o comportamento conhecido do PowerShell 5.1 (ele não escapa as aspas de dentro ao montar a
  linha de comando do processo filho). Não foi confirmada aqui: o hook barrou as chamadas de teste (um `.ps1` que só
  imprimia o argumento recebido) pela regra "nome de programa montado com aspas". Falta o Guilherme rodar o comando de
  conferência.
