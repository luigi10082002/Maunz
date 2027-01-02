import { cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { rotas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

const json = (corpo: unknown, status = 200) => new Response(JSON.stringify(corpo), { status })

const cheio = {
  hoje: '2027-01-28',
  pedidos: { porSituacao: [{ situacao: 'rascunho', quantidade: 0 }, { situacao: 'pronto', quantidade: 2 }], aAvaliar: 1, solicitacoesAbertas: 4 },
  entregas: { atrasadas: 1, proximas: 2, dias: 7 },
  aReceber: { quantidade: 5, valor: 500, vencidas: 3, valorVencido: 300 },
  aPagar: { quantidade: 2, valor: 90, vencidas: 1, valorVencido: 40 },
  estoqueBaixo: 2,
  vendas: { mes: '2027-01-01', quantidade: 2, total: 240, entregues: 1, totalEntregue: 80 },
}
const nada = { pedidos: null, entregas: null, aReceber: null, aPagar: null, estoqueBaixo: null, vendas: null }
/** O mesmo corte por papel do servidor (RN94). */
const doPapel: Record<string, object> = {
  papeleiro: cheio,
  financeiro: { ...cheio, ...nada, aReceber: cheio.aReceber, aPagar: cheio.aPagar, vendas: cheio.vendas },
  estoque: { ...cheio, ...nada, estoqueBaixo: cheio.estoqueBaixo },
}

let responder: () => Response

function abrir(papel: string) {
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: [papel] } as Sessao['eu'], token: async () => 'token-de-teste' }
  const roteador = createMemoryRouter(rotas, { initialEntries: ['/'] })
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={roteador} />
    </SessaoContexto.Provider>,
  )
  return roteador
}

const blocos = () => screen.getAllByRole('article').map((b) => b.getAttribute('aria-label'))
const links = () =>
  screen.getAllByRole('article').flatMap((b) => within(b).queryAllByRole('link').map((l) => [l.textContent!.replace(/\s/g, ' '), l.getAttribute('href')]))

beforeEach(() => {
  vi.stubGlobal('fetch', async () => responder())
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} }))
})
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

describe('CA248', () => {
  it.each([
    ['papeleiro', ['Pedidos', 'Entregas', 'A receber', 'A pagar', 'Estoque', 'Vendas de 01/2027']],
    ['financeiro', ['A receber', 'A pagar', 'Vendas de 01/2027']],
    ['estoque', ['Estoque']],
  ])('painel_por_papel: %s', async (papel, esperados) => {
    responder = () => json(doPapel[papel])
    abrir(papel)
    await screen.findAllByRole('article')
    expect(blocos()).toEqual(esperados)
  })

  it('painel_leva_a_lista', async () => {
    responder = () => json(cheio)
    abrir('papeleiro')
    await screen.findAllByRole('article')
    expect(links()).toEqual([
      ['1 pedido a avaliar', '/pedidos?situacao=enviado'],
      ['4 solicitações de alteração abertas', '/pedidos?recorte=com_solicitacao'],
      ['Pronto: 2', '/pedidos?situacao=pronto'],
      ['1 entrega atrasada', '/producao?atrasadas=true'],
      ['2 entregas nos próximos 7 dias', '/producao?de=2027-01-28&ate=2027-02-04'],
      ['5 cobranças em aberto: R$ 500,00', '/cobrancas'],
      ['3 cobranças vencidas: R$ 300,00', '/cobrancas?situacao=vencida'],
      ['2 contas em aberto: R$ 90,00', '/contas-pagar'],
      ['1 conta vencida: R$ 40,00', '/contas-pagar?situacao=vencida'],
      ['2 insumos abaixo do mínimo', '/estoque?baixo=true'],
      ['2 vendas: R$ 240,00', '/pedidos?recorte=vendidos_no_mes'],
      ['1 pedido entregue: R$ 80,00', '/pedidos?recorte=entregues_no_mes'],
      ['Relatório de vendas do mês', '/relatorios?relatorio=vendas&de=2027-01-01&ate=2027-01-31'],
    ])
  })

  it('painel_leva_a_lista: o financeiro não abre os pedidos, só o relatório de vendas', async () => {
    responder = () => json(doPapel.financeiro)
    abrir('financeiro')
    const vendas = await screen.findByRole('article', { name: 'Vendas de 01/2027' })
    expect(within(vendas).getAllByRole('link').map((l) => l.textContent)).toEqual(['Relatório de vendas do mês'])
  })

  it('painel_erro_e_vazio', async () => {
    responder = () => json({ title: 'Fora do ar.' }, 500)
    abrir('estoque')
    const botao = await screen.findByRole('button', { name: 'Tentar de novo' })
    responder = () => json({ ...doPapel.estoque, estoqueBaixo: 0 })
    fireEvent.click(botao)
    await screen.findByText('Nenhuma pendência agora.')
  })
})
