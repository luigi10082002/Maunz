import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { rotas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

const json = (corpo: unknown, status = 200) => new Response(JSON.stringify(corpo), { status })
const lista = (itens: unknown[]) => json({ itens, total: itens.length, pagina: 1, tamanho: 100 })

const fornecedor = { id: 'f', nome: 'Papelaria Atacado' }
const insumo = { id: 'i', nome: 'Papel', unidade: 'folha', fornecedores: [{ fornecedorId: 'f', quantidadePorEmbalagem: 500 }] }

/** Um servidor de uma compra só; "perder" derruba a resposta de um envio depois de gravar. */
let compra: Record<string, unknown> | null
let criadas: number
let perder: string[]
const envios: { caminho: string; chave?: string; corpo: Record<string, unknown> }[] = []

const nova = (status: string, observacao = '', recebido = 0) => ({
  id: 'c', numero: 12, fornecedorId: 'f', fornecedor: fornecedor.nome, status, previsao: null, observacao, total: 30, versao: 1,
  itens: [{ id: 'x', insumoId: 'i', insumo: 'Papel', unidade: 'folha', embalagens: 2, quantidadePorEmbalagem: 500, quantidadeTotal: 1000, recebido, precoTotal: 30, pedidos: [] }],
})

function servidor(url: string, opcoes: RequestInit): Response {
  const caminho = url.replace(/^.*\/api\/v1/, '').split('?')[0]
  if (opcoes.method === 'POST') {
    const corpo = JSON.parse(opcoes.body as string)
    envios.push({ caminho, chave: (opcoes.headers as Record<string, string>)['Idempotency-Key'], corpo })
    if (caminho === '/compras') {
      criadas++
      compra = nova('rascunho', corpo.observacao)
    } else if (caminho === '/compras/c/envio') compra = { ...compra, status: 'enviada' }
    else compra = { ...compra, status: 'recebida' }
    if (perder.includes(caminho)) {
      perder = perder.filter((p) => p !== caminho)
      throw new TypeError('caiu')
    }
    return json(compra, 201)
  }
  if (caminho === '/fornecedores') return lista([fornecedor])
  if (caminho === '/insumos') return lista([insumo])
  if (caminho === '/compras/necessidades') return json({ fornecedores: [], semFornecedor: [], previsao: [], itensSemConsumo: [] })
  if (caminho === '/compras') return lista(compra ? [compra] : [])
  return json(compra)
}

function abrir(caminho: string) {
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: ['estoque'] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: [caminho] })} />
    </SessaoContexto.Provider>,
  )
}

async function preencher() {
  fireEvent.change(await screen.findByLabelText('Fornecedor'), { target: { value: 'f' } })
  fireEvent.change(screen.getByLabelText('Insumo'), { target: { value: 'i' } })
  fireEvent.change(screen.getByLabelText('Embalagens'), { target: { value: '2' } })
  fireEvent.change(screen.getByLabelText('Preço total do item (R$)'), { target: { value: '30' } })
  fireEvent.click(screen.getByRole('button', { name: 'Registrar compra recebida' }))
}
const caminhos = () => envios.map((e) => e.caminho)

beforeEach(() => {
  compra = null
  criadas = 0
  perder = []
  envios.length = 0
  localStorage.clear()
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} }))
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => servidor(url, opcoes))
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

it('compra_ja_recebida', async () => {
  abrir('/compras/recebida')
  await preencher()
  await screen.findByText('Compra 12 criada, enviada e recebida.')
  expect(caminhos()).toEqual(['/compras', '/compras/c/envio', '/compras/c/recebimentos'])
  expect(envios[2].chave).toBeTruthy()
  expect(envios[2].corpo).toMatchObject({ itens: [{ itemId: 'x', quantidade: 1000 }] })
  expect(localStorage.length).toBe(0)
})

it.each([
  ['/compras', 'criar a compra'],
  ['/compras/c/envio', 'enviar ao fornecedor'],
  ['/compras/c/recebimentos', 'receber o material'],
])('retoma_sem_duplicar: resposta perdida em %s', async (onde, passo) => {
  perder = [onde]
  abrir('/compras/recebida')
  await preencher()
  await screen.findByText(new RegExp(`parou no passo .*${passo}`))
  // A tela volta do zero, como quem saiu e abriu de novo.
  cleanup()
  abrir('/compras/recebida')
  fireEvent.click(await screen.findByRole('button', { name: 'Continuar de onde parou' }))
  await screen.findByText('Compra 12 criada, enviada e recebida.')
  expect(criadas).toBe(1)
  expect(caminhos()).toEqual(['/compras', '/compras/c/envio', '/compras/c/recebimentos'])
})

it('texto_para_copiar', async () => {
  const copiar = vi.fn(async () => {})
  vi.stubGlobal('navigator', { clipboard: { writeText: copiar } })
  compra = nova('rascunho', 'só da papelaria')
  abrir('/compras/c')
  const texto = await screen.findByLabelText<HTMLTextAreaElement>('Texto')
  expect(texto.value).toBe('Olá! Gostaria de fazer este pedido:\n- Papel: 2 embalagens de 500 folha (1000 folha)\n\nPode confirmar o preço e o prazo?')
  fireEvent.click(screen.getByRole('button', { name: 'Copiar para o WhatsApp' }))
  await screen.findByText(/Texto copiado/)
  expect(copiar).toHaveBeenCalledWith(texto.value)
})

it('recebe em parte e pede confirmação do excedente, com a mesma chave', async () => {
  compra = nova('enviada')
  const chamadas: { chave: string; corpo: Record<string, unknown> }[] = []
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    if (opcoes.method !== 'POST') return servidor(url, opcoes)
    chamadas.push({ chave: (opcoes.headers as Record<string, string>)['Idempotency-Key'], corpo: JSON.parse(opcoes.body as string) })
    return chamadas.length === 1
      ? json({ errors: { 'itens[0].quantidade': ['Passa do que falta receber. Confirme o excedente para registrar.'] } }, 422)
      : json(nova('recebida', '', 1200), 201)
  })
  abrir('/compras/c')
  fireEvent.click(await screen.findByRole('button', { name: 'Receber' }))
  fireEvent.change(screen.getByLabelText('Papel (folha)'), { target: { value: '1200' } })
  fireEvent.click(screen.getByRole('button', { name: 'Registrar recebimento' }))
  fireEvent.click(await screen.findByRole('button', { name: 'Registrar o excedente' }))
  await screen.findByText('Compra recebida por inteiro.')
  await waitFor(() => expect(chamadas.map((c) => c.corpo.confirmarExcedente)).toEqual([false, true]))
  expect(chamadas[1].chave).toBe(chamadas[0].chave)
})
