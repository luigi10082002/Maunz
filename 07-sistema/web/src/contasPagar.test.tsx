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
const edicoes = () => chamadas.filter((c) => c.metodo === 'PATCH')
const categoria = { id: 'k', nome: 'Aluguel', ativo: true }

function abrir(responder: () => Response | undefined = () => undefined, itens = [conta()], caminho = '/contas-pagar') {
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    chamadas.push({ url, metodo: opcoes.method!, chave: (opcoes.headers as Record<string, string>)['Idempotency-Key'], corpo: typeof opcoes.body === 'string' ? JSON.parse(opcoes.body) : undefined })
    if (opcoes.method !== 'GET') return responder()!
    if (url.includes('categorias-despesa')) return json([categoria])
    return json(url.includes('formas-pagamento') ? formas : { itens, total: 1, pagina: 1, tamanho: 20 })
  })
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: ['financeiro'] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: [caminho] })} />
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

const semPagamento = (extra: Record<string, unknown> = {}) => conta({ pago: 0, situacao: 'aberta', pagamentos: [], ...extra })
const abrirEdicao = async () => {
  fireEvent.click(await screen.findByRole('button', { name: 'Editar Aluguel da sala' }))
  return within(await screen.findByRole('form', { name: 'Editar conta' }))
}

it('editar_conta_vencimento', async () => {
  abrir(() => json(semPagamento({ vencimento: '2026-02-15', versao: 5 })), [semPagamento({ compraId: 'x', fornecedorId: 'f', fornecedor: 'Papéis' })])
  let form = await abrirEdicao()
  expect(form.getByText(/o vencimento foi só sugerido/)).toBeTruthy()
  // Esc desiste e o foco volta ao botão.
  fireEvent.keyDown(form.getByLabelText('Vencimento'), { key: 'Escape' })
  await waitFor(() => expect(document.activeElement?.getAttribute('aria-label')).toBe('Editar Aluguel da sala'))
  form = await abrirEdicao()
  fireEvent.change(form.getByLabelText('Vencimento'), { target: { value: '2026-02-15' } })
  fireEvent.click(form.getByRole('button', { name: 'Salvar conta' }))
  await screen.findByText(/atualizada\./)
  expect(edicoes()[0].url).toContain('/api/v1/contas-pagar/c')
  expect(edicoes()[0].corpo).toEqual({ descricao: 'Aluguel da sala', categoriaId: 'k', fornecedorId: 'f', valor: 100, vencimento: '2026-02-15', versao: 4 })
  expect(within(await cartao()).getByText('Vencimento em 15/02/2026')).toBeTruthy()
})

it('editar_conta_409_rele', async () => {
  const respostas = [json({ errors: { vencimento: ['Vencimento fora do limite.'] } }, 422), json({ title: 'O registro mudou.' }, 409)]
  abrir(() => respostas.shift(), [semPagamento()])
  const form = await abrirEdicao()
  fireEvent.click(form.getByRole('button', { name: 'Salvar conta' }))
  await form.findByText('Vencimento fora do limite.')
  expect(form.getByLabelText('Vencimento').getAttribute('aria-invalid')).toBe('true')
  const leituras = () => chamadas.filter((c) => c.url.includes('/contas-pagar?')).length
  fireEvent.click(form.getByRole('button', { name: 'Salvar conta' }))
  await screen.findByText(/O registro mudou\. Confira/)
  await waitFor(() => expect(leituras()).toBe(2))
  expect(screen.queryByRole('form', { name: 'Editar conta' })).toBeNull()
})

it('editar_categoria', async () => {
  abrir(() => json({ ...categoria, nome: 'Locação' }), [], '/contas-pagar/categorias')
  fireEvent.click(await screen.findByRole('button', { name: 'Editar a categoria Aluguel' }))
  fireEvent.change(screen.getByLabelText('Novo nome'), { target: { value: 'Locação ' } })
  fireEvent.click(screen.getByRole('button', { name: 'Salvar categoria' }))
  await screen.findByText('Categoria Locação salva.')
  expect(edicoes()[0].url).toContain('/api/v1/categorias-despesa/k')
  expect(edicoes()[0].corpo).toEqual({ nome: 'Locação', ativo: true })
})
