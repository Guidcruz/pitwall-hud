# Migração para o .NET 10 (2026-10-09)

Migrada do `docs/08-roadmap-etapas.md` em 2026-11-02, sem reescrever.

- _Migração para o .NET 10 (2026-10-09), porque o suporte do .NET 8 acaba em 10/11/2026 e o app leva o runtime junto: todos os projetos em `net10.0`/`net10.0-windows`, `Microsoft.Extensions.Logging.Abstractions` 10.0.12 e `Serilog.Extensions.Logging` 10.0.0. Sem avisos (dois esperados silenciados: WFO0003, o DPI no manifesto que o WPF pede; SYSLIB0057, ler o certificado de um .exe assinado não tem substituto). Mesmo desempenho: CPU 0,25–0,56% e memória 62–73 MB com os 8 overlays; publicação autocontida com o runtime 10.0.12 (zip de 70 MB)._
