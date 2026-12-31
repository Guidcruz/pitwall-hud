# Decisões da auditoria na tabela (2026-11-03)

Ajuste de documentação (`ajuste/decisoes-auditoria`), a partir da decisão 16 da auditoria geral de 2026-11-02 e do
"tudo como recomendado" do Guilherme. Só `docs/decisoes.md` e esta nota.

- **Seis porquês em branco preenchidos.** Um veio de fonte: o e-mail da chave sem `.pwlic` (`docs/13` §8, "um `.pwlic`
  sem `machineId` vale em qualquer PC e poderia ser repassado"). Cinco são **propostas** (leitura razoável do que está
  escrito, sem fonte direta): atualizações pelo repositório público, caminho leve, corrida de conferência aberta pelo
  Claude, escritor e testador em Sonnet e notas sem espanhol. O Guilherme confere no diff antes do merge.
- **Caminho leve:** a lista do que ele não toca saiu da linha; a fonte é `.claude/skills/ajuste/SKILL.md`.
- **Seis decisões antigas registradas** (achado A6), com data e porquê tirados dos docs: arquivo único não adotado
  (2026-10-10), corrida de exemplo no modo edição, logos embutidas e apoio sem reembolso (2026-10-09), Inputs separado
  em partes e Delta com terços (2026-10-24).
- **Doze decisões da auditoria de 2026-11-02** (regra 6 medível, meta de CPU por núcleo, exceção dos catálogos no
  conector, feedback pelo `Redactor`, ok na mensagem do merge etc.). As ainda não feitas dizem "A fazer" na última
  coluna.
- **Conferência no diff:** o trecho sem fonte da linha do Inputs separado ("sem cartão nem atalho próprios") foi trocado
  pelo texto do `docs/01` (posição e escala próprias; liga, desliga e segue o "Mostrar em" e a opacidade do Inputs), e o
  Guilherme confirmou os seis porquês como estão.
