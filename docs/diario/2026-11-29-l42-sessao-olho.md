# L.42, a sessão "para o olho" (2026-11-29)

## Estado final
- Nota nova que complementa a [lista da L.42](2026-11-28-l42-lista-olho.md) (aquela é de outra branch e não foi editada; a numeração é a mesma). Só docs, branch `etapa/l42-sessao-olho`.
- Sessão de 29/11/2026, conduzida pelo Orquestrador com o "pode rodar" do Guilherme, no app Debug compilado da main `95def81` às 15:36. Sempre numa pasta de dados temporária nova, com as quatro variáveis (`PITWALL_DATA_DIR`, `PITWALL_API_URL`, `PITWALL_UPDATE_URL`, `PITWALL_SDK_SUFFIX`), iRacing fechado e Smart App Control desligado; cada pasta apagada no fim.
- Dos 28 itens de tela para olhar: 12 olhados e OK (A.1 a A.5, C.1 a C.4, D.1, E.1, E.2), 4 dispensados por decisão do Guilherme (A.6, D.2, D.3, E.4; o Orquestrador propôs "Recomendo dispensar os quatro… Para aceitar os quatro, escreva 'recomendado'" e ele respondeu por escrito, em 29/11/2026: "recomendados") e 12 faltam (B.1, B.2, B.4, F.1, F.2, F.3, G.1 a G.5 e G.7). Dos 6 passos manuais da sessão (H.1 a H.6), os 6 estão feitos e OK. O H.7 é da L.1.
- 2 achados, que viram propostas de ajuste (decisão do Guilherme depois): o seletor de perfil não é alcançado pelo Tab (achado em A.1); o aviso "Relatório salvo" fica no topo da Ajuda e é preciso rolar para ver (achado em H.5).
- 1 correção da lista: o atalho global fica em Overlays › "Atalhos globais" (`src/PitWall.App/Pages/OverlaysPage.xaml:234`) e em cada overlay › "Quando aparece" › "Atalho para ligar e desligar" (`src/PitWall.App/Pages/Config/WhenSection.xaml:149`), não em "Configurações › atalho" (A.4).
- Já fechados antes desta sessão: G.6 (27/11, pelo Guilherme) e B.3 (ensaio da L.41).

## Como foi
- **Rodada 1, app gratuito:** A.1 a A.5, C.1, C.2, C.4, E.1. O E.2 passou para a rodada 2: a "Cor de destaque" fora do laranja é de apoiador (`Settings.AccentDesc`).
- **Rodada 2, apoiador de teste** (licença do `LicenseTool issue`, chave de desenvolvimento só pelo caminho, nunca lida; o log mostrou "Licença: apoiador"): C.3, D.1, E.2, H.2, H.4, H.5, H.6.
- **Rodada 3, gratuito**, com os arquivos do `backup-profiles-updates.ps1 -Case backup-files` (4 perfis) e três `.pwlic` de teste gerados pelo Orquestrador (o certo, um com `--machine` de outro PC e uma cópia do certo com um caractere do `payload` trocado): H.1 e H.3.
- No H.5, o Orquestrador abriu o `.zip` e conferiu: tem `info.txt`, `settings.json`, o perfil e o log do dia; não tem `license.pwlic`, nem chave `PWHD-`, nem o nome digitado na introdução, nem o usuário do Windows.

## Resultado, item a item (mesma numeração da lista)

### A. Moldura e navegação
| # | Resultado |
|---|---|
| A.1 | OK no critério do item (pelo mouse: o menu abre, Esc fecha e o foco volta ao seletor; e no tema claro). **Achado** (fora do critério): o seletor de perfil não é alcançado pelo teclado (Tab). |
| A.2 | OK |
| A.3 | OK |
| A.4 | OK: a gravação do atalho para ao clicar na bandeja. Correção da lista: o atalho fica em Overlays › "Atalhos globais" (`OverlaysPage.xaml:234`) e em cada overlay › "Quando aparece" › "Atalho para ligar e desligar" (`WhenSection.xaml:149`). |
| A.5 | OK |
| A.6 | dispensado (decisão do Guilherme de 29/11, "recomendados"): o caso grave está OK e a dica comum é a do WPF (`2026-11-28-l42-lista-olho.md:140`) |

