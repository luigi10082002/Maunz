// O que o cliente mudou no personalizador vira o texto da solicitação: a API de alteração leva texto e imagens.
import type { Modelo, Pedido } from '../api/cliente'
import type { Face, Fundos } from './fotos'
import { selecionadas, type Escolhas } from './regras'
import type { Texto } from './textos'

type Estado = { escolhas: Escolhas; quantidade: number; textos: Texto[]; fundos: Fundos }

const escritos = (textos: Texto[]) => textos.filter((t) => t.conteudo.trim()).map((t) => `"${t.conteudo}"`).join(' / ') || 'nenhum'

/** Uma linha por mudança; lista vazia quando nada mudou. */
export function mudancas(modelo: Modelo, item: Pedido['itens'][number], antes: Estado, depois: Estado): string[] {
  const linhas: string[] = []
  const velhas = selecionadas(modelo, antes.escolhas)
  const novas = selecionadas(modelo, depois.escolhas)
  for (const parte of modelo.partes) {
    const velha = velhas.find((s) => s.parte.id === parte.id)?.opcao
    const nova = novas.find((s) => s.parte.id === parte.id)?.opcao
    if (velha?.id === nova?.id) continue
    const nomeDeAntes = item.opcoes.find((o) => o.parteCodigo === parte.codigo)?.nome ?? velha?.nome
    linhas.push(`${parte.nome}: de ${nomeDeAntes ?? 'sem'} para ${nova?.nome ?? 'sem'}`)
  }
  if (antes.quantidade !== depois.quantidade) linhas.push(`Quantidade: de ${antes.quantidade} para ${depois.quantidade}`)
  if (JSON.stringify(antes.textos) !== JSON.stringify(depois.textos)) {
    linhas.push(escritos(antes.textos) === escritos(depois.textos) ? 'Posição ou estilo dos textos mudou' : `Textos: de ${escritos(antes.textos)} para ${escritos(depois.textos)}`)
  }
  for (const face of ['frente', 'verso'] as Face[]) {
    const velho = antes.fundos[face]
    const novo = depois.fundos[face]
    if (JSON.stringify(velho) === JSON.stringify(novo)) continue
    const feito = !novo ? 'retirada' : novo.arquivoId !== velho?.arquivoId ? 'trocada (imagem anexa)' : 'reenquadrada'
    linhas.push(`Foto de fundo (${face}): ${feito}`)
  }
  return linhas
}
