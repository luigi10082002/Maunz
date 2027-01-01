// A montagem do cliente: guardada no aparelho até o login e gravada como rascunho na conta.
import { chamar, ErroDaApi, type ItemEntrada, type Pedido } from '../api/cliente'
import { paraEntrada } from '../paginas/itens'
import type { Escolhas } from './regras'
import type { Fundos } from './fotos'
import type { Texto } from './textos'

export type Montagem = {
  quantidade: string
  diferente: string
  escolhas: Escolhas | null
  textos?: Texto[]
  fundos?: Fundos
  etapa: number
  /** O rascunho em que ela já foi gravada, para salvar de novo sem criar outro. */
  pedidoId?: string
  itemId?: string
}

const PREFIXO = 'maunz:catalogo:'
const NOVA: Montagem = { quantidade: '1', diferente: '', escolhas: null, etapa: 0 }

export function lerMontagem(modeloId: string): Montagem {
  try {
    return { ...NOVA, ...(JSON.parse(localStorage.getItem(PREFIXO + modeloId) ?? '{}') as Partial<Montagem>) }
  } catch {
    return NOVA
  }
}

export function guardarMontagem(modeloId: string, montagem: Montagem) {
  try {
    localStorage.setItem(PREFIXO + modeloId, JSON.stringify(montagem))
  } catch {
    // Sem armazenamento (modo restrito): vale enquanto a página estiver aberta.
  }
}

export const apagarMontagem = (modeloId: string) => localStorage.removeItem(PREFIXO + modeloId)

/** Ao sair da conta: o que já está num rascunho não fica no aparelho para a próxima pessoa. */
export function apagarMontagensSalvas() {
  Object.keys(localStorage)
    .filter((chave) => chave.startsWith(PREFIXO) && /"(pedidoId|arquivoId)"/.test(localStorage.getItem(chave) ?? ''))
    .forEach((chave) => localStorage.removeItem(chave))
}

async function rascunhoDeAntes(token: string, id: string): Promise<Pedido | undefined> {
  try {
    const pedido = await chamar<Pedido>(token, 'GET', `/api/v1/pedidos/${id}`)
    return pedido.situacao === 'rascunho' ? pedido : undefined
  } catch (erro) {
    // Apagado, ou de outra conta que usou este aparelho.
    if (erro instanceof ErroDaApi && erro.status === 404) return undefined
    throw erro
  }
}

/** Troca o item no rascunho de antes (mantendo os outros) ou cria o rascunho. */
export async function gravarRascunho(
  token: string,
  montagem: Montagem,
  item: ItemEntrada,
  /** A posição do item na lista enviada, para achar os erros dele num 422. */
  aoEnviar: (indice: number) => void = () => {},
): Promise<{ pedido: Pedido; itemId: string }> {
  const antes = montagem.pedidoId ? await rascunhoDeAntes(token, montagem.pedidoId) : undefined
  if (!antes) {
    aoEnviar(0)
    const pedido = await chamar<Pedido>(token, 'POST', '/api/v1/pedidos', { itens: [item] })
    return { pedido, itemId: pedido.itens[0].id }
  }
  const posicao = antes.itens.findIndex((i) => i.id === montagem.itemId)
  const itens = antes.itens.map(paraEntrada)
  // O que o item já tem e esta tela não mandou (fotos, textos não mexidos) continua.
  if (posicao >= 0) itens[posicao] = { ...item, id: antes.itens[posicao].id, personalizacao: { ...antes.itens[posicao].personalizacao, ...item.personalizacao } }
  else itens.push(item)
  aoEnviar(posicao >= 0 ? posicao : itens.length - 1)
  const pedido = await chamar<Pedido>(token, 'PUT', `/api/v1/pedidos/${antes.id}/itens`, { versao: antes.versao, itens })
  return { pedido, itemId: pedido.itens[posicao >= 0 ? posicao : pedido.itens.length - 1].id }
}
