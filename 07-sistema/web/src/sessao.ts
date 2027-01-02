import { createContext, useContext } from 'react'
import type { Eu } from './api/cliente'

export type Sessao = {
  eu: Eu
  /** Token atual; lança se a sessão acabou. */
  token: () => Promise<string>
}

export const SessaoContexto = createContext<Sessao | null>(null)

/** Nulo para quem não entrou (catálogo e montagem). */
export const useSessaoOpcional = () => useContext(SessaoContexto)

export function useSessao(): Sessao {
  const sessao = useContext(SessaoContexto)
  if (!sessao) throw new Error('Fora da sessão')
  return sessao
}

/** O que cada papel pode abrir. O servidor confere de novo em toda rota. */
export const acessos = {
  catalogo: ['cliente'],
  meusPedidos: ['cliente'],
  minhaConta: ['cliente'],
  painel: ['papeleiro', 'financeiro', 'estoque'],
  clientes: ['papeleiro'],
  fornecedores: ['papeleiro', 'estoque'],
  insumos: ['papeleiro', 'estoque'],
  modelos: ['papeleiro'],
  papeis: ['papeleiro'],
  pedidos: ['papeleiro'],
  producao: ['papeleiro'],
  cobrancas: ['papeleiro', 'financeiro'],
  contasPagar: ['papeleiro', 'financeiro'],
  caixa: ['papeleiro', 'financeiro'],
  relatorios: ['papeleiro', 'financeiro', 'estoque'],
  compras: ['papeleiro', 'estoque'],
  estoque: ['papeleiro', 'estoque'],
  aparencia: ['papeleiro'],
  configuracoes: ['papeleiro'],
  // O admin também tem o papel papeleiro no Keycloak; usuários e auditoria são só dele (RN120).
  titulares: ['papeleiro'],
  usuarios: ['admin'],
  auditoria: ['admin'],
} as const

export type Area = keyof typeof acessos

export const podeAcessar = (papeis: readonly string[], area: Area) => acessos[area].some((p) => papeis.includes(p))

/** Menu do topo, na ordem em que aparece. Tela nova entra aqui, em `acessos` e em rotas.tsx. */
const menu: { area: Area; para: string; texto: string }[] = [
  { area: 'catalogo', para: '/catalogo', texto: 'Modelos' },
  { area: 'meusPedidos', para: '/meus-pedidos', texto: 'Meus pedidos' },
  { area: 'minhaConta', para: '/minha-conta', texto: 'Minha conta' },
  { area: 'pedidos', para: '/pedidos', texto: 'Pedidos' },
  { area: 'producao', para: '/producao', texto: 'Produção' },
  { area: 'cobrancas', para: '/cobrancas', texto: 'Cobranças' },
  { area: 'contasPagar', para: '/contas-pagar', texto: 'Contas a pagar' },
  { area: 'caixa', para: '/caixa', texto: 'Caixa' },
  { area: 'compras', para: '/compras', texto: 'Compras' },
  { area: 'estoque', para: '/estoque', texto: 'Estoque' },
  { area: 'relatorios', para: '/relatorios', texto: 'Relatórios' },
  { area: 'clientes', para: '/clientes', texto: 'Clientes' },
  { area: 'fornecedores', para: '/fornecedores', texto: 'Fornecedores' },
  { area: 'insumos', para: '/insumos', texto: 'Insumos' },
  { area: 'papeis', para: '/papeis', texto: 'Papéis' },
  { area: 'modelos', para: '/modelos', texto: 'Modelos' },
  { area: 'aparencia', para: '/aparencia', texto: 'Aparência' },
  { area: 'configuracoes', para: '/configuracoes', texto: 'Configurações' },
  // "LGPD", para não se confundir com os pedidos de peças.
  { area: 'titulares', para: '/lgpd', texto: 'LGPD' },
  { area: 'usuarios', para: '/usuarios', texto: 'Usuários' },
  { area: 'auditoria', para: '/auditoria', texto: 'Auditoria' },
]

// Quem também é papeleiro fica com um "Modelos" só, o do cadastro, e um "Pedidos" só, o da papelaria.
const trocadas: Partial<Record<Area, Area>> = { catalogo: 'modelos', meusPedidos: 'pedidos', minhaConta: 'pedidos' }

export const menuDe = (papeis: readonly string[]) =>
  menu.filter((i) => {
    const troca = trocadas[i.area]
    return podeAcessar(papeis, i.area) && !(troca && podeAcessar(papeis, troca))
  })
