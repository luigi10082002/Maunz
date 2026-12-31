# S8 · Estoque de insumos (etapa 7, módulo 6)

Rascunho de planejamento, 26/12/2026. Só servidor. Recomendações aceitas pelo usuário: **Definidas em 26/12/2026**.

## 1. Objetivo e escopo

Saldo confiável por insumo, que bata com a contagem física.

**Entra:** saldo e extrato, saídas manuais (perda, uso), sobras, estorno de movimento, inventário, estoque baixo.
**Fora:** baixa automática da produção (S9), lote e validade, vários locais, itens prontos (RF74), telas.

## 2. Itens do documento

- **RF:** 61, 66. **RN:** 45, 46, 66 (Definida). **RNF:** 05. **CA:** 48, 59. UC18 (cadastro). Não há UC, RN nem CA próprios de estoque no documento.

Itens novos, **Definidos** em 26/12/2026 e registrados no documento 1.39:

- UC21: movimentar e conferir o estoque.
- RN82: saldo = soma dos movimentos; nunca é editado. Correção é outro movimento.
- RN83: saída manual não deixa o saldo negativo; a baixa de produção (S9) pode, com alerta, porque indica erro de contagem.
- RN84: estoque baixo = saldo < mínimo.
- RN85: ajuste e perda exigem motivo.

## 3. Modelo de dados

Migração `Estoque`, sobre a `movimento_estoque` da S7:

- Enum `tipo_movimento` ganha `saida_manual`, `perda`, `sobra`, `ajuste`, `estorno`, `saida_producao`. `ALTER TYPE ... ADD VALUE` não reverte: no `Down`, recriar o tipo.
- `movimento_estoque.estorna_id uuid REFERENCES movimento_estoque` (único parcial), `inventario_id`, `chave_idempotencia varchar(64) UNIQUE`.
- CHECKs de sinal: entrada e sobra > 0; saída e perda < 0; `perda`, `ajuste` e `estorno` com observação.
- `inventario(id, contado_em, observacao, criado_por, chave UNIQUE)` e `inventario_item(inventario_id, insumo_id, saldo_sistema, contado >= 0, PK)`.
- Sem tabela de saldo: somar com índice `(insumo_id) INCLUDE (quantidade)`; materializar só se medir lentidão.
- Carga inicial: feita pelo primeiro inventário.

## 4. Rotas

Papéis: papeleiro ou estoque.

| Método e caminho | Erros |
|---|---|
| GET `/api/v1/estoque?q=&baixo=&pagina=&tamanho=` | 403 |
| GET `/api/v1/estoque/{insumoId}/movimentos?de=&ate=&tipo=` | 404, 422 |
| POST `/api/v1/estoque/{insumoId}/movimentos` (`Idempotency-Key`; saída, perda, sobra) | 404; 409 chave; 422 `tipo`, `quantidade`, `observacao`; 503 |
| POST `/api/v1/estoque/movimentos/{id}/estorno` | 404, 409 já estornado, 422 `motivo` |
| POST `/api/v1/estoque/inventarios` (`Idempotency-Key`), GET `/{id}` | 409 saldo mudou desde a leitura, 422 `itens[i]` |

## 5. Pacotes

### P1 · Saldo, extrato e estoque baixo
`modulo:estoque`, `tipo:historia`.

- CA125: Dadas entradas e saídas, quando se consulta, então o saldo é a soma com 3 casas. Testes: `saldo_soma`, `sem_movimento_zero`, `extrato_paginado`, `filtro_baixo`, `cliente_403`.
- CA126: insumo excluído com saldo continua legível. Teste: `excluido_no_extrato`.
- CA190 e RN132 (Proposto): excluído aparece na lista só com saldo diferente de zero e nunca é baixo.

**P1 feito (31/12/2026, documento 1.54), Proposto:** módulo `Estoque` (a entidade `MovimentoEstoque` fica em Compras); migração `Estoque` com todo o modelo da seção 3; CHECKs comparam `tipo::text`; o `Down` recria o tipo e falha, sem perder dados, se houver movimento de tipo novo; a chave do inventário é a coluna `chave`.

### P2 · Saídas, perdas, sobras e estorno
`modulo:estoque`, `tipo:historia`. Trava a linha do insumo (`FOR UPDATE`) para conferir o saldo.

- CA127: Testes: `saida_maior_que_saldo_422`, `duas_saidas_simultaneas`, `perda_sem_motivo_422`, `idempotente`.
- CA128: Testes: `estorno_devolve_saldo`, `estorno_duas_vezes_409`, `entrada_de_compra_nao_estorna_por_aqui` (questão 3).

**P2 feito (31/12/2026, documento 1.55), Proposto:** RN133, RN134, CA191 e CA192. Entrada de compra, baixa de produção, estorno e estorno que negativaria o saldo dão 409; custo atual do insumo (no estorno, o do original); excluído aceita saída, perda e sobra. Migração `EstornoDeEstoque` (CHECK de estorno e motivo na saída manual). O P3 usa a mesma trava por insumo.

### P3 · Inventário
`modulo:estoque`, `tipo:historia`. Recebe o contado e o saldo visto, e grava só as diferenças como `ajuste`.

- CA129: Dada a contagem física, quando é enviada, então o saldo passa a ser igual a ela (pronto da etapa 7). Testes: `ajusta_diferencas`, `sem_diferenca_sem_movimento`, `saldo_mudou_409`, `contado_negativo_422`, `reflete_na_lista_de_compras`.

**P3 feito (31/12/2026, documento 1.56), Proposto:** RN135, RN136 e CA193 a CA195. `contadoEm` obrigatório (até 5 min no futuro), `observacao` opcional (ajuste sem ela grava "Inventário"), 1 a 1000 itens, insumo excluído pode ser contado, ajuste pelo custo atual na data do lançamento. A lista de compras só muda para insumo consumido por pedido ou com `incluirMinimo=true`. Sem migração. **Sprint 8 concluída no servidor**; telas no marco Front.

## 6. Integrações

S7 (entradas, lista de compras), S9 (`saida_producao`), Cadastros (mínimo, unidade; bloquear troca de unidade com movimento), S11 (estoque baixo).

## 7. Telas (marco Front)

Lista de saldo com destaque do baixo, extrato, registrar saída, perda ou sobra, contagem de inventário pensada para o celular.

## 8. Questões

1. **Definido em 26/12/2026:** a sobra volta ao estoque como entrada do mesmo insumo (RN66), sem cadastro de retalho.
2. **Definido em 26/12/2026:** sim, com alerta (RN83). (Pergunta: Saldo negativo na produção é aceitável?)
3. **Definido em 26/12/2026:** tratar como saída com motivo. (Pergunta: Devolução ao fornecedor acontece?)
4. **Em aberto:** De quanto em quanto tempo contam o estoque?

## 9. Riscos

- Saldo errado por concorrência: trava por insumo, sempre na mesma ordem (evita impasse).
- Consumo de ficha diferente do real (elástico, papel): acompanhar os ajustes e corrigir a ficha.
- Migração de enum: testar `Down` em banco real.
