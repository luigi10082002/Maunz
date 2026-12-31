# S7 · Compras (etapa 6, módulo 5)

Rascunho de planejamento, 26/12/2026. Só servidor. Recomendações aceitas pelo usuário: **Definidas em 26/12/2026**.

## 1. Objetivo e escopo

Dizer o que comprar para os pedidos com sinal pago, registrar o pedido ao fornecedor e o recebimento, que dá entrada no estoque.

**Entra:** embalagem de compra, lista de compras, pedido ao fornecedor, recebimento total ou parcial, entrada no estoque (livro mínimo), alerta de compra no cancelamento e na alteração.
**Fora:** envio automático ao fornecedor, cotação, nota fiscal, contas a pagar (S10), saídas e inventário (S8), telas.

## 2. Itens do documento

- **RF:** 61, 64, 65. **RN:** 13, 39, 43, 45, 46, 49. **UC:** 10 (alerta de compra), 15, 18. **CA:** 41, 42 (agora com a compra real), 59, 63.

Itens novos, **Definidos** em 26/12/2026 e registrados no documento 1.39:

- UC20: montar a compra e registrar o recebimento.
- RN77: necessidade por insumo = consumo gravado (`item_consumo`) da versão vigente dos pedidos em "Sinal pago" e "Em produção" sem baixa − saldo − a receber de compras abertas; opção de somar o estoque mínimo. "Aguardando sinal" aparece só como previsão, separado (RN13).
- RN78: a quantidade a comprar arredonda para cima em embalagens do fornecedor.
- RN79: compra enviada não muda itens; cancela-se o que falta receber.
- RN80: o recebimento atualiza `ultimo_custo` do fornecedor e `custo_unitario` do insumo (último custo). Custos já gravados em pedidos não mudam.
- RN81: compra para pedidos ou reposição, manual e sem vínculo inclusive antes do sinal, com atalho para compra já recebida.

## 3. Modelo de dados

Migração `Compras`:

- `insumo_fornecedor.quantidade_por_embalagem numeric(12,3) NOT NULL DEFAULT 1 CHECK (> 0)` (rolo de 10 m, resma de 500).
- Enum `status_compra` (`rascunho`, `enviada`, `recebida_parcial`, `recebida`, `cancelada`); enum `tipo_movimento` (`entrada_compra`; a S8 acrescenta os demais).
- `compra(id, numero identity, fornecedor_id FK, status, previsao date, observacao, enviada_em, rastro, versao)`; índices `(status, previsao)`, `(fornecedor_id)`.
- `compra_item(id, compra_id FK cascade, insumo_id FK, embalagens numeric(12,3)>0, quantidade_por_embalagem>0 (cópia), quantidade_total>0 na unidade do insumo, preco_total numeric(12,2)>=0, UNIQUE(compra_id, insumo_id))`.
- `compra_item_pedido(compra_item_id, pedido_id, quantidade>0, PK)`: quais pedidos a compra atende.
- `compra_recebimento(id, compra_id, recebido_em date, chave_idempotencia UNIQUE, criado_por, criado_em)`.
- `movimento_estoque(id, insumo_id FK, tipo, quantidade numeric(12,3) <> 0 com sinal, custo_unitario numeric(12,4)>=0, compra_recebimento_id, compra_item_id, observacao, criado_por, criado_em)`; somente inclusão (gatilho `somente_insercao`); índice `(insumo_id, criado_em)`; único `(compra_recebimento_id, compra_item_id)`.

## 4. Rotas

Papéis: papeleiro ou estoque (`papeleiro_ou_estoque` já existe).

| Método e caminho | Erros |
|---|---|
| GET `/api/v1/compras/necessidades?incluirMinimo=` (agrupado por fornecedor preferido) | 403 |
| GET `/api/v1/compras`, GET `/api/v1/compras/{id}` | 404 |
| POST `/api/v1/compras`, PUT `/{id}` (só rascunho) | 409 versão ou situação, 422 `fornecedorId`, `itens[i].*` |
| POST `/{id}/envio`, POST `/{id}/cancelamento` (`motivo`) | 409, 422 |
| POST `/{id}/recebimentos` (`Idempotency-Key`) | 404; 409 chave ou situação; 422 quantidade ≤ 0 ou acima do pendente sem `confirmarExcedente`; 503 |
| DELETE `/{id}` (rascunho) | 409 |

## 5. Pacotes

### P1 · Banco, domínio e embalagem
**Feito em 31/12/2026** (documento 1.50; RN123, CA178): migração `Compras`, domínio e embalagem, sem rotas de compra. PUT sem a embalagem mantém a gravada (vínculo novo = 1).

`modulo:compras`, `tipo:tarefa`. Tabelas, `Modulos/Compras`, campo de embalagem no `PUT /insumos/{id}/fornecedores`.

- CA119: Testes: `migracao_aplica_reverte`, `embalagem_zero_422`, `movimento_nao_altera_nem_apaga`, `put_fornecedores_mantem_contrato` (CA63).

### P2 · Lista de compras
**Feito em 31/12/2026** (documento 1.51; RN125, RN126, CA180, CA181, propostos): `GET /api/v1/compras/necessidades`, consulta EF em RepeatableRead, sem mudança de dados. A ratificar: rascunho não conta como a receber; excedente não gera pendência negativa; preferido excluído cai em `semFornecedor`; insumo excluído consumido aparece sem mínimo.

