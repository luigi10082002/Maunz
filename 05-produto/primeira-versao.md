# Primeira versão

Atualizado em 16/12/2026. Substitui o rascunho em que a papelaria enviava a arte pronta e o cliente só aprovava por link.

## Conceito

A papelaria cadastra **modelos** já montados e define o que pode mudar. O cliente entra na conta dele, abre um pedido, escolhe um modelo, personaliza dentro do permitido ou mantém como está, vê em 3D e envia.

## Estrutura

| Conceito | O que é | Exemplo |
|---|---|---|
| Modelo | Peça montada, com medidas definidas | Caderno A5 capa dura |
| Parte | Componente do modelo | Capa, lombada, miolo, elástico |
| Opção | Alternativa cadastrada para a parte | Elástico preto, rosa ou sem elástico |
| Permissão | O que o cliente pode fazer com a parte | Fixa, escolher da lista ou livre |
| Pedido | Modelo mais as escolhas do cliente | Caderno A5, capa azul, nome "Ana" |

### Permissões por parte

- **Fixa:** o cliente vê, mas não altera.
- **Lista:** troca por opções que a papelaria cadastrou.
- **Livre:** preenche texto, foto ou cor, com limites definidos pela papelaria.

## Fluxo do cliente

1. Entra com login e senha.
2. Abre um novo pedido e escolhe um modelo.
3. Vê a peça montada em 3D.
4. Personaliza o que for permitido ou segue sem alterar.
5. Confere o resumo e envia.
6. Acompanha a situação do pedido.

## Fluxo da papelaria

1. Cadastra modelos, partes, opções e permissões.
2. Recebe o pedido com a ficha completa para produção.
3. Aceita ou devolve com comentário. Ao aceitar, o pedido fica fechado.
4. Aceita ou nega alterações pedidas depois disso (ver `regras-de-alteracao.md`).
5. Atualiza a situação: enviado, aguardando sinal, sinal pago, em produção, pronto, entregue.

## Regras importantes

- **Lombada calculada:** depende do número de folhas, da espessura do papel e da capa. Se o cliente trocar o miolo, a lombada muda junto.
- **Combinações incompatíveis:** certas opções podem não funcionar juntas; a papelaria precisa poder bloqueá-las.
- **Pedido congelado:** o pedido guarda uma cópia das escolhas. Mudanças posteriores no modelo não o alteram.
- **Opção indisponível:** pode ser desativada sem apagar pedidos antigos.
- **Aviso de fidelidade:** cor e textura podem variar na peça impressa.

## Ordem de construção (proposta)

1. Um modelo de caderno em 3D, com troca de capa, cor e elástico. Serve para mostrar à papelaria.
2. Contas, pedidos e painel da papelaria.
3. Cadastro de modelos, opções e permissões pela própria papelaria.
4. Nome e foto do cliente aplicados na peça (ver `cores-e-imagens.md`).
5. Outras peças, carteirinha de vacinação e insumos.

## Perguntas para a papelaria

1. Quais são os 3 cadernos mais vendidos, com medidas, folhas, gramatura e tipo de capa?
2. O que o cliente pode trocar em cada um? O que nunca pode?
3. Quais combinações não funcionam na produção?
4. Que opções mudam o preço?
5. O cliente cria a própria conta ou a papelaria cadastra?
6. Que informações a ficha de produção precisa ter?
