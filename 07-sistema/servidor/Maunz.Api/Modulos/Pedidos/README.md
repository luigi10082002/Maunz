# Pedidos (módulo 3)

Mesma divisão de `Usuarios`. O P1 (#17) traz as tabelas e o domínio (`Dominio/`); o P2 (#18), as rotas `/api/v1/pedidos` do papeleiro.

- **Rascunho (Proposto):** segue o catálogo atual até o envio. A leitura recalcula o preço e marca com `motivo` o item que não vale mais (fica fora do total). Cada gravação refaz a cópia e o preço dos itens que valem, na versão 1; o que não vale fica como está se vier com o `id` e sem mudança. Só o rascunho nunca enviado pode ser apagado (CA86).
- **Personalização:** por ora, `{ "versao_formato": 1, "quero_algo_diferente": "..." }`; o personalizador (P3) acrescenta o resto do Apêndice B.

- **Preço (RN02, RN56):** centavos arredondados em cada preço unitário e no ajuste, para longe do zero; o total soma os valores já arredondados.
