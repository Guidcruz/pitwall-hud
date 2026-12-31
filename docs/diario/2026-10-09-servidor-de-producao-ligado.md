# Servidor de produção ligado (2026-10-09)

Migrada do `docs/08-roadmap-etapas.md` em 2026-11-02, sem reescrever.

- _Servidor de produção ligado (2026-10-09), com a Etapa F do site no ar (sem lançar): `AppLinks.Api` aponta para o Supabase e `TrustedKeys.Production` tem a pública do servidor (travada por teste). Conferido: `/wall`, `/activate`, `/release` e `/claim` respondem como o docs/13; no app, uma chave inexistente dá "Chave não encontrada" e o mural vem do servidor. Teste cruzado do lado do site: licença de produção → `inspect` = Valid. Testes locais de ativação e feedback usam o `FakeSupportServer` via `PITWALL_API_URL`._
