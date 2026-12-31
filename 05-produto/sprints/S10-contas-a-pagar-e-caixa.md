# S10 · Contas a pagar e caixa (etapa 9, módulo 8)

Rascunho de planejamento, 26/12/2026. Só servidor. Recomendações aceitas pelo usuário: **Definidas em 26/12/2026**.

## 1. Objetivo e escopo

Saber o que pagar e quanto há em caixa; o mês fecha com o banco.

**Entra:** despesas e contas das compras, parcelas, pagamento e estorno, lançamentos avulsos, fluxo de caixa realizado e previsto, taxa do cartão (se decidida).
**Fora:** conciliação automática, importação de extrato, boletos, contabilidade, folha, nota fiscal, telas.

## 2. Itens do documento

- **RF:** 68 (e 63 para o previsto). **RN:** 43, 45, 46, 47, 51. **Questão:** 29. Não há UC, RN nem CA próprios no documento.

Itens novos, **Definidos** em 26/12/2026 e registrados no documento 1.39:

- UC22: lançar e pagar conta. UC23: conferir o caixa do mês.
- RN90: compra recebida gera conta a pagar (vencimento informado, sugerido pela condição do fornecedor); sem duplicar.
- RN91: pagamento errado é estornado, nunca apagado (como RN43).
- RN92: caixa realizado = recebimentos − devoluções − pagamentos ± lançamentos avulsos; estornados não contam. Não se copia nada para uma tabela de caixa.

## 3. Modelo de dados

Migração `ContasPagar`:

- `categoria_despesa(id, nome único entre ativas, ativo)`.
- `conta_pagar(id, fornecedor_id FK nulo, compra_id FK nulo, categoria_id FK, descricao NOT NULL, parcela, total_parcelas, valor numeric(12,2)>0, vencimento date NOT NULL, cancelada_em, rastro, versao)`; `CHECK (parcela BETWEEN 1 AND total_parcelas)`; único `(compra_id, parcela) WHERE cancelada_em IS NULL`; índice `(vencimento) WHERE cancelada_em IS NULL`.
- `pagamento(id, conta_id FK, valor>0, forma FK forma_pagamento, pago_em date, chave UNIQUE, estornado_*, motivo_estorno)`, mesmo gatilho do `recebimento`.
- `lancamento_caixa(id, data, valor <> 0, descricao NOT NULL, categoria_id, chave UNIQUE, estorna_id)`: saldo inicial, aporte, retirada. Somente inclusão.
- P4: `forma_pagamento.taxa_percentual numeric(5,2) DEFAULT 0 CHECK (0..100)` e `recebimento.taxa numeric(12,2)` copiada no registro.

## 4. Rotas

Papéis: financeiro ou papeleiro (`papeleiro_ou_financeiro`, da S5).

| Método e caminho | Erros |
|---|---|
| GET, POST `/api/v1/categorias-despesa`; PATCH `/{id}` | 409 nome, 422 |
| GET `/api/v1/contas-pagar?situacao=&de=&ate=&fornecedorId=`; POST (com `parcelas`) | 422 |
| PATCH `/api/v1/contas-pagar/{id}`; POST `/{id}/cancelamento` | 404, 409 versão ou já paga, 422 |
| POST `/api/v1/contas-pagar/{id}/pagamentos` (`Idempotency-Key`) | 409, 422 acima do aberto |
| POST `/api/v1/pagamentos/{id}/estorno` | 404, 422 `motivo` |
| POST `/api/v1/caixa/lancamentos` (`Idempotency-Key`) | 409, 422 |
| GET `/api/v1/caixa?de=&ate=` e `/caixa/fluxo?ate=` | 422 período (máximo 366 dias) |

## 5. Pacotes

### P1 · Contas a pagar e despesas
**Feito em 31/12/2026** (documento 1.61; RN146 a RN150 e CA204 a CA207, propostos).

`modulo:financeiro`, `tipo:historia`.

- CA136: Testes: `despesa_201`, `parcelas_somam_o_total` (centavos na última), `vencimento_obrigatorio_422`, `cancelar_paga_409`, `estoque_403`.
- CA137: compra recebida gera conta uma só vez, também em recebimento parcial. Testes: `conta_da_compra`, `sem_duplicar`, `compra_cancelada_cancela_aberta`.

### P2 · Pagamento e estorno
**Feito em 31/12/2026** (documento 1.62; RN151, RN152 e CA208 a CA211, propostos).

`modulo:financeiro`, `tipo:historia`.

- CA138: Testes: `pagamento_parcial_e_total`, `idempotente`, `acima_do_aberto_422`, `estorno_reabre`, `banco_recusa_delete`.

### P3 · Caixa e fluxo
**Feito em 31/12/2026** (documento 1.63; RN153 a RN156 e CA212 a CA215, propostos). Sprint concluída com P1 a P3.

`modulo:financeiro`, `tipo:historia`. Consultas com SQL pelo EF Core (união das origens), no lugar do Dapper.

- CA139: Dado saldo inicial e movimentos no mês, quando se consulta, então o saldo final confere (pronto da etapa 9). Testes: `caixa_do_mes`, `estornado_fora`, `devolucao_sai`, `limites_de_data`, `fluxo_previsto_com_abertas`.

### P4 · Taxa do cartão (só se a questão 1 for "sim")
**No Backlog** até a questão 1 ser respondida.

`modulo:financeiro`, `tipo:historia`.

- CA sem código (só se a taxa for aceita): Testes: `taxa_copiada_no_recebimento`, `mudar_taxa_nao_altera_antigos`, `caixa_liquido`, `saldo_do_pedido_nao_muda`.

## 6. Integrações

S5 (`recebimento`, `devolucao`, formas), S7 (compra, fornecedor, condição de pagamento), S11 (a pagar e a receber), S6 (retenção de 5 anos).

## 7. Telas (marco Front)

Contas a pagar, lançar despesa, pagar e estornar, caixa do mês, fluxo, categorias, taxa nas formas de pagamento.

## 8. Questões

1. **Em aberto:** descontar a taxa do cartão no caixa (questão 29), e qual por parcela? Definido em 26/12/2026: se sim, um percentual por forma (P4).
2. **Definido em 26/12/2026:** um caixa só, sem separar gaveta e banco (RN67).
3. **Definido em 26/12/2026:** na data do recebimento registrado. (Pergunta: Cartão parcelado entra no caixa na venda ou mês a mês?)
4. **Em aberto:** Quais categorias de despesa usam?

## 9. Riscos

- "Fechar com o banco" depende de lançar tudo; sem isso, a diferença não se explica.
- Fechamento de mês não trava lançamentos retroativos: avaliar depois.
- Datas no fuso da papelaria.