**Para a S8 e a S9:** "sem baixa" hoje é todo pedido em Sinal pago ou Em produção. A S9 (baixa ao iniciar, RN86) precisa tirar da lista o pedido já baixado, no mesmo cálculo (CA133). Até lá, pedido pronto ou entregue sai da lista e o consumo dele continua no saldo: a lista compra a menos. Lançar a saída manual (S8) antes do uso real; na implantação da S9, acertar por inventário os pedidos já em produção ou prontos.

`modulo:compras`, `tipo:historia`. Cálculo puro no domínio, consulta com Dapper se pesar.

- CA120: Dado dois pedidos com sinal pago e um aguardando sinal, quando se pede a lista, então somam só os dois e o terceiro vem como previsão. Testes: `soma_por_insumo`, `aguardando_so_previsao`, `cancelado_fora`, `versao_vigente_apos_alteracao`.
- CA121: saldo e compras abertas são descontados e a embalagem arredonda para cima. Testes: `desconta_saldo_e_transito`, `arredonda_embalagem`, `com_minimo`, `insumo_sem_fornecedor_listado`, `cliente_403`.

### P3 · Pedido ao fornecedor
`modulo:compras`, `tipo:historia`.

**Feito em 31/12/2026** (documento 1.52; RN127, RN128, CA182 a CA184, propostos): rotas de `/api/v1/compras`, sem mudança de dados. A ratificar: motivo do cancelamento em `observacao` ("Cancelada: ..."); sem vínculo, embalagem 1; só pedido em Sinal pago ou Em produção, também no PUT; ao menos um item; cancelar em rascunho, enviada ou parcial; soma ligada aos pedidos sem limite.

**Para o P4:** o recebimento precisa subir `compra.versao`, para concorrer com o cancelamento e a edição. No custo retido (CA42), ratear por pedido: `preco_total × quantidade ligada / maior(quantidade_total, soma ligada)`, para nunca passar do preço pago.

- CA122: Testes: `cria_201_com_pedidos_atendidos`, `editar_enviada_409`, `fornecedor_excluido_422`, `versao_antiga_409`, `cancelar_libera_necessidade`.

### P4 · Recebimento e entrada no estoque
**Feito em 31/12/2026** (documento 1.53; RN129 a RN131, CA185 a CA189, propostos): `POST /api/v1/compras/{id}/recebimentos`, `alertaCompra` na solicitação, devolução sugerida e troca de unidade bloqueada, sem mudança de dados. A ratificar: sem `versao` (trava e chave); `recebidoEm` obrigatório e não futuro; custo = preço / quantidade; preço 0 não muda o custo; não cria vínculo; sugestão = pago líquido − maior(custo comprado, retido); enviada conta inteira, cancelada só o recebido, rascunho nada; a unidade trava já no rascunho.

**Sprint 7 concluída no servidor.** Falta só o marco Front (seção 7), com o atalho de compra já recebida (criar, enviar e receber).

`modulo:compras`, `tipo:historia`. Trava a compra; grava recebimento, movimentos e custos; muda a situação.

- RN124 e CA179 (Proposto): bloquear, com 422 em `unidade`, a troca de unidade do insumo que já tem movimento ou item de compra (o item enviado já está na unidade antiga antes do primeiro movimento). Teste `unidade_com_movimento_422`.
- CA123: Dada uma compra vinda de um pedido aceito, quando é recebida, então o saldo sobe (critério de pronto da etapa 6). Testes: `fluxo_pedido_a_estoque`, `parcial_e_final`, `idempotente`, `simultaneo_um`, `excedente_confirmado`.
- CA124: Testes: `custo_atualizado`, `custo_do_pedido_antigo_igual` (CA39).
- CA42: Dado insumo comprado para o pedido, quando o cliente desiste, então a sugestão de devolução é o valor pago menos o custo comprado. Testes: `alerta_compra_na_solicitacao` (UC10), `sugestao_custo_retido`.

## 6. Integrações

Pedidos (`item_consumo`, situação, alerta na resposta da solicitação), Cadastros (insumo, fornecedor, prazo e condição), S5 (sinal pago; causa e custo da devolução), S8 (usa `movimento_estoque`), S10 (compra enviada ou recebida vira conta a pagar).

## 7. Telas (marco Front)

Lista do que comprar, compra (montar, enviar, texto para copiar ao WhatsApp), recebimento, embalagem no insumo, alerta de compra na avaliação de alteração.

## 8. Questões

1. **Em aberto:** em que embalagem cada insumo é comprado (vem da papelaria, questão 35).

**Definido em 26/12/2026:** a embalagem entra no cadastro já na S7, e a perda de corte é uma linha fixa na ficha técnica (RN81).
2. **Definido em 26/12/2026:** o último (simples). (Pergunta: O custo do insumo é o último ou a média?)
3. **Definido em 26/12/2026:** permitir os dois. (Pergunta: A papelaria compra para pedido específico ou para repor?)
4. **Definido em 26/12/2026:** permitir compra manual, sem vínculo ao pedido. (Pergunta: Compra antes do sinal (RN13) pode, por decisão do papeleiro?)
5. **Definido em 26/12/2026:** "registrar compra já recebida" como atalho (enviar e receber juntos). (Pergunta: Compras em loja ou internet, sem pedido prévio?)

## 9. Riscos

- Cadastro sem ficha técnica vigente gera lista vazia sem aviso: a resposta deve listar itens sem consumo.
- Unidade trocada no insumo depois de haver movimento corrompe o saldo: bloquear a troca de unidade (422).
- Sem S9, pedidos entregues não baixam o estoque: usar a saída manual da S8.
- Contar duas vezes (saldo e trânsito): testes do cálculo.
