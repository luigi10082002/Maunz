import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { rotas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

const json = (corpo: unknown, status = 200) => new Response(JSON.stringify(corpo), { status })

const recebido = { id: 'r1', valor: 20, forma: 'pix', parcelas: 1, recebidoEm: '2027-01-01', estornadoEm: null }
const pedido = (recebimentos: unknown[] = [], pago = 0) => ({
  pedidoId: 'p', situacao: 'aguardando_sinal', total: 100, sinal: 50, recebido: pago, aPagar: 100 - pago, excedente: 0, entregaPrevista: null,
  cobrancas: [{ id: 's', tipo: 'sinal', valor: 50, vencimento: null, cancelada: false, recebimentos }], devolucoes: [], devolucaoSugerida: null,
})
const formas = [
  { forma: 'pix', nome: 'Pix', ativo: true, maximoParcelas: 1, versao: 1 },
  { forma: 'cartao_credito', nome: 'Cartão de crédito', ativo: true, maximoParcelas: 3, versao: 1 },
  { forma: 'dinheiro', nome: 'Dinheiro', ativo: false, maximoParcelas: 1, versao: 1 },
]
const chamadas: { url: string; metodo: string; chave?: string; corpo?: Record<string, unknown> }[] = []
const envios = () => chamadas.filter((c) => c.metodo === 'POST')

type Responder = (url: string, metodo: string) => Response | Promise<Response> | undefined

function abrir(responder: Responder, caminho = '/cobrancas/p') {
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    chamadas.push({ url, metodo: opcoes.method!, chave: (opcoes.headers as Record<string, string>)['Idempotency-Key'], corpo: typeof opcoes.body === 'string' ? JSON.parse(opcoes.body) : undefined })
    return (await responder(url, opcoes.method!)) ?? json(url.includes('formas-pagamento') ? formas : pedido())
  })
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: ['financeiro'] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: [caminho] })} />
    </SessaoContexto.Provider>,
  )
}

async function preencher(valor: string) {
  fireEvent.click(await screen.findByRole('button', { name: 'Registrar recebimento do sinal' }))
  fireEvent.change(screen.getByLabelText('Valor recebido (R$)'), { target: { value: valor } })
  fireEvent.change(screen.getByLabelText('Forma de pagamento'), { target: { value: 'pix' } })
}
const registrar = () => screen.getByRole('button', { name: 'Registrar' })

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

const gravado = () => json({ recebimento: recebido, pedido: pedido([recebido], 20) }, 201)

it('toque_duplo_um_recebimento', async () => {
  let respostas = [503, 201, 201]
  abrir((_, metodo) => {
    if (metodo !== 'POST') return
    const status = respostas[0]
    respostas = respostas.slice(1)
    return status === 503 ? json({}, 503) : gravado()
  })
  await preencher('20')
  fireEvent.click(registrar())
  fireEvent.click(registrar())
  // O servidor ocupado: o digitado fica e nada se repete sozinho.
  await screen.findByText(/O sistema está ocupado/)
  expect(envios()).toHaveLength(1)
  expect(screen.getByLabelText<HTMLInputElement>('Valor recebido (R$)').value).toBe('20')

  fireEvent.click(registrar())
  fireEvent.click(registrar())
  await screen.findByText(/registrado\./)
  expect(envios()).toHaveLength(2)
  expect(envios()[1].chave).toBe(envios()[0].chave)
  // O saldo novo vem da própria resposta.
  expect(screen.getByText('Falta receber').nextElementSibling!.textContent).toContain('80,00')

  await preencher('20')
  fireEvent.click(registrar())
  await waitFor(() => expect(envios()).toHaveLength(3))
  expect(envios()[2].chave).toBeTruthy()
  expect(envios()[2].chave).not.toBe(envios()[0].chave)
})

it('estorno_pede_motivo', async () => {
  abrir((url, metodo) => {
    if (metodo === 'POST') return json({ recebimento: { ...recebido, estornadoEm: '2027-01-01T12:00:00Z' }, pedido: pedido([{ ...recebido, estornadoEm: '2027-01-01T12:00:00Z' }]) })
    if (url.endsWith('/cobrancas')) return json(pedido([recebido], 20))
  })
  fireEvent.click(await screen.findByRole('button', { name: /^Estornar/ }))
  const dialogo = screen.getByRole('dialog')
  fireEvent.click(within(dialogo).getByRole('button', { name: 'Estornar' }))
  await within(dialogo).findByText('Informe o motivo do estorno.')
  expect(envios()).toHaveLength(0)
  fireEvent.change(within(dialogo).getByLabelText('Motivo do estorno'), { target: { value: ' valor errado ' } })
  fireEvent.click(within(dialogo).getByRole('button', { name: 'Estornar' }))
  await screen.findByText('Estornado: não conta.')
  expect(envios()[0]).toMatchObject({ corpo: { motivo: 'valor errado' } })
  expect(envios()[0].url).toContain('/api/v1/recebimentos/r1/estorno')
})

