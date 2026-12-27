# Contas a receber (módulo 4)

Mesma divisão dos outros módulos. O P1 (#37) traz as tabelas, o domínio (`Dominio/`, inclusive `ContaReceber`, que saiu de Pedidos) e as rotas `/api/v1/formas-pagamento` (papeleiro e financeiro).

- **Saldo (RN15, RN69):** `Saldo.De` calcula pelo pedido: recebimentos sem estorno menos devoluções.
- **Banco:** `recebimento` não se apaga e só aceita o estorno uma vez; `devolucao` só aceita inclusão. As duas regras são gatilhos criados na migração `ContasReceber`.
- **Formas:** as seis linhas nascem na migração, ativas e sem parcelamento; só o cartão de crédito passa de 1 parcela (até 24).
- **Termos:** `papelaria.texto_termos` existe; a edição e o aceite vêm no P5.
