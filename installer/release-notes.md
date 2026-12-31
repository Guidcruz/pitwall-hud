<!--
  Modelo das notas de cada release no GitHub. O build/publish.ps1 troca {{FILE}} e {{SHA256}} e grava
  artifacts\PitWallHUD-<versão>-notas.md. Antes de publicar, escrever o que mudou no lugar indicado e apagar este
  comentário. Cada parágrafo numa linha só: nas releases, o GitHub mostra cada quebra de linha.
-->
## O que mudou

Primeira versão pública do PitWall HUD: overlays leves por cima do iRacing, para quem corre. É tudo grátis e o código é aberto.

**Os 9 overlays**

- **Standings**: a classificação, com o ±iR estimado, stint, pneus e status de cada piloto.
- **Relative**: quem está logo à frente e logo atrás, com o gap.
- **Inputs**: acelerador, freio, embreagem e volante ao vivo.
- **Combustível**: consumo, voltas restantes e quanto abastecer.
- **Sessão e clima**: a pista, as temperaturas (com a tendência da pista), o vento e a chuva.
- **Delta**: a diferença para a sua melhor volta, ao vivo.
- **Radar**: avisa dos carros ao lado e chegando, para não bater.
- **Mapa da pista**: as próximas curvas, girando com o seu carro (o padrão), ou a pista inteira com os carros.
- **Setores**: seus tempos de cada setor contra os seus melhores e os mais rápidos da sua classe, com a volta ideal.

**Para montar do seu jeito**

- **Modo edição** (Ctrl+Shift+E): arraste e redimensione cada overlay sobre o jogo. Na corrida eles ficam por cima sem pegar o clique do mouse.
- **Mostrar em**: cada overlay aparece só no Treino, na Quali e/ou na Corrida, como você marcar.
- **Perfis**: guarde configurações diferentes, sem limite, e deixe o app trocar de perfil sozinho pelo carro.
- **Tamanho dos overlays**: um perfil novo já nasce na escala certa para a altura da sua tela.
- **Backup, exportar e importar** os seus perfis e configurações, com backup automático se você quiser.
- **Idiomas**: português, inglês e espanhol, escolhidos pelo idioma do Windows (dá para trocar à mão).
- **Atualizações pelo próprio app**, fora das corridas (Sobre → Atualizar automaticamente).

**Grátis e código aberto**

- Todos os overlays e todos os recursos são de todos: sem versão paga, sem chave de licença nem ativação, sem conta e sem cadastro. Estratégia e planejador do Combustível, as 5 cores de destaque e o canal Beta também.
- O app só fala com a internet para buscar atualizações no GitHub. Não envia telemetria nem dados seus, e não guarda nada seu em servidor.
- O código está aberto, sob a licença GPL-3.0 ou posterior: https://github.com/Guidcruz/pitwall-hud (o botão "Código-fonte" do Sobre abre a página).
- Achou um problema ou tem uma ideia? A Ajuda tem "Reportar um problema" e "Sugerir um recurso", que abrem uma issue no GitHub (dá para anexar o relatório de diagnóstico, que não leva dados pessoais).
- Quem quiser pode doar no Ko-fi (https://ko-fi.com/guilhermecruz). Doar é gratidão: não libera nada.

**Ainda a conferir no jogo**

O app foi pensado para estas situações, mas elas ainda não foram vistas numa sessão real do iRacing.

- **Chuva**: o pneu de chuva nas tabelas.
- **Bandeira amarela**: a média de combustível sem as voltas sob amarela (vista só no simulador de testes).
- **Corrida de equipe**: os nomes, a troca de piloto e o Inputs e o Radar sumindo quando outro piloto dirige (visto só no simulador de testes).
- **Sessão hospedada e de liga**: o reconhecimento da série (é por ela que o Combustível lembra a parada obrigatória).
- **±iR**: o ganho de iRating estimado contra o resultado oficial (contra a IA ele não aparece).

## Como instalar

Baixe o **{{FILE}}** abaixo, em *Assets*. Se o navegador avisar que o arquivo não é baixado com frequência, escolha **Manter**. Se aparecer **"O Windows protegeu o computador"**, clique em **Mais informações** → **Executar assim mesmo**: o app é gratuito e não tem certificado de assinatura pago, e o aviso não quer dizer que o Windows achou algo de errado no arquivo. [Mais detalhes](https://github.com/Guidcruz/pitwall-hud#como-instalar)

Se o Windows bloquear sem a opção "Executar assim mesmo", ou o app instalado não abrir com o aviso "Parte deste aplicativo foi bloqueado", é o Controle Inteligente de Aplicativos: [veja como desligar](https://github.com/Guidcruz/pitwall-hud#bloqueado-sem-executar-assim-mesmo).

Quem já usa o PitWall HUD recebe esta versão pelo próprio app (Sobre → Atualizações).

SHA-256 de `{{FILE}}`: `{{SHA256}}`

---

**How to install:** download **{{FILE}}** below, under *Assets*. If your browser says the file isn't commonly downloaded, choose **Keep**. If **"Windows protected your PC"** shows up, click **More info** → **Run anyway**: the app is free and has no paid code-signing certificate. [Details](https://github.com/Guidcruz/pitwall-hud#how-to-install)

If Windows blocks it with no "Run anyway", or the installed app won't open and says "Part of this app has been blocked", that's Smart App Control: [how to turn it off](https://github.com/Guidcruz/pitwall-hud#how-to-install).

If you already use PitWall HUD, the app updates itself (About → Updates).
