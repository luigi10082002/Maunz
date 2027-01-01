import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { rotas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

const json = (corpo: unknown, status = 200) => new Response(JSON.stringify(corpo), { status })

const conta = (extra: Record<string, unknown> = {}) => ({
  id: 'c', fornecedorId: null, fornecedor: null, compraId: null, categoriaId: 'k', categoria: 'Aluguel', descricao: 'Aluguel da sala',
  parcela: 1, totalParcelas: 1, valor: 100, pago: 30, vencimento: '2026-01-10', situacao: 'parcial', vencida: true, canceladaEm: null, versao: 4,
  pagamentos: [
    { id: 'p0', valor: 10, forma: 'pix', pagoEm: '2026-01-02', estornadoEm: '2026-01-03T12:00:00Z' },
    { id: 'p1', valor: 30, forma: 'pix', pagoEm: '2026-01-05', estornadoEm: null },
  ],
  ...extra,
})
const formas = [{ forma: 'pix', nome: 'Pix', ativo: true, maximoParcelas: 1, versao: 1 }]
const chamadas: { url: string; metodo: string; chave?: string; corpo?: Record<string, unknown> }[] = []
const envios = () => chamadas.filter((c) => c.metodo === 'POST')

function abrir(responder: () => Response | undefined = () => undefined) {
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    chamadas.push({ url, metodo: opcoes.method!, chave: (opcoes.headers as Record<string, string>)['Idempotency-Key'], corpo: typeof opcoes.body === 'string' ? JSON.parse(opcoes.body) : undefined })
    if (opcoes.method === 'POST') return responder()!
    return json(url.includes('formas-pagamento') ? formas : { itens: [conta()], total: 1, pagina: 1, tamanho: 20 })
  })
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: ['financeiro'] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: ['/contas-pagar'] })} />
    </SessaoContexto.Provider>,
  )
}
const cartao = () => screen.findByRole('article', { name: 'Aluguel da sala' })

beforeEach(() => {
  chamadas.length = 0
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} }))
  // O jsdom não abre <dialog>.
  HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
    this.open = true
  }
  HTMLDialogElement.prototype.close ??= function (this: HTMLDialogElement) {
    this.open = false
  }
})
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

it('selo_vencida_e_parcial', async () => {
  abrir()
  const c = within(await cartao())
  expect(c.getByText('Vencida')).toBeTruthy()
  expect(c.getByText('Paga em parte')).toBeTruthy()
  const historico = within(c.getByRole('list', { name: 'Pagamentos de Aluguel da sala' }))
  expect(historico.getAllByRole('listitem')).toHaveLength(2)
  expect(historico.getByText('Estornado: não conta.')).toBeTruthy()
  // Com pagamento ativo não se cancela.
  expect(c.queryByRole('button', { name: /^Cancelar a conta/ })).toBeNull()
  expect(chamadas[0].url).toContain('situacao=aberta')
})

it('pagar_sem_duplicar', async () => {
  const paga = conta({ pago: 100, situacao: 'paga', vencida: false })
  const respostas = [json({}, 503), json({ pagamento: paga.pagamentos[1], conta: paga }, 201)]
  abrir(() => respostas.shift())
  fireEvent.click(await screen.findByRole('button', { name: 'Pagar Aluguel da sala' }))
  // Vem com o que falta.
  expect(screen.getByLabelText<HTMLInputElement>('Valor pago (R$)').value).toBe('70,00')
  fireEvent.change(screen.getByLabelText('Forma de pagamento'), { target: { value: 'pix' } })
  const registrar = screen.getByRole('button', { name: 'Registrar pagamento' })
  fireEvent.click(registrar)
  fireEvent.click(registrar)
  await screen.findByText(/O sistema está ocupado/)
  expect(envios()).toHaveLength(1)
  fireEvent.click(registrar)
  fireEvent.click(registrar)
  await screen.findByText(/registrado\./)
  expect(envios()).toHaveLength(2)
  expect(envios()[1].chave).toBe(envios()[0].chave)
  expect(envios()[1].corpo).toMatchObject({ valor: 70, forma: 'pix', versao: 4 })
  // A conta nova vem da própria resposta.
  expect(within(await cartao()).getByText('Paga')).toBeTruthy()
})

it('conflito_rele_a_lista', async () => {
  abrir(() => json({ title: 'A conta está cancelada.' }, 409))
  fireEvent.click(await screen.findByRole('button', { name: 'Pagar Aluguel da sala' }))
  fireEvent.change(screen.getByLabelText('Forma de pagamento'), { target: { value: 'pix' } })
  const leituras = () => chamadas.filter((c) => c.url.includes('/contas-pagar?')).length
  fireEvent.click(screen.getByRole('button', { name: 'Registrar pagamento' }))
  await screen.findByText(/A conta está cancelada\. Confira/)
  await waitFor(() => expect(leituras()).toBe(2))
  expect(screen.queryByRole('form', { name: 'Novo pagamento' })).toBeNull()
})
