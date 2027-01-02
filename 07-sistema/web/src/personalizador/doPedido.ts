import type { Modelo, Pedido } from '../api/cliente'

/** O modelo com as medidas, o papel e a aparência que o item guardou; o que não foi copiado vem do catálogo. */
export function modeloDoPedido(modelo: Modelo, item: Pedido['itens'][number]): Modelo {
  const copiados = new Map(item.opcoes.filter((o) => o.valor != null).map((o) => [o.opcaoId, o.valor]))
  return {
    ...modelo,
    // Resposta sem a cópia (API anterior, em cache) também cai no catálogo.
    medidas: item.medidas ?? modelo.medidas,
    papel: { ...modelo.papel, espessuraFolhaMm: item.espessuraFolhaMm ?? modelo.papel.espessuraFolhaMm },
    partes: modelo.partes.map((p) => ({ ...p, opcoes: p.opcoes.map((o) => (copiados.has(o.id) ? { ...o, valor: copiados.get(o.id) } : o)) })),
  }
}
