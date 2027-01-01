import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { rotas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

// O desenho da peça pede canvas e WebGL, que o jsdom não tem.
vi.mock('./personalizador/Visor', () => ({ Visor: () => null }))

const json = (corpo: unknown, status = 200) => new Response(JSON.stringify(corpo), { status })

const pedido = {
  id: '1', numero: 7, situacao: 'aguardando_sinal', total: 100, versao: 3, devolucao: null,
  itens: [{ id: 'i', modeloId: 'm', modelo: 'Caderno', quantidade: 1, precoUnitario: 100, opcoes: [], personalizacao: {}, fotosRemovidas: [] }],
}
const cobrancas = {
  situacao: 'aguardando_sinal', total: 100, sinal: 50, recebido: 0, aPagar: 100, entregaPrevista: '2027-01-20',
  cobrancas: [
    { id: 's', tipo: 'sinal', valor: 50, vencimento: null, cancelada: false, recebimentos: [] },
    { id: 'r', tipo: 'saldo', valor: 50, vencimento: '2027-01-20', cancelada: false, recebimentos: [] },
  ],
}

function servidor() {
  let aceitoEm: string | null = null
  const enviados: unknown[] = []
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    if (url.includes('/modelos/')) return json({}, 404)
    if (url.endsWith('/cobrancas')) return json(cobrancas)
    if (url.endsWith('/aceitas')) return json([{ nome: 'Pix', maximoParcelas: 1 }, { nome: 'Cartão de crédito', maximoParcelas: 3 }])
    if (url.endsWith('/termos/aceite')) {
      enviados.push(JSON.parse(opcoes.body as string))
      aceitoEm = '2027-01-01T12:00:00Z'
    }
    if (url.includes('/termos')) return json({ versao: 2, texto: 'Sinal não volta depois da compra.', aceitoEm, versaoAceita: aceitoEm ? 2 : null })
    if (url.endsWith('/solicitacoes')) return json([])
    if (url.endsWith('/comentarios')) return json([{ id: 'c', autor: 'Papelaria', texto: '<img src=x onerror=alert(1)>', criadoEm: '2027-01-01T12:00:00Z' }])
    return json(pedido)
  })
  return enviados
}

const abrir = () => {
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: ['cliente'] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: ['/meus-pedidos/1'] })} />
    </SessaoContexto.Provider>,
  )
}

beforeEach(() => {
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

it('cliente_aceita_termos', async () => {
  const enviados = servidor()
  abrir()

  const aceitar = await screen.findByRole('button', { name: 'Aceitar as regras' })
  const tela = () => document.body.textContent!.replace(/\s+/g, ' ')
  await screen.findByText('20/01/2027')
  expect(tela()).toContain('antes da produção')
  expect(tela()).toContain('vence em 20/01/2027')
  expect(tela()).toContain('R$ 50,00')
  expect(tela()).toContain('Cartão de crédito (até 3x)')
  expect(screen.queryByRole('button', { name: /pagar/i })).toBeNull()
  // O texto do comentário aparece como texto: nenhuma imagem é criada.
  expect(await screen.findByText('<img src=x onerror=alert(1)>')).toBeTruthy()
  expect(document.querySelector('img[src="x"]')).toBeNull()

  fireEvent.click(aceitar)
  expect((await screen.findByText(/Você aceitou em/)).textContent).toContain('01/01/2027')
  expect(screen.queryByRole('button', { name: 'Aceitar as regras' })).toBeNull()
  expect(enviados).toEqual([{ versao: 2 }])
})

/** Pedido fechado com uma solicitação aberta. */
function comSolicitacao(solicitacao: object) {
  const chamadas: { metodo: string; url: string; corpo?: unknown }[] = []
  let aberta = true
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    if (opcoes.method !== 'GET') {
      chamadas.push({ metodo: opcoes.method!, url, corpo: opcoes.body ? JSON.parse(opcoes.body as string) : undefined })
      aberta = false
      return opcoes.method === 'DELETE' ? new Response(null, { status: 204 }) : json({})
    }
    if (url.includes('/modelos/')) return json({}, 404)
    if (url.endsWith('/solicitacoes')) return json(aberta ? [solicitacao] : [])
    if (url.endsWith('/cobrancas')) return json(cobrancas)
    if (url.endsWith('/aceitas') || url.endsWith('/comentarios')) return json([])
    if (url.includes('/termos')) return json({ versao: 1, texto: 'Regras.', aceitoEm: '2027-01-01T12:00:00Z', versaoAceita: 1 })
    return json(pedido)
  })
  return chamadas
}

const solicitacao = { id: 'sol', tipo: 'alteracao', descricao: 'Trocar o elástico', totalAtual: 100, novoTotal: null, novaEntrega: null, resposta: null, versaoPedido: 4 }

it('proposta_antes_e_depois', async () => {
  const chamadas = comSolicitacao({
    ...solicitacao, situacao: 'aguardando_cliente', novoTotal: 130, novaEntrega: '2027-02-05', resposta: 'Tem acréscimo.', itensPropostos: pedido.itens,
  })
  abrir()

  const texto = (nome: string) => screen.getByRole('group', { name: nome }).textContent!.replace(/\s+/g, ' ')
  await screen.findByRole('group', { name: 'Como fica' })
  expect(texto('Como está')).toContain('1 x Caderno')
  expect(texto('Como está')).toContain('Total: R$ 100,00')
  expect(texto('Como está')).toContain('20/01/2027')
  expect(texto('Como fica')).toContain('1 x Caderno')
  expect(texto('Como fica')).toContain('Total: R$ 130,00')
  expect(texto('Como fica')).toContain('05/02/2027')
  expect(screen.queryByRole('button', { name: 'Retirar a solicitação' })).toBeNull()
  expect(screen.queryByRole('button', { name: 'Cancelar o pedido' })).toBeNull()

  fireEvent.click(screen.getByRole('button', { name: 'Confirmar a proposta' }))
  expect(chamadas).toEqual([])
  fireEvent.click(screen.getByRole('button', { name: 'Sim, confirmar' }))
  await screen.findByText('Proposta confirmada. O pedido foi atualizado.')
  expect(chamadas).toMatchObject([{ metodo: 'POST', corpo: { confirma: true, versao: 4 } }])
})

it('retirar_sem_resposta', async () => {
  const chamadas = comSolicitacao({ ...solicitacao, situacao: 'pendente' })
  abrir()

  fireEvent.click(await screen.findByRole('button', { name: 'Retirar a solicitação' }))
  expect(chamadas).toEqual([])
  fireEvent.click(screen.getByRole('button', { name: 'Retirar' }))
  await screen.findByText('Solicitação retirada.')
  expect(chamadas[0].metodo).toBe('DELETE')
  expect(chamadas[0].url).toContain('/api/v1/solicitacoes/sol?versao=4')
  expect(await screen.findByRole('button', { name: 'Pedir alteração' })).toBeTruthy()
})

it('pedido_de_outro_404', async () => {
  vi.stubGlobal('fetch', async () => json({ title: 'Pedido não encontrado.' }, 404))
  abrir()
  expect(await screen.findByText('Não encontramos este pedido.')).toBeTruthy()
  expect(screen.queryByRole('heading', { name: 'Comentários' })).toBeNull()
})
