import type { ItemEntrada, Pedido } from '../api/cliente'

export type Item = Pedido['itens'][number]

/** O item como o servidor o recebe de volta; o preço ele calcula de novo. */
export const paraEntrada = (i: Item): ItemEntrada => ({
  id: i.id,
  modeloId: i.modeloId,
  quantidade: i.quantidade,
  opcoes: i.opcoes.filter((o) => !o.fixa).map((o) => o.opcaoId),
  personalizacao: i.personalizacao,
})
