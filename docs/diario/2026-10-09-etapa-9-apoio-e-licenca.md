# Etapa 9 — Apoio e licença (2026-10-09)

Migrada do `docs/08-roadmap-etapas.md` em 2026-11-02, sem reescrever.

_Andamento (2026-10-09):_
- _9.1: `PitWall.Licensing` com a chave (Luhn mod 32), o `.pwlic` (payload em base64 + Ed25519 via BouncyCastle) e o `LicenseService`. Testado: licença adulterada em 1 byte é inválida, licença de outro PC não vale, 4º PC recebe o limite com a lista, desativar sem internet mantém a licença. Formato e contrato no `docs/07`. A chave pública de produção fica vazia até o lançamento; builds Debug aceitam a de desenvolvimento (privada em `%LOCALAPPDATA%\PitWallHUD-dev`). `tools/LicenseTool` gera o par e emite licenças de teste._
- _9.2: tela completa. Sem cotação de câmbio online: a regra de internet do projeto não inclui câmbio, então a estimativa diz que é cobrado em dólar e o banco converte (com IOF, no Brasil). O botão do Ko-fi fica "Em breve" até o endereço existir (`AppLinks.Kofi`)._
- _9.3: `/activate`, `/release`, `/claim` (e o `/wall` da 8.4) no `PitWall.Online`. `tools/FakeSupportServer` imita os endpoints; ativar, liberar outro PC, desativar e ativar por arquivo foram conferidos na tela contra ele._
- _9.4: `IsSupporter` vem da licença: perfis ilimitados, backup automático, cores extras, canal beta, selo "Apoiador ♥", troca de perfil por carro (nova: "+ Carro atual" em Gerenciar perfis; troca quando o carro muda) e o lembrete mensal de apoio só na versão gratuita (ao abrir, nunca com o jogo aberto, desligável). Os extras de overlay de apoiador ainda são "Em breve" (2.6, 5.4); 6.2 e 6.3 ficaram prontos em 2026-10-09._
