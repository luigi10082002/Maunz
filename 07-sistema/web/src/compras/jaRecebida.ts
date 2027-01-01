import { chamar, ErroDaApi, type Compra, type CompraEntrada, type CompraResumo, type Pagina } from '../api/cliente'

/*
 * "Compra já recebida" (RN81) não tem rota própria: a tela cria, envia e recebe. O andamento fica no aparelho para retomar
 * sem duplicar: criar não aceita Idempotency-Key, então a referência vai na observação; enviar segue a situação da compra;
 * receber repete a mesma chave.
 */
export type Andamento = {
  ref: string
  chave: string
  recebidoEm: string
  corpo: CompraEntrada
  /** Já houve um pedido de criação: antes de outro, procura a compra. */
  tentou: boolean
  compraId?: string
  numero?: number
  passo: 1 | 2 | 3
}

export const PASSOS = { 1: 'criar a compra', 2: 'enviar ao fornecedor', 3: 'receber o material' }
const CHAVE = 'maunz:compra-ja-recebida'

export function lerAndamento(): Andamento | null {
  try {
    return JSON.parse(localStorage.getItem(CHAVE) ?? 'null')
  } catch {
    return null
  }
}
const guardar = (a: Andamento) => localStorage.setItem(CHAVE, JSON.stringify(a))
export const esquecerAndamento = () => localStorage.removeItem(CHAVE)

export function novoAndamento(corpo: CompraEntrada, recebidoEm: string): Andamento {
  const ref = `ref. ${crypto.randomUUID().slice(0, 8)}`
  const observacao = [corpo.observacao, `Compra já recebida (${ref})`].filter(Boolean).join('\n')
  return { ref, chave: crypto.randomUUID(), recebidoEm, corpo: { ...corpo, observacao }, tentou: false, passo: 1 }
}

/** A compra criada quando a resposta se perdeu: está entre as mais novas do fornecedor. */
async function procurar(token: string, a: Andamento) {
  const { itens } = await chamar<Pagina<CompraResumo>>(token, 'GET', `/api/v1/compras?fornecedorId=${a.corpo.fornecedorId}&tamanho=20`)
  for (const { id } of itens) {
    const compra = await chamar<Compra>(token, 'GET', `/api/v1/compras/${id}`)
    if (compra.observacao?.includes(a.ref)) return compra
  }
}

/** Faz o que falta, guardando o passo a cada avanço (o objeto é atualizado junto). */
export async function continuar(token: string, a: Andamento): Promise<Compra> {
  if (!a.compraId) {
    let criada = a.tentou ? await procurar(token, a) : undefined
    if (!criada) {
      a.tentou = true
      guardar(a)
      criada = await chamar<Compra>(token, 'POST', '/api/v1/compras', a.corpo)
    }
    Object.assign(a, { compraId: criada.id, numero: Number(criada.numero), passo: 2 })
    guardar(a)
  }
  const caminho = `/api/v1/compras/${a.compraId}`
  let compra = await chamar<Compra>(token, 'GET', caminho)
  if (compra.status === 'rascunho') compra = await chamar<Compra>(token, 'POST', `${caminho}/envio`, { versao: compra.versao })
  a.passo = 3
  guardar(a)
  if (compra.status === 'enviada') {
    const itens = compra.itens.map((i) => ({ itemId: i.id, quantidade: Number(i.quantidadeTotal) }))
    compra = await chamar<Compra>(token, 'POST', `${caminho}/recebimentos`, { recebidoEm: a.recebidoEm, itens, confirmarExcedente: false }, undefined, a.chave)
  }
  if (compra.status !== 'recebida') throw new ErroDaApi(409, 'A compra mudou em outro lugar. Confira a tela dela e termine por lá.')
  esquecerAndamento()
  return compra
}