it('valor diferente só vai depois de confirmar, com a mesma chave', async () => {
  abrir((_, metodo) => {
    if (metodo !== 'POST') return
    return envios().length === 1 ? json({ errors: { confirmarDiferenca: ['O valor é diferente do que falta.'] } }, 422) : gravado()
  })
  await preencher('20')
  fireEvent.click(registrar())
  const dialogo = await screen.findByRole('dialog')
  expect(dialogo.textContent).toContain('diferente do que falta')
  fireEvent.click(within(dialogo).getByRole('button', { name: 'Registrar assim' }))
  await screen.findByText(/registrado\./)
  expect(envios().map((e) => e.corpo!.confirmarDiferenca)).toEqual([false, true])
  expect(envios()[1].chave).toBe(envios()[0].chave)
})

it('só formas ativas, com o limite de parcelas, e data até hoje', async () => {
  abrir(() => undefined)
  await preencher('20')
  const forma = screen.getByLabelText<HTMLSelectElement>('Forma de pagamento')
  expect([...forma.options].map((o) => o.text)).toEqual(['Escolha', 'Pix', 'Cartão de crédito'])
  expect(screen.queryByLabelText('Parcelas')).toBeNull()
  fireEvent.change(forma, { target: { value: 'cartao_credito' } })
  expect(screen.getByLabelText<HTMLSelectElement>('Parcelas').options).toHaveLength(3)
  fireEvent.change(screen.getByLabelText('Data do recebimento'), { target: { value: '2999-01-01' } })
  fireEvent.click(registrar())
  await screen.findByText('A data do recebimento não pode ser futura.')
  expect(envios()).toHaveLength(0)
})

it('em aberto junta vencidas e a vencer', async () => {
  const linha = (id: string, situacao: string) => ({ id, pedidoId: 'p', pedidoNumero: 7, clienteId: 'c', cliente: 'Ana', tipo: id, valor: 50, falta: 50, vencimento: null, situacao })
  abrir((url) => (url.includes('/cobrancas?') ? json({ itens: [url.includes('vencida') ? linha('sinal', 'vencida') : linha('saldo', 'aberta')], total: 1, pagina: 1, tamanho: 100 }) : undefined), '/cobrancas')
  await screen.findByRole('article', { name: 'Saldo do pedido 7' })
  expect(screen.getAllByRole('article').map((a) => a.getAttribute('aria-label'))).toEqual(['Sinal do pedido 7', 'Saldo do pedido 7'])
})

it('cobranca_paga_sem_registrar', async () => {
  const pago = { ...recebido, valor: 50 }
  abrir((url) => (url.endsWith('/cobrancas') ? json(pedido([pago], 50)) : undefined))
  await screen.findByRole('button', { name: /^Estornar/ })
  expect(screen.queryByRole('button', { name: /^Registrar recebimento/ })).toBeNull()
})

it('esc_fecha_formulario', async () => {
  abrir((url) => (url.endsWith('/cobrancas') ? json(pedido([recebido], 20)) : undefined))
  fireEvent.click(await screen.findByRole('button', { name: 'Registrar recebimento do sinal' }))
  const valor = screen.getByLabelText('Valor recebido (R$)')
  await waitFor(() => expect(document.activeElement).toBe(valor))
  fireEvent.keyDown(valor, { key: 'Escape' })
  expect(screen.queryByRole('form', { name: 'Novo recebimento' })).toBeNull()
  expect(document.activeElement).toBe(screen.getByRole('button', { name: 'Registrar recebimento do sinal' }))

  // O estorno é um <dialog>: o navegador trata o Esc e avisa com "close", que o jsdom não dispara.
  const estornar = screen.getByRole('button', { name: /^Estornar/ })
  estornar.focus()
  fireEvent.click(estornar)
  fireEvent(screen.getByRole('dialog'), new Event('close'))
  expect(screen.queryByRole('dialog')).toBeNull()
  expect(document.activeElement).toBe(estornar)
})
