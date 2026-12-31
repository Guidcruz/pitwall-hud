# Feedback sem o nome no perfil (2026-11-14)

Etapa `etapa/feedback-sem-perfil`, vinda do achado 6 do eixo B da auditoria geral de 2026-11-02 (regra 3). Sem caixa
no roadmap; ligada na linha "Depois da auditoria de 2026-11-02". A decisão é a de `docs/decisoes.md`: "O feedback
passa o nome do perfil pelo `Redactor` e o formulário diz o que vai junto".

- **O problema:** o formulário de feedback mandava `Profile = _settings.Profile.Name`, o nome que a pessoa deu ao
  perfil, que pode ser o próprio nome ("Perfil do Guilherme"). O `Redactor` já tirava esse nome dos arquivos de perfil
  no .zip do diagnóstico, mas não do campo `profile`.
- **O conserto:** `Redactor.ForCurrentUser(userName)` (em `PitWall.Settings`) monta o redactor deste PC com o nome da
  introdução, o usuário do Windows e a pasta do usuário; o relatório de diagnóstico e o envio usam essa mesma função,
  então o jeito de criar o redactor fica num lugar só. `Redactor.ApplyToName(name)` passa um nome curto pelo redactor;
  nome nulo ou em branco vira nulo, e o campo não vai no JSON (o cliente já omite nulos). Nenhuma referência nova entre
  projetos: o App já usava o `Redactor` do Settings.
- **Testes:** `RedactorTests` (Settings.Tests) com o perfil com o nome da pessoa ("Guilherme" → `<nome>`, "Perfil do
  Guilherme", o sobrenome sozinho), com o usuário do Windows (→ `<usuario>`), perfis comuns ("GT3 Spa", "Padrão"),
  que saem iguais, nome do perfil nulo, vazio ou em branco (não vai), nome da introdução nulo ou vazio (o perfil sai
  igual) e o `ForCurrentUser` com o usuário e a pasta reais do PC. Antes da mudança os testes não compilavam (as duas
  funções não existiam); o ViewModel é WPF e não tem teste, mas só chama as duas funções.
- **Limite de palavra (da revisão):** o redactor usava `\b`, que trata `_` e dígitos como letra, e deixava passar
  "Guilherme_GT3", "Guilherme2", "GT3_Guilherme" e "joaosilva_spa"; o nome completo não tinha limite nenhum, e um
  nome curto ("Al") cortava "GT3 Albacete" em "GT3 <nome>bacete". Agora o nome completo, as partes do nome e o usuário
  do Windows usam um limite só de letras (`(?<!\p{L})…(?!\p{L})`); a pasta do usuário continua igual. Testes novos
  para esses casos, "GUILHERME" e "GUILHERME 2", "Cruzeiro" (com "Cruz" no nome) e a pasta nas três escritas.
  **Limite que fica:** o nome colado a outra palavra sem separador ("GuilhermeRacing") escapa, porque pegar isso
  apagaria "Cruz" dentro de "Cruzeiro".
- **O formulário diz o que vai junto:** `Help.Form.Privacy` ganhou a lista: versão do app, versão do Windows, idioma, nome do
  perfil (sem o seu nome), se é apoiador e um código anônimo do PC. `Help.Form.AttachDesc`, ao lado da caixa "Anexar
  relatório de diagnóstico", passou de "sem seu nome nem a chave" para "sem dados pessoais nem a chave". Nos três
  idiomas. No XAML os dois textos ficam num `TextBlock` com quebra de linha (o estilo `Hint` e o `TextWrapping` do
  anexo), então o texto mais longo só ocupa uma linha a mais; o layout não mudou.
- **Docs:** `docs/03` §5 (o formulário) lista o que vai junto; `docs/12` §4.7 diz que o `profile` sai redigido. O
  contrato (`docs/13`) não muda: o campo `profile` continua.
- **Verificação:** `dotnet build` com 0 avisos; `dotnet test` verde sem as variáveis e com as três no mesmo comando
  (pasta temporária nova fora do OneDrive, apagada no fim; porta 1; `-sim`). O app não foi aberto; o texto novo na
  tela fica para o testador ou a próxima rodada com janela.
