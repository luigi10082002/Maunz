# Contas a receber (módulo 4)

Mesma divisão dos outros módulos. O P1 (#37) traz as tabelas, o domínio (`Dominio/`, inclusive `ContaReceber`, que saiu de Pedidos) e as rotas `/api/v1/formas-pagamento` (papeleiro e financeiro).

- **Saldo (RN15, RN69):** `Saldo.De` calcula pelo pedido: recebimentos sem estorno menos devoluções.
- **Banco:** `recebimento` não se apaga e só aceita o estorno uma vez; `devolucao` só aceita inclusão. As duas regras são gatilhos criados na migração `ContasReceber`.
- **Formas:** as seis linhas nascem na migração, ativas e sem parcelamento; só o cartão de crédito passa de 1 parcela (até 24).
- **Recebimento (P2):** `POST /api/v1/cobrancas/{id}/recebimentos` com `Idempotency-Key`, numa transação com o pedido travado; coberto o sinal, o pedido vai a "Sinal pago" e o saldo vence na entrega. `GET /api/v1/pedidos/{id}/cobrancas` mostra o dinheiro do pedido.
- **Valor diferente:** pede `confirmarDiferenca` quando não é o que falta na cobrança (limitado ao saldo do pedido).
- **Termos (RN63):** `GET /api/v1/pedidos/{id}/termos` e `POST .../termos/aceite`; o cliente aceita, e o papeleiro só registra por cliente sem conta. A edição do texto vem no P5.
