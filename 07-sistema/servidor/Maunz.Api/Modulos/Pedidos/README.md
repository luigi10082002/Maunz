# Pedidos (módulo 3)

Mesma divisão de `Usuarios`. O P1 (#17) traz as tabelas e o domínio (`Dominio/`), ainda sem rotas.

- **Preço (RN02, RN56):** centavos arredondados em cada preço unitário e no ajuste, para longe do zero; o total soma os valores já arredondados.
- **CA84** (preço enviado diferente do calculado) só se prova pela rota: o teste entra no P2, quando houver a gravação do pedido pela API. No P1, a montagem do item nem recebe preço.
