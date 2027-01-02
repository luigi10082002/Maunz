import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { rotas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

const json = (corpo: unknown, status = 200) => new Response(JSON.stringify(corpo), { status })
const pagina = (itens: unknown[]) => json({ itens, total: itens.length, pagina: 1, tamanho: 20 })

const pedido = { id: 'p1', clienteId: 'c1', cliente: 'Maria Souza', clienteVersao: 3, tipo: 'exclusao', status: 'pendente', motivo: null, pedidoEm: '2027-01-01T12:00:00Z', atendidoEm: null }
const usuario = { id: 'u1', nome: 'Ana Admin', email: 'ana@exemplo.test', telefone: null, ativo: true, papeis: ['admin'], criadoEm: '2027-01-01T12:00:00Z' }

const chamadas: { metodo: string; url: string; corpo?: string }[] = []
let responder: (url: string, metodo: string) => Response

function abrir(caminho: string, papel: string) {
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: [papel] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: [caminho] })} />
    </SessaoContexto.Provider>,
  )
}

beforeEach(() => {
  chamadas.length = 0
  responder = (url) =>
    url.includes('/usuarios') ? pagina([usuario])
    : url.includes('/auditoria') ? pagina([{ id: 'a1', usuarioId: 'u1', tabela: 'cliente', registroId: 'c1', acao: 'alterou', alteracoes: { campos: ['nome'] }, criadoEm: '2027-01-01T12:00:00Z' }])
    : pagina([pedido])
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    chamadas.push({ metodo: opcoes.method!, url, corpo: opcoes.body as string })
    return responder(url, opcoes.method!)
  })
  // O jsdom não abre o <dialog> sozinho.
  HTMLDialogElement.prototype.showModal = function () {
    this.open = true
  }
  HTMLDialogElement.prototype.close = function () {
    this.open = false
    this.dispatchEvent(new Event('close'))
  }
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} }))
})
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

describe('CA250', () => {
  it('anonimizar_exige_confirmacao', async () => {
    let versao = 3
    responder = (_, metodo) => {
      if (metodo !== 'POST') return pagina([{ ...pedido, clienteVersao: versao }])
      if (versao === 3) {
        versao = 4
        return json({ title: 'O cadastro mudou.' }, 409)
      }
      return json({ clienteId: 'c1', anonimizadoEm: '2027-01-01T12:00:00Z', conta: 'removida' })
    }
    abrir('/lgpd', 'papeleiro')
    fireEvent.click(await screen.findByRole('button', { name: 'Anonimizar' }, { timeout: 5000 }))
    const dialogo = screen.getByRole('dialog')
    expect(dialogo.textContent).toContain('Perde-se:')
    expect(dialogo.textContent).toContain('Fica:')
    const botao = within(dialogo).getByRole('button', { name: 'Anonimizar de vez' }) as HTMLButtonElement
    const campo = within(dialogo).getByLabelText(/Digite o nome/)
    expect(botao.disabled).toBe(true)
    fireEvent.change(campo, { target: { value: 'Maria' } })
    expect(botao.disabled).toBe(true)
    fireEvent.submit(campo.closest('form')!)
    expect(chamadas.filter((c) => c.metodo === 'POST')).toEqual([])

    fireEvent.change(campo, { target: { value: ' maria souza ' } })
    expect(botao.disabled).toBe(false)
    fireEvent.click(botao)
    // 409: relê a versão e mantém o digitado.
    await within(dialogo).findByRole('alert')
    await waitFor(() => expect(botao.disabled).toBe(false))
    fireEvent.click(botao)
    expect((await within(dialogo).findByRole('status')).textContent).toContain('A conta de login foi removida.')
    expect(chamadas.filter((c) => c.metodo === 'POST').map((c) => c.corpo)).toEqual(['{"versao":3,"confirmacao":true}', '{"versao":4,"confirmacao":true}'])
  })

  it('anonimizar_exige_confirmacao: recusa pede motivo', async () => {
    abrir('/lgpd', 'papeleiro')
    fireEvent.click(await screen.findByRole('button', { name: 'Recusar' }, { timeout: 5000 }))
    fireEvent.click(screen.getByRole('button', { name: 'Recusar pedido' }))
    expect(screen.getByText('Informe o motivo.')).toBeTruthy()
    expect(chamadas.filter((c) => c.metodo === 'POST')).toEqual([])
    fireEvent.change(screen.getByLabelText(/Motivo/), { target: { value: 'Há cobrança em aberto.' } })
    fireEvent.click(screen.getByRole('button', { name: 'Recusar pedido' }))
    await screen.findByText('Pedido recusado.')
    expect(chamadas.find((c) => c.metodo === 'POST')?.url).toContain('/api/v1/pedidos-de-dados/p1/recusa')
  })

  it('auditoria_filtra', async () => {
    abrir('/auditoria', 'admin')
    const tabela = await screen.findByRole('table', { name: 'Auditoria' }, { timeout: 5000 })
    await waitFor(() => expect(tabela.textContent).toContain('Ana Admin'))
    for (const [rotulo, valor] of [['De', '2027-01-01'], ['Até', '2027-01-31'], ['Usuário', 'u1'], ['Ação', 'alterou'], ['Entidade', 'cliente']])
      fireEvent.change(screen.getByLabelText(rotulo), { target: { value: valor } })
    await waitFor(() => expect(chamadas.at(-1)!.url).toContain('/api/v1/auditoria?pagina=1&tamanho=20&de=2027-01-01&ate=2027-01-31&usuarioId=u1&acao=alterou&tabela=cliente'))
    fireEvent.change(screen.getByLabelText('Até'), { target: { value: '2026-12-01' } })
    expect(screen.getByRole('alert').textContent).toBe('O fim é antes do começo.')
    expect(screen.queryByRole('table')).toBeNull()
  })

  it('usuarios_so_admin', async () => {
    abrir('/usuarios', 'admin')
    const tabela = await screen.findByRole('table', { name: 'Usuários' }, { timeout: 5000 })
    expect(tabela.textContent).toContain('ana@exemplo.test')
    expect(screen.getByRole('link', { name: 'abrir o Keycloak' }).getAttribute('href')).toBe('http://localhost:8080/admin/maunz/console/')
    for (const papel of ['papeleiro', 'estoque', 'financeiro', 'cliente']) {
      cleanup()
      chamadas.length = 0
      abrir('/usuarios', papel)
      expect(screen.getByRole('alert').textContent).toContain('Você não tem acesso')
      expect(chamadas).toEqual([])
    }
  })
})
