import { cleanup, render, screen, within } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { rotas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

const papeis = ['cliente', 'papeleiro', 'estoque', 'financeiro', 'admin']
const menus: Record<string, string[]> = {
  cliente: ['Modelos', 'Meus pedidos', 'Minha conta'],
  papeleiro: ['Pedidos', 'Produção', 'Cobranças', 'Contas a pagar', 'Caixa', 'Compras', 'Estoque', 'Relatórios', 'Clientes', 'Fornecedores', 'Insumos', 'Papéis', 'Modelos', 'Aparência', 'Configurações', 'LGPD'],
  estoque: ['Compras', 'Estoque', 'Relatórios', 'Fornecedores', 'Insumos'],
  financeiro: ['Cobranças', 'Contas a pagar', 'Caixa', 'Relatórios'],
  admin: ['Usuários', 'Auditoria'],
}
const enderecos: Record<string, string> = { Pedidos: '/pedidos', 'Produção': '/producao', 'Cobranças': '/cobrancas', 'Contas a pagar': '/contas-pagar', Caixa: '/caixa', Compras: '/compras', 'Relatórios': '/relatorios', 'Meus pedidos': '/meus-pedidos', 'Minha conta': '/minha-conta', Clientes: '/clientes', Fornecedores: '/fornecedores', Insumos: '/insumos', 'Papéis': '/papeis', Modelos: '/modelos', 'Aparência': '/aparencia', 'Configurações': '/configuracoes', LGPD: '/lgpd', 'Usuários': '/usuarios', Auditoria: '/auditoria' }

const buscar = vi.fn(async () => new Response(JSON.stringify({ itens: [], total: 0, pagina: 1, tamanho: 20 })))

function abrir(papel: string, caminho: string) {
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: [papel] } as Sessao['eu'], token: async () => 'token-de-teste' }
  return render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: [caminho] })} />
    </SessaoContexto.Provider>,
  )
}

beforeEach(() => {
  buscar.mockClear()
  vi.stubGlobal('fetch', buscar)
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} }))
})
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

describe('CA224', () => {
  it.each(papeis)('menu_por_papel: %s', (papel) => {
    abrir(papel, '/')
    const menu = screen.queryByRole('navigation', { name: 'Principal' })
    expect(menu ? within(menu).getAllByRole('link').map((l) => l.textContent) : []).toEqual(menus[papel])
  })

  const recusadas = papeis.flatMap((papel) =>
    Object.entries(enderecos)
      // O "Modelos" do cliente é o catálogo; o cadastro continua fechado.
      .filter(([tela]) => (papel === 'cliente' ? tela !== 'Meus pedidos' && tela !== 'Minha conta' : !menus[papel].includes(tela)))
      // Aparência e configurações são uma tela só, sem cadastro por item.
      .flatMap(([, base]) => (base === '/aparencia' || base === '/configuracoes' || base === '/meus-pedidos' || base === '/minha-conta' || base === '/producao' || base === '/cobrancas' || base === '/contas-pagar' || base === '/caixa' || base === '/relatorios' || base === '/lgpd' || base === '/usuarios' || base === '/auditoria' ? [base] : [base, `${base}/novo`, `${base}/1`]).map((caminho) => [papel, caminho])),
  )

  it.each(recusadas)('rota_protegida_sem_chamada: %s em %s', async (papel, caminho) => {
    abrir(papel, caminho)
    expect(screen.getByRole('alert').textContent).toContain('Você não tem acesso a esta tela.')
    await new Promise((pronto) => setTimeout(pronto, 0))
    expect(buscar).not.toHaveBeenCalled()
  })

  it('quem tem o papel chama a API (controle do teste acima)', async () => {
    abrir('papeleiro', '/clientes')
    await screen.findByText('Nenhum cliente cadastrado')
    expect(buscar).toHaveBeenCalled()
  })
})
