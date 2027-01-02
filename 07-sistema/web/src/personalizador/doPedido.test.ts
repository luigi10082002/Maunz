import { describe, expect, it } from 'vitest'
import type { Modelo, Pedido } from '../api/cliente'
import { modeloDoPedido } from './doPedido'

const opcao = (id: string, cor: string) => ({ id, nome: id, valor: { cor }, ativo: true, padrao: false })
const modelo = {
  medidas: { alturaCapaMm: 230, folhas: 96 },
  papel: { id: 'p', nome: 'Sulfite', gramatura: 90, espessuraFolhaMm: 0.2 },
  partes: [
    { id: 'e', codigo: 'elastico', opcoes: [opcao('azul', '#c0392b'), opcao('preto', '#000000')] },
    { id: 'c', codigo: 'capa', opcoes: [opcao('lisa', '#ffffff')] },
  ],
} as unknown as Modelo

const escolha = (parteCodigo: string, opcaoId: string, valor: unknown) => ({ parteCodigo, opcaoId, valor })
const item = {
  medidas: { alturaCapaMm: 215, folhas: 96 },
  espessuraFolhaMm: 0.11,
  opcoes: [escolha('elastico', 'azul', { cor: '#1f4e9c' }), escolha('capa', 'lisa', null)],
} as unknown as Pedido['itens'][number]

const valores = (m: Modelo) => m.partes.flatMap((p) => p.opcoes.map((o) => o.valor))

// BUG28 / CA257
describe('o modelo como o pedido o guardou', () => {
  it('troca o valor só das opções escolhidas e mantém o do catálogo quando vier nulo', () => {
    expect(valores(modeloDoPedido(modelo, item))).toEqual([{ cor: '#1f4e9c' }, { cor: '#000000' }, { cor: '#ffffff' }])
  })

  it('troca medidas e espessura do papel sem mexer no catálogo recebido', () => {
    const do_pedido = modeloDoPedido(modelo, item)
    expect(do_pedido.medidas).toEqual({ alturaCapaMm: 215, folhas: 96 })
    expect(do_pedido.papel).toEqual({ id: 'p', nome: 'Sulfite', gramatura: 90, espessuraFolhaMm: 0.11 })
    expect(modelo.medidas.alturaCapaMm).toBe(230)
    expect(valores(modelo)[0]).toEqual({ cor: '#c0392b' })
  })
})
