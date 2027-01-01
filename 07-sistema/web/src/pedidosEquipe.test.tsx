import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { guardarFoto } from './personalizador/fotos'
import { rotas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

// O desenho da peça pede canvas e WebGL, que o jsdom não tem.
vi.mock('./personalizador/Visor', () => ({ Visor: () => null }))

const json = (corpo: unknown, status = 200) => new Response(JSON.stringify(corpo), { status })

const pedido = {
  id: '1', numero: 7, cliente: 'Ana', canal: 'balcao', situacao: 'enviado', total: 100, versao: 3, criadoEm: '2027-01-01T12:00:00Z', devolucao: null,
  itens: [{ id: 'i', modeloId: 'm', modelo: 'Caderno', quantidade: 1, precoUnitario: 100, opcoes: [], fotosRemovidas: [], personalizacao: { queroAlgoDiferente: '<img src=x onerror=alert(1)>' } }],
}

const abrir = (caminho: string) => {
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: ['papeleiro'] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: [caminho] })} />
    </SessaoContexto.Provider>,
  )
}

beforeEach(() => {
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} }))
})

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

it('aceite_409_recarrega: avisa, mostra a versão nova e não aceita sozinho', async () => {
  let atual = pedido
  const aceites: { versao: number; prazoProducaoDias: number }[] = []
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    if (url.includes('/modelos/')) return json({}, 404)
    if (url.endsWith('/comentarios')) return json([])
    if (url.endsWith('/aceite')) {
      aceites.push(JSON.parse(opcoes.body as string))
      // Outra pessoa mudou o pedido no meio da avaliação.
      atual = { ...pedido, versao: 5, total: 130 }
      return json({ title: 'O pedido mudou desde que foi aberto.' }, 409)
    }
    return json(atual)
  })
  abrir('/pedidos/1')

  fireEvent.change(await screen.findByLabelText(/Prazo de produção/), { target: { value: '10' } })
  // O texto do cliente sai como texto.
  expect(screen.getByText(/<img src=x/)).toBeTruthy()
  fireEvent.click(screen.getByRole('button', { name: 'Aceitar o pedido' }))

  expect((await screen.findByRole('alert')).textContent).toContain('Nada foi feito')
  await screen.findByText('Total: R$ 130,00')
  expect((screen.getByLabelText(/Prazo de produção/) as HTMLInputElement).value).toBe('10')
  expect(aceites).toEqual([{ prazoProducaoDias: 10, versao: 3 }])

  fireEvent.click(screen.getByRole('button', { name: 'Aceitar o pedido' }))
  await waitFor(() => expect(aceites).toHaveLength(2))
  expect(aceites[1].versao).toBe(5)
})

it('fila_por_situacao: os filtros vão para a consulta', async () => {
  const consultas: URLSearchParams[] = []
  vi.stubGlobal('fetch', async (url: string) => {
    const consulta = new URL(url, 'http://api').searchParams
    consultas.push(consulta)
    const itens = consulta.get('situacao') === 'enviado' ? [{ id: '1', numero: 7, cliente: 'Ana', situacao: 'enviado', total: 100, criadoEm: '2027-01-01T12:00:00Z' }] : []
    return json({ itens, total: itens.length, pagina: 1, tamanho: 20 })
  })
  abrir('/pedidos')

  await screen.findByText('Nenhum pedido lançado')
  fireEvent.change(screen.getByLabelText('Situação'), { target: { value: 'enviado' } })
  await screen.findByText('Pedido 7')
  fireEvent.change(screen.getByLabelText('Criado de'), { target: { value: '2027-01-01' } })
  await waitFor(() => expect(consultas.at(-1)!.get('de')).toBe('2027-01-01'))
  expect(consultas.at(-1)!.get('situacao')).toBe('enviado')
  expect(consultas.at(-1)!.get('pagina')).toBe('1')
})

it('avisa a qualidade de cada foto no tamanho impresso', async () => {
  // 600 px em 100 mm: 152,4 dpi.
  guardarFoto('f', { imagem: document.createElement('canvas'), largura: 600, altura: 900 })
  const area = { face: 'frente', tipo: 'imagem', xMm: 0, yMm: 0, larguraMm: 100, alturaMm: 150 }
  const comFoto = { ...pedido, itens: [{ ...pedido.itens[0], personalizacao: { fundos: { frente: { arquivoId: 'f', zoom: 1 } } } }] }
  vi.stubGlobal('fetch', async (url: string) => {
    if (url.includes('/modelos/')) return json({ id: 'm', medidas: {}, papel: {}, partes: [{ id: 'p', area, opcoes: [], incompatibilidades: [], dependencias: [] }] })
    return json(url.endsWith('/comentarios') ? [] : comFoto)
  })
  abrir('/pedidos/1')

  expect((await screen.findByText(/Foto da frente: vai sair borrada/)).textContent).toContain('152,4 dpi')
})

it('filtro_data_invertida_marca_campo: marca o campo, sem chamar a API', async () => {
  const consultas: string[] = []
  vi.stubGlobal('fetch', async (url: string) => {
    consultas.push(url)
    // Data que o servidor recusa: o 422 também cai no campo.
    if (url.includes('de=2027')) return json({ title: 'Há campos inválidos.', errors: { de: ['Data inválida (ISO 8601).'] } }, 422)
    return json({ itens: [], total: 0, pagina: 1, tamanho: 20 })
  })
  abrir('/pedidos?de=2026-02-10&ate=2026-02-01')

  expect((await screen.findByRole('alert')).textContent).toBe('O fim é antes do começo.')
  expect(screen.getByLabelText('Criado até').getAttribute('aria-invalid')).toBe('true')
  expect(consultas).toEqual([])

  fireEvent.change(screen.getByLabelText('Criado até'), { target: { value: '' } })
  fireEvent.change(screen.getByLabelText('Criado de'), { target: { value: '2027-01-01' } })
  await screen.findByText('Data inválida (ISO 8601).')
  expect(screen.getByLabelText('Criado de').getAttribute('aria-invalid')).toBe('true')
})
