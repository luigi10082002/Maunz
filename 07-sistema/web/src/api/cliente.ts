import { config } from '../config'
import type { components } from './esquema'

export type Eu = components['schemas']['EuResposta']

/** Falha da API em Problem Details. */
export class ErroDaApi extends Error {
  status: number
  constructor(status: number, mensagem: string) {
    super(mensagem)
    this.status = status
  }
}

export async function obterEu(token: string): Promise<Eu> {
  const resposta = await fetch(`${config.apiUrl}/api/v1/eu`, { headers: { Authorization: `Bearer ${token}` } })
  if (!resposta.ok) {
    const problema = await resposta.json().catch(() => null)
    throw new ErroDaApi(resposta.status, problema?.title ?? `Erro ${resposta.status}`)
  }
  return resposta.json()
}
