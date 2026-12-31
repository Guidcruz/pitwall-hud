# Textos do site (PitWall HUD)

O site fica no projeto `simracing-tools-web` (estático, sem servidor). Esta pasta guarda a página do PitWall HUD
para ele, nos três idiomas do app. O pt-BR é o original; en e es são traduções dele. Ao mudar um, mude os três.

| Arquivo | Página | Situação |
|---|---|---|
| `pt-BR/pitwall-hud.md`, `en/pitwall-hud.md`, `es/pitwall-hud.md` | Página do projeto | O site já tem a dele. Serve de referência. |

A Privacidade e os Termos de uso moram só no site (`simracing-tools-web`, GR-020.4): o app não guarda nada seu em
servidor, e o código é aberto (GPL-3.0 ou posterior). Os textos que viviam aqui saíram para não ficarem duplicados.

## Marcadores
O site não escreve nome, domínio nem e-mails à mão: lê do `content/brand.json`. Os marcadores entre colchetes viram:

- `[e-mail de contato]` → `emails.contact`;
- `[link do Ko-fi]` → `kofi` (https://ko-fi.com/guilhermecruz);
- `[link de download]` → o `download` do PitWall em `content/apps-meta.json` (GitHub Releases), quando houver;
- `[link do código-fonte]` → https://github.com/Guidcruz/pitwall-hud;
- `[link das issues]` → https://github.com/Guidcruz/pitwall-hud/issues.

No app, os endereços ficam em `src/PitWall.Online/AppLinks.cs` (`Repository`, `NewIssue`, `Kofi`, e `SitePageFor`, que abre a Privacidade e os Termos do site no idioma do app).
