import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import axe from 'axe-core'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { Entrada } from './App'
import { rotas, rotasPublicas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

type Pedido = { id: string; tipo: string; status: string; pedidoEm: string; atendidoEm: null; motivo: null }

const pedido = (tipo: string, status: string): Pedido => ({ id: tipo, tipo, status, pedidoEm: '2027-01-01T12:00:00Z', atendidoEm: null, motivo: null })

/** API de mentira: guarda os pedidos feitos; "semConfirmar" responde 403 como o servidor. */
function servir({ texto = '', semConfirmar = false } = {}) {
  const pedidos: Pedido[] = []
  const chamadas: string[] = []
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    const caminho = new URL(url, 'http://teste').pathname
    chamadas.push(`${opcoes.method} ${caminho}`)
    if (caminho.endsWith('/privacidade')) return new Response(JSON.stringify({ texto }))
    if (caminho.endsWith('/copia')) return new Response('zip')
    if (semConfirmar) return new Response('{}', { status: 403 })
    if (opcoes.method === 'POST') {
      const { tipo } = JSON.parse(opcoes.body as string) as { tipo: string }
      pedidos.unshift(pedido(tipo, tipo === 'copia' ? 'concluido' : 'pendente'))
    }
    return new Response(JSON.stringify(opcoes.method === 'POST' ? pedidos[0] : pedidos))
  })
  return chamadas
}

function abrir() {
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: ['cliente'] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: ['/minha-conta'] })} />
    </SessaoContexto.Provider>,
  )
}

beforeEach(() => vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} })))
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

it('copia_baixa', async () => {
  const chamadas = servir()
  URL.createObjectURL = () => 'blob:copia'
  const clique = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined)
  abrir()

  fireEvent.click(await screen.findByRole('button', { name: 'Pedir cópia' }))
  fireEvent.click(await screen.findByRole('button', { name: 'Baixar ZIP' }))

  await waitFor(() => expect(clique).toHaveBeenCalled())
  expect((clique.mock.contexts[0] as HTMLAnchorElement).download).toBe('meus-dados.zip')
  expect(chamadas).toContain('GET /api/v1/eu/dados/copia/copia')
})

it('exclusao_pendente', async () => {
  const chamadas = servir({ texto: '<b>Política</b>' })
  HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
    this.open = true
  }
  HTMLDialogElement.prototype.close ??= function (this: HTMLDialogElement) {
    this.open = false
  }
  abrir()

  fireEvent.click(await screen.findByRole('button', { name: 'Pedir exclusão' }))
  expect(chamadas.some((c) => c.startsWith('POST'))).toBe(false)
  fireEvent.click(screen.getByRole('button', { name: 'Pedir a exclusão' }))

  expect(await screen.findByText(/Esperando a papelaria confirmar/)).toBeTruthy()
  expect(screen.queryByRole('button', { name: 'Pedir exclusão' })).toBeNull()
  expect(screen.getByText('<b>Política</b>')).toBeTruthy() // texto, não HTML
})

it('sem_email_confirmado_mostra_como_confirmar', async () => {
  servir({ semConfirmar: true })
  abrir()

  expect(await screen.findByRole('heading', { name: 'Confirme seu e-mail' })).toBeTruthy()
  expect(await screen.findByText('A papelaria ainda não publicou a política de privacidade.')).toBeTruthy()
  expect(screen.queryByRole('button')?.textContent).not.toContain('Pedir')
  const { violations } = await axe.run(document.body, { rules: { 'color-contrast': { enabled: false } } })
  expect(violations.map((v) => v.id)).toEqual([])
})

it('privacidade_sem_login', async () => {
  const chamadas = servir({ texto: '<b>Política</b>' })
  render(<RouterProvider router={createMemoryRouter(rotasPublicas(<Entrada />), { initialEntries: ['/'] })} />)

  fireEvent.click(screen.getByRole('link', { name: 'Privacidade' }))

  expect(await screen.findByText('<b>Política</b>')).toBeTruthy()
  expect(screen.getByRole('heading', { level: 1, name: 'Política de privacidade' })).toBeTruthy()
  expect(chamadas).toContain('GET /api/v1/papelaria/privacidade')
})
