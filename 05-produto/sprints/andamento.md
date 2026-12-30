# Andamento das sprints

Desde 30/12/2026 (ordem do usuário): as sprints seguem sem parar, com commit, push e PR por pacote; merge com o GitHub Actions verde e o QA de acordo. Dúvidas sem recomendação do arquiteto vão para [duvidas.md](duvidas.md). A revisão de cada sprint com o usuário fica anotada aqui, sem parar o trabalho.

## Revisões de sprint pendentes

(nenhuma ainda)

## Dívidas de teste

Lacunas apontadas pelo QA que não bloquearam o pacote:

- S5 P4: concorrência na rota de situação (duas mudanças simultâneas) e teste de 503 nela.
- S5 P3: duas devoluções com chaves diferentes que somam exatamente o líquido.

## Pacotes

| Sprint | Pacote | Issue | Situação | Commit |
|---|---|---|---|---|
| S5 | P1 · Banco e domínio | #37 | Pronto (merge em main, PR #42) | 06d3fbe |
| S5 | P2 · Recebimento e "Sinal pago" | #38 | Pronto (PR #43) | f3176e3 |
| S5 | P3 · Estorno e devolução | #39 | Pronto (PR #44) | c87d38c |
| S5 | P4 · Produção, pronto e entrega | #40 | Em revisão (PR) | |
| S5 | P5 · Cobranças, termos e lembrete | #41 | A fazer | |
