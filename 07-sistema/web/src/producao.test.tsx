import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { rotas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

const json = (corpo: unknown, status = 200) => new Response(JSON.stringify(corpo), { status })

const linha = (numero: number, situacao: string) => ({
  id: String(numero), numero, clienteId: 'c', cliente: 'Ana', situacao, prioridade: 0, entregaPrevista: '2027-01-20', atrasado: false, versao: 3,
})

// Fora da ordem dos números: a tela repete a do servidor.
const fila = [linha(9, 'sinal_pago'), linha(2, 'pronto'), linha(5, 'em_producao')]
const chamadas: { url: string; metodo: string; corpo?: unknown }[] = []

function abrir(responder: (url: string, metodo: string) => Response | undefined = () => undefined, caminho = '/producao') {
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    chamadas.push({ url, metodo: opcoes.method!, corpo: typeof opcoes.body === 'string' ? JSON.parse(opcoes.body) : undefined })
    return responder(url, opcoes.method!) ?? json({ itens: fila, total: fila.length, pagina: 1, tamanho: 100 })
  })
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: ['papeleiro'] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: [caminho] })} />
    </SessaoContexto.Provider>,
  )
}

const cartao = (numero: number) => screen.findByRole('article', { name: `Pedido ${numero}` })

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
  vi.restoreAllMocks()
})

it('fila_ordem_na_tela', async () => {
  abrir()
  await cartao(9)
  expect(screen.getAllByRole('article').map((c) => c.getAttribute('aria-label'))).toEqual(['Pedido 9', 'Pedido 2', 'Pedido 5'])
})

it('ficha_baixa_pdf', async () => {
  // O jsdom não tem URL de arquivo nem download.
  URL.createObjectURL = vi.fn(() => 'blob:ficha')
  URL.revokeObjectURL = vi.fn()
  const baixados: string[] = []
  vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
    baixados.push(this.download)
  })
  abrir((url) => (url.endsWith('/ficha') ? new Response('%PDF-1.7') : undefined))
  fireEvent.click(within(await cartao(9)).getByRole('button', { name: 'Baixar ficha' }))
  await waitFor(() => expect(baixados).toEqual(['ficha-pedido-9.pdf']))
  expect(chamadas.find((c) => c.url.endsWith('/9/ficha'))?.metodo).toBe('POST')
})

it('iniciar_confirma_baixa: só depois de confirmar, e mostra os alertas', async () => {
  abrir((url) => (url.endsWith('/situacao') ? json({ alertas: ['Saldo negativo de Fita: -2 m.'] }) : undefined))
  fireEvent.click(within(await cartao(9)).getByRole('button', { name: 'Iniciar produção' }))
  const dialogo = screen.getByRole('dialog')
  expect(dialogo.textContent).toContain('saem do estoque')
  expect(chamadas.some((c) => c.url.endsWith('/situacao'))).toBe(false)
  fireEvent.click(within(dialogo).getByRole('button', { name: 'Iniciar produção' }))
  await screen.findByText('Saldo negativo de Fita: -2 m.')
  expect(chamadas.find((c) => c.url.endsWith('/situacao'))?.corpo).toEqual({ situacao: 'em_producao', versao: 3 })
})

it('sem o pagamento, a entrega diz o que falta', async () => {
  abrir((url) => (url.endsWith('/situacao') ? json({ title: 'Há campos inválidos.', errors: { situacao: ['Há saldo em aberto: faltam R$ 40,00.'] } }, 422) : undefined))
  const pronto = await cartao(2)
  fireEvent.click(within(pronto).getByRole('button', { name: 'Registrar entrega' }))
  fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Registrar entrega' }))
  await waitFor(() => expect(within(pronto).getByRole('alert').textContent).toContain('faltam R$ 40,00'))
})

it('remarcar: 422 mantém a data digitada e 409 relê a fila', async () => {
  let status = 422
  abrir((url) =>
    url.endsWith('/entrega-prevista')
      ? json(status === 422 ? { errors: { data: ['A data não pode ficar no passado.'] } } : { title: 'O pedido mudou.' }, status)
      : undefined,
  )
  fireEvent.click(within(await cartao(5)).getByRole('button', { name: 'Remarcar entrega' }))
  const campo = screen.getByLabelText<HTMLInputElement>('Nova data de entrega')
  fireEvent.change(campo, { target: { value: '2027-02-01' } })
  fireEvent.click(screen.getByRole('button', { name: 'Remarcar' }))
  await screen.findByText('A data não pode ficar no passado.')
  expect(campo.value).toBe('2027-02-01')

  status = 409
  const leituras = () => chamadas.filter((c) => c.url.includes('/api/v1/producao')).length
  const antes = leituras()
  fireEvent.click(screen.getByRole('button', { name: 'Remarcar' }))
  await screen.findByText(/Nada foi feito/)
  await waitFor(() => expect(leituras()).toBe(antes + 1))
  expect(chamadas.find((c) => c.metodo === 'PATCH')?.corpo).toEqual({ data: '2027-02-01', versao: 3 })
})

it.each([
  ['atrasadas=true', []],
  ['de=2027-01-20&ate=2027-01-27', ['Pedido 9', 'Pedido 2', 'Pedido 5']],
  ['de=2027-01-21&ate=2027-01-27', []],
])('painel_leva_a_lista: a fila aceita o recorte %s', async (filtro, esperados) => {
  abrir(undefined, `/producao?${filtro}`)
  await screen.findByRole('link', { name: 'Ver a fila toda' })
  if (esperados.length === 0) await screen.findByText('Nenhum pedido com este filtro.')
  else await screen.findAllByRole('article')
  expect(screen.queryAllByRole('article').map((a) => a.getAttribute('aria-label'))).toEqual(esperados)
})
