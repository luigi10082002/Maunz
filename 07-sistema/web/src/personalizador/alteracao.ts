// A peça de uma alteração: o que a tela mostra a partir do item gravado e o item que volta para o servidor.
import type { ItemEntrada, Modelo } from '../api/cliente'
import { lerFundos, type Fundos } from './fotos'
import { escolhasIniciais, type Escolhas } from './regras'
import { daApi, type Texto, type TextoEntrada } from './textos'

export type Estado = { escolhas: Escolhas; quantidade: number; textos: Texto[]; fundos: Fundos }

export function estadoDe(modelo: Modelo, item: ItemEntrada, removidas: string[]): Estado {
  const marcadas = new Set(item.opcoes)
  const doItem: Escolhas = {}
  for (const parte of modelo.partes) {
    const opcao = parte.opcoes.find((o) => marcadas.has(o.id))
    if (opcao) doItem[parte.id] = opcao.id
  }
  const gravados = lerFundos(item.personalizacao?.fundos)
  const guardado = (f: Fundos['frente']) => (f && !removidas.includes(f.arquivoId) ? f : null)
  return {
    escolhas: escolhasIniciais(modelo, doItem),
    quantidade: Number(item.quantidade),
    textos: daApi(item.personalizacao?.itens),
    fundos: { frente: guardado(gravados.frente), verso: guardado(gravados.verso) },
  }
}

const igual = (a: unknown, b: unknown) => JSON.stringify(a) === JSON.stringify(b)

/** Os textos só precisam ser medidos de novo quando eles ou as escolhas mudaram. */
export const textosMudaram = (antes: Estado, depois: Estado) => !igual(antes.textos, depois.textos) || (depois.textos.length > 0 && !igual(antes.escolhas, depois.escolhas))

/** O que não mudou vai como veio: o servidor reconhece a peça e mantém o preço combinado. */
export function itemAlterado(item: ItemEntrada, antes: Estado, depois: Estado, textos?: TextoEntrada[]): ItemEntrada {
  return {
    ...item,
    quantidade: depois.quantidade,
    opcoes: igual(antes.escolhas, depois.escolhas) ? item.opcoes : Object.values(depois.escolhas).filter(Boolean),
    personalizacao: { ...item.personalizacao, ...(textos && { itens: textos }), ...(!igual(antes.fundos, depois.fundos) && { fundos: depois.fundos }) },
  }
}
