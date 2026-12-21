import { config } from '../config'
import type { components } from './esquema'

export type Eu = components['schemas']['EuResposta']
export type Cliente = components['schemas']['ClienteResposta']
export type Fornecedor = components['schemas']['FornecedorResposta']

/** Falha da API em Problem Details; `erros` traz as mensagens por campo (422 e 409 de repetido). */
export class ErroDaApi extends Error {
  status: number
  erros: Record<string, string[]>
  constructor(status: number, mensagem: string, erros: Record<string, string[]> = {}) {
    super(mensagem)
    this.status = status
    this.erros = erros
  }
}

export type Pagina<T> = { itens: T[]; total: number; pagina: number; tamanho: number }

function mensagemPadrao(status: number): string {
  if (status === 401) return 'Sua sessão acabou. Entre de novo.'
  if (status === 403) return 'Você não tem acesso a isso.'
  if (status === 404) return 'Não encontramos este cadastro.'
  return 'Algo deu errado. Tente de novo.'
}

/** Chama a API com o token; devolve o JSON (ou nada, no 204) e lança ErroDaApi nas falhas. */
export async function chamar<T>(token: string, metodo: string, caminho: string, corpo?: unknown, sinal?: AbortSignal): Promise<T> {
  let resposta: Response
  try {
    resposta = await fetch(`${config.apiUrl}${caminho}`, {
      method: metodo,
      signal: sinal,
      headers: { Authorization: `Bearer ${token}`, ...(corpo === undefined ? {} : { 'Content-Type': 'application/json' }) },
      body: corpo === undefined ? undefined : JSON.stringify(corpo),
    })
  } catch (erro) {
    if (erro instanceof DOMException && erro.name === 'AbortError') throw erro
    throw new ErroDaApi(0, 'Não conseguimos falar com o servidor. Confira a internet e tente de novo.')
  }
  if (!resposta.ok) {
    const problema = await resposta.json().catch(() => null)
    const erros = problema?.errors as Record<string, string[]> | undefined
    const util = resposta.status === 409 || resposta.status === 422
    throw new ErroDaApi(resposta.status, util && problema?.title ? problema.title : mensagemPadrao(resposta.status), erros)
  }
  return resposta.status === 204 ? (undefined as T) : resposta.json()
}

export const obterEu = (token: string) => chamar<Eu>(token, 'GET', '/api/v1/eu')
