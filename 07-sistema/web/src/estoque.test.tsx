import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { rotas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

const json = (corpo: unknown, status = 200) => new Response(JSON.stringify(corpo), { status })
const lista = (itens: unknown[]) => json({ itens, total: itens.length, pagina: 1, tamanho: 100 })

let saldo: number
const envios: { chave?: string; corpo: { contadoEm: string; itens: { saldoVisto: number; contado: number }[] } }[] = []
const saldos = () => [{ insumoId: 'i', nome: 'Papel', unidade: 'folha', saldo, estoqueMinimo: 800, baixo: saldo < 800, excluido: false }]

function servidor(opcoes: RequestInit): Response {
  if (opcoes.method !== 'POST') return lista(saldos())
  const corpo = JSON.parse(opcoes.body as string)
  envios.push({ chave: (opcoes.headers as Record<string, string>)['Idempotency-Key'], corpo })
  if (corpo.itens[0].saldoVisto !== saldo)
    return json({ title: 'O saldo mudou desde a leitura.', itens: [{ insumoId: 'i', nome: 'Papel', saldoVisto: corpo.itens[0].saldoVisto, saldoAtual: saldo }] }, 409)
  return json({ id: 'n', itens: [{ insumoId: 'i', nome: 'Papel', unidade: 'folha', saldoSistema: saldo, contado: corpo.itens[0].contado, diferenca: corpo.itens[0].contado - saldo }] }, 201)
}

function abrir(usuario = 'u1', caminho = '/estoque/contagem') {
  const sessao: Sessao = { eu: { id: usuario, nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: ['estoque'] }, token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: [caminho] })} />
    </SessaoContexto.Provider>,
  )
}
const campo = () => screen.findByLabelText<HTMLInputElement>('Papel (folha)')
const enviar = () => fireEvent.click(screen.getByRole('button', { name: 'Enviar contagem' }))

beforeEach(() => {
  saldo = 500
  envios.length = 0
  localStorage.clear()
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} }))
  vi.stubGlobal('fetch', async (_: string, opcoes: RequestInit) => servidor(opcoes))
})
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

it('filtro_baixo_apos_carregar', async () => {
  const buscar = vi.fn(async () => lista([...saldos(), { insumoId: 'j', nome: 'Cola', unidade: 'g', saldo: 9, estoqueMinimo: 1, baixo: false, excluido: false }]))
  vi.stubGlobal('fetch', buscar)
  abrir('u1', '/estoque')
  await screen.findByRole('article', { name: 'Cola' })
  fireEvent.click(screen.getByRole('checkbox', { name: 'Só abaixo do mínimo' }))
  // Logo depois de marcar, sem esperar: marcada, já filtrada e nunca vazia.
  expect(screen.getByRole<HTMLInputElement>('checkbox', { name: 'Só abaixo do mínimo' }).checked).toBe(true)
  expect(screen.queryByRole('article', { name: 'Cola' })).toBeNull()
  expect(screen.getByRole('article', { name: 'Papel' })).toBeTruthy()
  expect(buscar).toHaveBeenCalledTimes(1)
})

it('contagem_sobrevive_recarga', async () => {
  abrir()
  fireEvent.change(await campo(), { target: { value: '12,5' } })
  cleanup()
  abrir()
  expect((await campo()).value).toBe('12,5')
  // Outro login no mesmo aparelho não vê.
  cleanup()
  abrir('u2')
  expect((await campo()).value).toBe('')
})

it('contagem_409_lista', async () => {
  abrir()
  fireEvent.change(await campo(), { target: { value: '480' } })
  saldo = 450 // mudou em outro lugar
  enviar()
  const reconferir = await screen.findByRole('region', { name: 'Reconferir' })
  expect(within(reconferir).getByRole('listitem').textContent).toBe('Papel: o saldo era 500 e agora é 450 folha')
  expect((await campo()).value).toBe('480')
  enviar()
  await screen.findByText('Reconfira os itens marcados antes de enviar.')
  expect(envios).toHaveLength(1)
  fireEvent.click(screen.getByRole('button', { name: 'Conferi Papel' }))
  enviar()
  await screen.findByText('Contagem registrada: 1 contados, 1 ajustados.')
  expect(envios[1].corpo.itens[0]).toMatchObject({ saldoVisto: 450, contado: 480 })
  expect(envios[1].chave).not.toBe(envios[0].chave)
  await waitFor(() => expect(localStorage.length).toBe(0))
})

it('resposta perdida: reenvia com a mesma chave e o mesmo instante', async () => {
  let perder = true
  vi.stubGlobal('fetch', async (_: string, opcoes: RequestInit) => {
    const resposta = servidor(opcoes)
    if (opcoes.method === 'POST' && perder) {
      perder = false
      throw new TypeError('caiu')
    }
    return resposta
  })
  abrir()
  fireEvent.change(await campo(), { target: { value: '480' } })
  enviar()
  await screen.findByText(/Não conseguimos falar com o servidor/)
  cleanup()
  abrir()
  await campo()
  enviar()
  await screen.findByText(/Contagem registrada/)
  expect(envios[1].chave).toBe(envios[0].chave)
  expect(envios[1].corpo).toEqual(envios[0].corpo)
})
