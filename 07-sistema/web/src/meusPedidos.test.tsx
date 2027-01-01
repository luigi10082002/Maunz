import { cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { rotas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

// O desenho da peça pede canvas e WebGL, que o jsdom não tem.
vi.mock('./personalizador/Visor', () => ({ Visor: () => null }))

const pedido = (numero: number, situacao: string) => ({ id: String(numero), numero, cliente: 'Cliente de teste', situacao, total: 10, criadoEm: '2027-01-01T12:00:00Z' })
const resumo = (total: number, versao: number) => ({
  id: '1', numero: 1, situacao: 'rascunho', ajuste: 0, total, percentualSinal: 50, sinal: total / 2, saldo: total / 2, textoConfirmacao: '', versao,
  itens: [{ id: 'i', modelo: 'Caderno', quantidade: 1, precoUnitario: total, opcoes: [], personalizacao: {}, motivo: null }],
})

const abrir = (caminho: string) => {
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: ['cliente'] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: [caminho] })} />
    </SessaoContexto.Provider>,
  )
}

beforeEach(() => vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} })))
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

it('envio_preco_mudou', async () => {
  const envios: { total: number; versao: number }[] = []
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    if (opcoes.method === 'POST') {
      envios.push(JSON.parse(opcoes.body as string))
      if (envios.length === 1) return new Response(JSON.stringify({ title: 'O preço mudou. Confira o resumo de novo.' }), { status: 409 })
      return new Response('{}')
    }
    if (url.endsWith('/resumo')) return new Response(JSON.stringify(envios.length ? resumo(12, 2) : resumo(10, 1)))
    if (url.endsWith('/pedidos/1')) return new Response(JSON.stringify({ ...pedido(1, 'rascunho'), itens: [] }))
    return new Response(JSON.stringify({ itens: [pedido(1, 'enviado')], total: 1, pagina: 1, tamanho: 100 }))
  })
  abrir('/meus-pedidos/1')

  const conferencia = await screen.findByRole('checkbox')
  fireEvent.click(screen.getByRole('button', { name: 'Enviar pedido' }))
  expect(screen.getByRole('alert').textContent).toContain('Marque a conferência')
  expect(envios).toHaveLength(0)
  fireEvent.click(conferencia)
  fireEvent.click(screen.getByRole('button', { name: 'Enviar pedido' }))

  expect((await screen.findByText(/O preço mudou de/)).textContent).toContain('12,00')
  expect((screen.getByRole('checkbox') as HTMLInputElement).checked).toBe(false)
  fireEvent.click(screen.getByRole('checkbox'))
  fireEvent.click(screen.getByRole('button', { name: 'Enviar pedido' }))

  await screen.findByText('Pedido 1 enviado à papelaria.')
  expect(envios.map((e) => [e.total, e.versao])).toEqual([[10, 1], [12, 2]])
})

it('meus_pedidos_proximo_passo', async () => {
  const buscar = vi.fn<(url: string) => Promise<Response>>(async () => new Response(JSON.stringify({ itens: [pedido(2, 'aguardando_sinal'), pedido(1, 'rascunho')], total: 2, pagina: 1, tamanho: 100 })))
  vi.stubGlobal('fetch', buscar)
  abrir('/meus-pedidos')

  const [aguardando, rascunho] = within(await screen.findByRole('list', { name: 'Meus pedidos' })).getAllByRole('listitem')
  expect(aguardando.textContent).toContain('Pague o sinal')
  expect(within(aguardando).queryByRole('button')).toBeNull()
  expect(rascunho.textContent).toContain('Confira o resumo e envie')
  expect(within(rascunho).getByRole('button', { name: 'Apagar rascunho 1' })).toBeTruthy()

  fireEvent.change(screen.getByLabelText('Situação'), { target: { value: 'rascunho' } })
  await screen.findByRole('list', { name: 'Meus pedidos' })
  expect(buscar.mock.calls.at(-1)![0]).toContain('?situacao=rascunho&pagina=1')
})

it('rascunho_devolvido_sem_apagar', async () => {
  vi.stubGlobal('fetch', async () => new Response(JSON.stringify({ itens: [{ ...pedido(3, 'rascunho'), devolucao: 'Troque a foto.' }], total: 1, pagina: 1, tamanho: 100 })))
  abrir('/meus-pedidos')
  const cartao = within(await screen.findByRole('list', { name: 'Meus pedidos' })).getByRole('listitem')
  expect(cartao.textContent).toContain('A papelaria devolveu')
  expect(cartao.textContent).toContain('Troque a foto.')
  expect(within(cartao).queryByRole('button')).toBeNull()
})

it('total_novo_no_rodape', async () => {
  const modelo = { id: 'm', nome: 'Caderno', precoBase: 10, partes: [], areas: [], incompatibilidades: [], dependencias: [], papel: { espessuraFolhaMm: 0.11 }, medidas: { larguraCapaMm: 145, alturaCapaMm: 215, folhas: 96, espessuraCapaMm: 1.9 } }
  let resumos = 0
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    if (url.endsWith('/envio')) return new Response(JSON.stringify({ title: 'O preço mudou.' }), { status: 409 })
    if (url.endsWith('/resumo')) return new Response(JSON.stringify(resumos++ ? resumo(12, 2) : resumo(10, 1)))
    if (url.includes('/modelos/')) return new Response(JSON.stringify(modelo))
    if (opcoes.method === 'POST') return new Response(JSON.stringify({ id: '1', numero: 1, total: 10, versao: 1, itens: [{ id: 'i' }] }))
    return new Response('{}')
  })
  localStorage.clear()
  abrir('/catalogo/m')

  fireEvent.click(await screen.findByRole('tab', { name: 'Resumo' }))
  fireEvent.click(screen.getByRole('button', { name: 'Salvar rascunho' }))
  fireEvent.click(await screen.findByRole('checkbox'))
  fireEvent.click(screen.getByRole('button', { name: 'Enviar pedido' }))

  await screen.findByText(/O preço mudou de/)
  await screen.findByText(/Rascunho salvo: .*12,00/)
  expect(document.querySelector('.salvar strong')!.textContent).toContain('12,00')
  localStorage.clear()
})
