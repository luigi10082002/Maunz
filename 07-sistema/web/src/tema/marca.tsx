// Armazém e componente juntos: o recarregamento rápido não se aplica.
/* oxlint-disable react/only-export-components */
import { useSyncExternalStore } from 'react'
import { chamar } from '../api/cliente'
import type { components } from '../api/esquema'
import { config } from '../config'
import { aplicarTema, type Tema } from './aplicarTema'

export type TemaResposta = components['schemas']['TemaResposta']

type Marca = { nome: string; logotipo: string | null }

const CHAVE = 'maunz:marca'
const neutra: Marca = { nome: '', logotipo: null }
const ouvintes = new Set<() => void>()

function guardada(): Marca {
  try {
    return { ...neutra, ...(JSON.parse(localStorage.getItem(CHAVE) ?? '{}') as Partial<Marca>) }
  } catch {
    return neutra
  }
}

let atual = guardada()

/** Aplica o que a API devolveu (cores, fontes, nome e logotipo) e guarda para a próxima abertura. */
export function aplicarResposta({ tema, nome, logotipo }: TemaResposta) {
  aplicarTema(tema as Tema)
  atual = { nome, logotipo: logotipo ? `${config.apiUrl}${logotipo}` : null }
  try {
    localStorage.setItem(CHAVE, JSON.stringify(atual))
  } catch {
    // Sem armazenamento: vale só nesta abertura.
  }
  ouvintes.forEach((avisar) => avisar())
}

/** Busca o tema, sem login. Se falhar, fica o último guardado. */
export async function carregarTema() {
  try {
    aplicarResposta(await chamar<TemaResposta>('', 'GET', '/api/v1/tema'))
  } catch {
    // API fora do ar: a tela de entrada já avisa o que for preciso.
  }
}

const assinar = (avisar: () => void) => {
  ouvintes.add(avisar)
  return () => void ouvintes.delete(avisar)
}

/** O logotipo da papelaria; sem ele, o nome do sistema. */
export function Logotipo() {
  const { nome, logotipo } = useSyncExternalStore(assinar, () => atual)
  return logotipo ? <img className="logotipo" src={logotipo} alt={nome || 'Maunz'} /> : 'Maunz'
}
