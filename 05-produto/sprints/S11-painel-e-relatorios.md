# S11 · Painel e relatórios (etapa 10, módulo 9)

Rascunho de planejamento, 26/12/2026. Só servidor. Recomendações aceitas pelo usuário: **Definidas em 26/12/2026**.

## 1. Objetivo e escopo

A papelaria acompanha o mês por um painel.

**Entra:** painel de pendências, vendas e custo do mês, relatórios com exportação CSV.
**Fora:** editor de relatórios, envio por e-mail, BI externo, Redis (só se medir), telas.

## 2. Itens do documento

- **RF:** 69. **RNF:** 05. **RN:** 02, 15, 18, 39. Seções 2.6 (custo do produto pela ficha), 12.2 (Painel), 15.2 (como saber se deu certo). Sem UC, RN ou CA próprios.

Itens novos, **Definidos** em 26/12/2026 e registrados no documento 1.39:

- UC24: acompanhar o painel.
- RN68: detalhe da regra: `fechado_em` no fuso, sem cancelados, pelo total vigente.
- RN93: custo = soma do `item_consumo` (custo gravado); margem = total − custo, sem mão de obra.
- RN94: cada papel vê só os seus blocos (estoque não vê valores a receber).

## 3. Modelo de dados

Sem tabela nova. Possíveis índices, criados só com `EXPLAIN`: `pedido(fechado_em)`, `historico_status(para, criado_em)`. Sem views materializadas.

## 4. Rotas

| Método e caminho | Acesso | Erros |
|---|---|---|
| GET `/api/v1/painel` | papeleiro, financeiro, estoque (blocos por papel) | 403 |
| GET `/api/v1/relatorios/vendas?de=&ate=&agrupar=` | papeleiro, financeiro | 422 |
| GET `/api/v1/relatorios/pedidos?de=&ate=&situacao=` | papeleiro | 422 |
| GET `/api/v1/relatorios/consumo?de=&ate=` | papeleiro, estoque | 422 |

`formato=csv` em cada relatório. Período máximo de 366 dias. Só leitura, pelo EF Core em vez do Dapper previsto (**Proposto**, a confirmar).

## 5. Pacotes

### P1 · Painel
**Feito no servidor em 31/12/2026** (documento 1.64; RN157 a RN160, CA216 e CA217 propostos; índice `conta_receber(pedido_id)`).

`modulo:relatorios`, `tipo:historia`. Pedidos por situação, a avaliar, solicitações abertas, entregas próximas e atrasadas, a receber, a pagar, estoque baixo, vendas do mês. Reaproveitar os cálculos dos módulos.

- CA140: Testes: `numeros_batem_com_cenario`, `banco_vazio_zeros`, `blocos_por_papel`, `cliente_403`.
- CA141: com 5 mil pedidos, responde em até 500 ms. Teste: `painel_volume`.

### P2 · Vendas, custo e margem
**Feito no servidor em 31/12/2026** (documento 1.65; RN161 a RN163 e CA218 a CA220 propostos; consultas pelo EF Core; CSV fica para o P3; sem índice novo).

`modulo:relatorios`, `tipo:historia`.

- CA142: Testes: `vendas_do_mes_no_fuso`, `cancelado_fora`, `custo_do_aceite` (não muda com custo novo), `estorno_nao_altera_venda`.

### P3 · Relatórios de pedidos e consumo, CSV e indicadores
**Feito no servidor em 31/12/2026** (documento 1.66; RN164 a RN167 e CA221 a CA223 propostos; sem migração). Sprint 11 concluída no servidor.

`modulo:relatorios`, `tipo:historia`. Inclui alterações por pedido e prazo cumprido (15.2).

- CA143: Testes: `csv_utf8_com_separador_ptbr`, `csv_neutraliza_formula` (célula iniciada por `=`, `+`, `-`, `@`), `periodo_invalido_422`.

## 6. Integrações

Todos os módulos: Pedidos, S5, S7, S8, S9, S10.

## 7. Telas (marco Front)

Painel, relatórios com filtros (AG Grid) e exportação.

## 8. Questões

1. **Definido em 26/12/2026:** a venda do mês conta pelo aceite do pedido (RN68). O painel mostra também o entregue.
2. **Em aberto:** Que números a papelaria olha hoje? Começar por eles.
3. **Definido em 26/12/2026:** anotar a situação atual (15.2) antes de usar, para comparar.

## 9. Riscos

- Painel com número diferente da tela do módulo: uma só função por cálculo e teste cruzado.
- Consultas pesadas: medir antes de cachear.
- CSV com dado pessoal: só o necessário e restrito por papel.
- Prazo cumprido usa a entrega prevista vigente, já remarcada (RN165). **Definido em 31/12/2026:** não se guarda a primeira data prometida; a data se remarca conforme o sinal pago, o tempo do papeleiro e a compra dos insumos com o sinal.
