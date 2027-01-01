import { cleanup, render, screen } from '@testing-library/react'
import axe from 'axe-core'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { rotas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

const pedido = { id: '1', numero: 1, cliente: 'Cliente de teste', situacao: 'rascunho', total: 10, criadoEm: '2026-01-01T12:00:00Z' }

const naFila = { id: '1', numero: 1, cliente: 'Cliente de teste', situacao: 'sinal_pago', prioridade: 0, entregaPrevista: '2027-01-20', atrasado: true, versao: 1 }

beforeEach(() => {
  vi.stubGlobal('fetch', async (url: string) => new Response(JSON.stringify(url.includes('/caixa') ? { de: '2027-01-01', ate: '2027-01-31', saldoAnterior: 0, entradas: 0, saidas: 0, avulsos: 0, saldoFinal: 0, linhas: [] } : url.includes('producao') ? { itens: [naFila], total: 1, pagina: 1, tamanho: 100 } : url.includes('pedidos') ? { itens: [pedido], total: 1, pagina: 1, tamanho: 20 } : { itens: [], total: 0, pagina: 1, tamanho: 20 })))
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} }))
})
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

// O contraste e o que depende de desenho ficam para o axe no navegador (Playwright).
it.each([
  ['/', 'papeleiro', 'Olá,'],
  ['/clientes', 'papeleiro', 'Nenhum cliente cadastrado'],
  ['/clientes/novo', 'papeleiro', 'Salvar'],
  ['/pedidos', 'papeleiro', 'Pedido 1'],
  ['/producao', 'papeleiro', 'Entrega atrasada.'],
  ['/cobrancas', 'financeiro', 'Nenhuma cobrança com este filtro.'],
  ['/contas-pagar', 'financeiro', 'Nenhuma conta com este filtro.'],
  ['/caixa', 'financeiro', 'Nenhum movimento neste período.'],
  ['/pedidos', 'cliente', 'Você não tem acesso a esta tela.'],
  ['/meus-pedidos', 'cliente', 'Confira o resumo e envie'],
])('axe_telas_base: %s (%s)', async (caminho, papel, esperado) => {
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: [papel] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: [caminho] })} />
    </SessaoContexto.Provider>,
  )
  await screen.findByText(esperado, { exact: false })
  const { violations } = await axe.run(document.body, { rules: { 'color-contrast': { enabled: false } } })
  expect(violations.map((v) => `${v.id}: ${v.nodes[0]?.html}`)).toEqual([])
})
