import { createContext, useContext } from 'react'
import type { Eu } from './api/cliente'

export type Sessao = {
  eu: Eu
  /** Token atual; lança se a sessão acabou. */
  token: () => Promise<string>
}

export const SessaoContexto = createContext<Sessao | null>(null)

export function useSessao(): Sessao {
  const sessao = useContext(SessaoContexto)
  if (!sessao) throw new Error('Fora da sessão')
  return sessao
}

/** O que cada papel pode abrir. O servidor confere de novo em toda rota. */
export const acessos = {
  clientes: ['papeleiro'],
  fornecedores: ['papeleiro', 'estoque'],
  insumos: ['papeleiro', 'estoque'],
  modelos: ['papeleiro'],
  papeis: ['papeleiro'],
  pedidos: ['papeleiro'],
  aparencia: ['papeleiro'],
  configuracoes: ['papeleiro'],
} as const

export type Area = keyof typeof acessos

export const podeAcessar = (papeis: readonly string[], area: Area) => acessos[area].some((p) => papeis.includes(p))

/** Menu do topo, na ordem em que aparece. Tela nova entra aqui, em `acessos` e em rotas.tsx. */
const menu: { area: Area; para: string; texto: string }[] = [
  { area: 'pedidos', para: '/pedidos', texto: 'Pedidos' },
  { area: 'clientes', para: '/clientes', texto: 'Clientes' },
  { area: 'fornecedores', para: '/fornecedores', texto: 'Fornecedores' },
  { area: 'insumos', para: '/insumos', texto: 'Insumos' },
  { area: 'papeis', para: '/papeis', texto: 'Papéis' },
  { area: 'modelos', para: '/modelos', texto: 'Modelos' },
  { area: 'aparencia', para: '/aparencia', texto: 'Aparência' },
  { area: 'configuracoes', para: '/configuracoes', texto: 'Configurações' },
]

export const menuDe = (papeis: readonly string[]) => menu.filter((i) => podeAcessar(papeis, i.area))
