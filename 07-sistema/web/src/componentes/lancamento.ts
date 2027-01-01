// O que os lançamentos de dinheiro (cobranças e contas a pagar) têm em comum.
import { useRef, type KeyboardEvent } from 'react'
import type { FormaPagamento } from '../api/cliente'
import { avisoDeNumero, lerNumero } from '../numeros'
import type { Falha } from './useEnvio'

/** A mesma chave vale para toda nova tentativa do mesmo lançamento; só muda depois que o servidor resolve. */
export type Chaves = { de: (lancamento: string) => string; renovar: (lancamento: string) => void }

export function useChaves(): Chaves {
  const chaves = useRef(new Map<string, string>())
  return {
    de: (lancamento) => {
      if (!chaves.current.has(lancamento)) chaves.current.set(lancamento, crypto.randomUUID())
      return chaves.current.get(lancamento)!
    },
    renovar: (lancamento) => void chaves.current.delete(lancamento),
  }
}

export function lerValor(texto: string, campo: string, falha: Falha) {
  const valor = lerNumero(texto, 2)
  if (valor === undefined) falha(campo, avisoDeNumero(texto, '49,90', true))
  return valor
}

export const opcoesDeForma = (formas: FormaPagamento[]) => [
  { valor: '', texto: 'Escolha' },
  ...formas.filter((f) => f.ativo).map((f) => ({ valor: f.forma, texto: f.nome })),
]

/** Esc desiste do formulário na página; dentro de um diálogo, o Esc é dele. */
export const aoEsc = (fechar: () => void) => (e: KeyboardEvent) => {
  if (e.key === 'Escape' && !(e.target as Element).closest('dialog')) fechar()
}
