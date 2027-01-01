import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { rotas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

// O desenho da peça pede canvas e WebGL, que o jsdom não tem.
vi.mock('./personalizador/Visor', () => ({ Visor: () => null }))

const json = (corpo: unknown, status = 200) => new Response(JSON.stringify(corpo), { status })

const pedido = {
  id: '1', numero: 7, situacao: 'aguardando_sinal', total: 100, versao: 3, devolucao: null,
  itens: [{ id: 'i', modeloId: 'm', modelo: 'Caderno', quantidade: 1, precoUnitario: 100, opcoes: [], personalizacao: {}, fotosRemovidas: [] }],
}
const cobrancas = {
  situacao: 'aguardando_sinal', total: 100, sinal: 50, recebido: 0, aPagar: 100, entregaPrevista: '2027-01-20',
  cobrancas: [
    { id: 's', tipo: 'sinal', valor: 50, vencimento: null, cancelada: false, recebimentos: [] },
    { id: 'r', tipo: 'saldo', valor: 50, vencimento: '2027-01-20', cancelada: false, recebimentos: [] },
  ],
}

function servidor() {
  let aceitoEm: string | null = null
  const enviados: unknown[] = []
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    if (url.includes('/modelos/')) return json({}, 404)
    if (url.endsWith('/cobrancas')) return json(cobrancas)
    if (url.endsWith('/aceitas')) return json([{ nome: 'Pix', maximoParcelas: 1 }, { nome: 'Cartão de crédito', maximoParcelas: 3 }])
    if (url.endsWith('/termos/aceite')) {
      enviados.push(JSON.parse(opcoes.body as string))
      aceitoEm = '2027-01-01T12:00:00Z'
    }
    if (url.includes('/termos')) return json({ versao: 2, texto: 'Sinal não volta depois da compra.', aceitoEm, versaoAceita: aceitoEm ? 2 : null })
    if (url.endsWith('/comentarios')) return json([{ id: 'c', autor: 'Papelaria', texto: '<img src=x onerror=alert(1)>', criadoEm: '2027-01-01T12:00:00Z' }])
    return json(pedido)
  })
  return enviados
}

const abrir = () => {
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: ['cliente'] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: ['/meus-pedidos/1'] })} />
    </SessaoContexto.Provider>,
  )
}

beforeEach(() => vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} })))
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

it('cliente_aceita_termos', async () => {
  const enviados = servidor()
  abrir()

  const aceitar = await screen.findByRole('button', { name: 'Aceitar as regras' })
  const tela = () => document.body.textContent!.replace(/\s+/g, ' ')
  await screen.findByText('20/01/2027')
  expect(tela()).toContain('antes da produção')
  expect(tela()).toContain('vence em 20/01/2027')
  expect(tela()).toContain('R$ 50,00')
  expect(tela()).toContain('Cartão de crédito (até 3x)')
  expect(screen.queryByRole('button', { name: /pagar/i })).toBeNull()
  // O texto do comentário aparece como texto: nenhuma imagem é criada.
  expect(await screen.findByText('<img src=x onerror=alert(1)>')).toBeTruthy()
  expect(document.querySelector('img[src="x"]')).toBeNull()

  fireEvent.click(aceitar)
  expect((await screen.findByText(/Você aceitou em/)).textContent).toContain('01/01/2027')
  expect(screen.queryByRole('button', { name: 'Aceitar as regras' })).toBeNull()
  expect(enviados).toEqual([{ versao: 2 }])
})

it('pedido_de_outro_404', async () => {
  vi.stubGlobal('fetch', async () => json({ title: 'Pedido não encontrado.' }, 404))
  abrir()
  expect(await screen.findByText('Não encontramos este pedido.')).toBeTruthy()
  expect(screen.queryByRole('heading', { name: 'Comentários' })).toBeNull()
})
