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
} as const

export type Area = keyof typeof acessos

export const podeAcessar = (papeis: readonly string[], area: Area) => acessos[area].some((p) => papeis.includes(p))
