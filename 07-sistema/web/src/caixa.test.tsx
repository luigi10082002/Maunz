import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { rotas } from './rotas'
import { porSemana, somar } from './semanas'
import { SessaoContexto, type Sessao } from './sessao'

const json = (corpo: unknown, status = 200) => new Response(JSON.stringify(corpo), { status })

const linha = (id: string, data: string, valor: number, origem = 'lancamento') => ({ id, data, valor, origem, descricao: `Movimento ${id}`, forma: origem === 'lancamento' ? null : 'pix' })
// 01/02/2027 é segunda; 07/02, domingo.
const linhas = [linha('a', '2027-02-01', 0.1, 'recebimento'), linha('b', '2027-02-07', 0.2), linha('c', '2027-02-08', -0.3, 'pagamento'), linha('d', '2027-02-28', 1234.57)]
const caixa = { de: '2027-02-01', ate: '2027-02-28', saldoAnterior: 10, entradas: 0.1, saidas: 0.3, avulsos: 1234.77, saldoFinal: 1244.57, linhas }
const chamadas: { url: string; metodo: string; chave?: string; corpo?: Record<string, unknown> }[] = []
const envios = () => chamadas.filter((c) => c.metodo === 'POST')

function abrir(responder: () => Response | undefined = () => undefined) {
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    chamadas.push({ url, metodo: opcoes.method!, chave: (opcoes.headers as Record<string, string>)['Idempotency-Key'], corpo: typeof opcoes.body === 'string' ? JSON.parse(opcoes.body) : undefined })
    if (opcoes.method !== 'GET') return responder()!
    if (url.includes('categorias-despesa')) return json([])
    return json(url.includes('formas-pagamento') ? [{ forma: 'pix', nome: 'Pix', ativo: true }] : caixa)
  })
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: ['financeiro'] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: ['/caixa?de=2027-02-01&ate=2027-02-28'] })} />
    </SessaoContexto.Provider>,
  )
}
const semana = (nome: string) => within(screen.getByRole('region', { name: nome }))
const reais = (texto: string) => texto.replace(/\s/g, ' ')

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

it('fluxo_por_semana_centavos', () => {
  const semanas = porSemana(linhas, '2027-02-01', '2027-02-28')
  expect(semanas.map((s) => [s.de, s.ate, somar(s.itens.map((i) => i.valor))])).toEqual([
    ['2027-02-01', '2027-02-07', 30],
    ['2027-02-08', '2027-02-14', -30],
    ['2027-02-22', '2027-02-28', 123457],
  ])
  expect(somar(linhas.map((l) => l.valor))).toBe(somar([caixa.saldoFinal]) - somar([caixa.saldoAnterior]))
  // Semana cortada nas pontas do período.
  expect(porSemana(linhas.slice(1, 2), '2027-02-03', '2027-02-06')[0]).toMatchObject({ de: '2027-02-03', ate: '2027-02-06' })
})

it('caixa_do_mes', async () => {
  abrir()
  const resumo = within(await screen.findByLabelText('Resumo do período'))
  const valores = resumo.getAllByRole('definition').map((d) => reais(d.textContent!))
  expect(valores).toEqual(['R$ 10,00', 'R$ 0,10', '-R$ 0,30', 'R$ 1.234,77', 'R$ 1.244,57'])
  expect(chamadas[0].url).toContain('/api/v1/caixa?de=2027-02-01&ate=2027-02-28')
  expect(semana('Semana de 01/02 a 07/02').getAllByRole('definition').map((d) => reais(d.textContent!))).toEqual(['R$ 0,30', 'R$ 10,30'])
  expect(semana('Semana de 22/02 a 28/02').getAllByRole('definition').map((d) => reais(d.textContent!))).toEqual(['R$ 1.234,57', 'R$ 1.244,57'])
  expect(reais(screen.getByText('Total das semanas').nextElementSibling!.textContent!)).toBe('R$ 1.234,57')
  // Só o lançamento avulso se estorna aqui.
  expect(screen.getAllByRole('button', { name: /^Estornar / })).toHaveLength(2)
})

it('lancamento_e_estorno_com_chave', async () => {
  const respostas = [json({}, 503), json(linha('e', '2027-02-10', -5), 201), json(linha('f', '2027-02-07', -0.2), 201)]
  abrir(() => respostas.shift())
  fireEvent.click(await screen.findByRole('button', { name: 'Novo lançamento' }))
  fireEvent.change(await screen.findByLabelText('Tipo'), { target: { value: 'saida' } })
  fireEvent.change(screen.getByLabelText('Valor (R$)'), { target: { value: '5,00' } })
  fireEvent.change(screen.getByLabelText('Data'), { target: { value: '2026-12-10' } })
  fireEvent.change(screen.getByLabelText('Descrição'), { target: { value: 'Retirada' } })
  const registrar = screen.getByRole('button', { name: 'Registrar lançamento' })
  fireEvent.click(registrar)
  await screen.findByText(/O sistema está ocupado/)
  fireEvent.click(registrar)
  await screen.findByRole('status')
  expect(envios()[0].corpo).toEqual({ data: '2026-12-10', valor: -5, descricao: 'Retirada', categoriaId: null })
  expect(envios()[1].chave).toBe(envios()[0].chave)

  fireEvent.click(await screen.findByRole('button', { name: 'Estornar Movimento b' }))
  const dialogo = within(screen.getByRole('dialog'))
  fireEvent.click(dialogo.getByRole('button', { name: 'Estornar' }))
  await dialogo.findByText('Informe o motivo do estorno.')
  fireEvent.change(dialogo.getByLabelText('Motivo do estorno'), { target: { value: 'valor errado' } })
  fireEvent.click(dialogo.getByRole('button', { name: 'Estornar' }))
  await waitFor(() => expect(envios()).toHaveLength(3))
  expect(envios()[2].corpo).toEqual({ estornaId: 'b', descricao: 'valor errado' })
  expect(envios()[2].chave).toBeTruthy()
  expect(envios()[2].chave).not.toBe(envios()[1].chave)
})
