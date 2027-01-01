import { describe, expect, it } from 'vitest'
import type { ItemEntrada, Modelo } from '../api/cliente'
import { estadoDe, itemAlterado, textosMudaram } from './alteracao'

const opcao = (id: string, padrao = false) => ({ id, nome: id, ativo: true, padrao })
const modelo = { partes: [{ id: 'p', codigo: 'elastico', permissao: 'lista', obrigatoria: true, opcoes: [opcao('preto', true), opcao('azul')] }], regras: [] } as unknown as Modelo
const item = { id: 'i', modeloId: 'm', quantidade: 2, opcoes: ['azul'], personalizacao: { queroAlgoDiferente: 'fita' } } as ItemEntrada

describe('a peça de uma alteração', () => {
  it('sem mudança, volta como veio', () => {
    const antes = estadoDe(modelo, item, [])
    expect(antes.escolhas).toEqual({ p: 'azul' })
    expect(textosMudaram(antes, antes)).toBe(false)
    expect(itemAlterado(item, antes, antes)).toEqual(item)
  })

  it('leva quantidade, opções e fotos novas, mantendo o resto', () => {
    const antes = estadoDe(modelo, item, [])
    const fundos = { frente: { arquivoId: 'a', zoom: 1, x: 0, y: 0, cobrir: true }, verso: null }
    const novo = itemAlterado(item, antes, { ...antes, quantidade: 3, escolhas: { p: 'preto' }, fundos })
    expect(novo).toMatchObject({ id: 'i', quantidade: 3, opcoes: ['preto'], personalizacao: { queroAlgoDiferente: 'fita', fundos } })
  })
})