### B. Atualização
| # | Resultado |
|---|---|
| B.1 | falta (proposta do Orquestrador: pelas fotos do `backup-profiles-updates.ps1 -Case update-unsigned` e `update-badsig`; sem decisão ainda) |
| B.2 | falta (mesma proposta de B.1) |
| B.3 | já fechado antes: roteiro e ensaio do Sandbox (L.41) |
| B.4 | falta (proposta: conferir na release, com a página de verdade; sem decisão ainda) |

### C. Apoiador e selos
| # | Resultado |
|---|---|
| C.1 | OK |
| C.2 | OK |
| C.3 | OK (como apoiador de teste) |
| C.4 | OK |

### D. Ativação e Tabelas
| # | Resultado |
|---|---|
| D.1 | OK (como apoiador de teste) |
| D.2 | dispensado (decisão do Guilherme de 29/11, "recomendados"): sem foto antiga; o C.1 já olha a grade atual (`2026-11-28-l42-lista-olho.md:141`) |
| D.3 | dispensado (decisão do Guilherme de 29/11, "recomendados"): coberto por teste e conferido na corrida da L.1 (`:143`) |

### E. Tema claro
| # | Resultado |
|---|---|
| E.1 | OK |
| E.2 | OK (como apoiador de teste, com o acento trocado) |
| E.3 | repete o A.1: OK no claro |
| E.4 | dispensado (decisão do Guilherme de 29/11, "recomendados"): provado por teste e por foto (`:142`) |

### F. Faixas de armazenamento
| # | Resultado |
|---|---|
| F.1 | falta (proposta: pelos casos do `storage-notices.ps1`; sem decisão ainda) |
| F.2 | falta (passo manual; sem decisão ainda) |
| F.3 | falta (proposta: pelos casos do `storage-notices.ps1`; sem decisão ainda) |

### G. Escala e arrasto
| # | Resultado |
|---|---|
| G.1 | falta (sessão própria com o `set-scale.ps1`) |
| G.2 | falta (idem) |
| G.3 | falta (idem) |
| G.4 | falta (idem) |
| G.5 | falta (idem) |
| G.6 | já conferido pelo Guilherme em 27/11 (`2026-11-27-l34-escala.md:590-593`) |
| G.7 | falta (sessão própria com o `set-scale.ps1`) |

### H. Passos manuais
| # | Resultado |
|---|---|
| H.1 | OK (ativação por arquivo: os três `.pwlic`) |
| H.2 | OK |
| H.3 | OK |
| H.4 | OK |
| H.5 | OK. **Achado:** o aviso "Relatório salvo" aparece no topo da Ajuda e é preciso rolar para ver. Conteúdo do `.zip` conferido (acima). |
| H.6 | OK ("parece ok", nas palavras do Guilherme) |
| H.7 | não é desta sessão: é da L.1 (corrida de conferência) |

## Contagem
- Itens de tela: 31 linhas; 28 para olhar. Olhados e OK: 12 (A.1 a A.5, C.1 a C.4, D.1, E.1, E.2). Dispensados: 4 (A.6, D.2, D.3, E.4). Faltam: 12 (B.1, B.2, B.4; F.1, F.2, F.3; G.1 a G.5 e G.7). 12 + 4 + 12 = 28. Fora dos 28: E.3 (repete A.1), B.3 e G.6 (fechados antes).
- Passos manuais: 6 feitos e OK (H.1 a H.6); o H.7 fica na L.1.
- Achados: 2 (A.1 no Tab; H.5 "Relatório salvo" fora da vista). Nenhum foi corrigido na sessão.

## O que falta
- B (atualização), F (faixas de armazenamento) e G (escala, numa sessão própria com `tools/qa/set-scale.ps1`, 1920×1080 a 125 % e 150 %, voltando a 100 % no fim): o Guilherme ainda não decidiu se B.1, B.2, F.1 e F.3 vão pelas fotos dos roteiros, se B.4 é conferido na release e se F.2 é manual.
- Os dois achados esperam a decisão dele (ajuste ou etapa).
