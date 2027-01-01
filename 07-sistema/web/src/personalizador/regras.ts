// Prévia das regras na tela (permissão, combinações e preço). Quem decide é a API, ao salvar.
import type { Modelo } from '../api/cliente'
import type { Opcao } from './peca'

export type Parte = Modelo['partes'][number]
/** Opção escolhida em cada parte que o cliente mexe (id da parte -> id da opção, ou vazio). */
export type Escolhas = Record<string, string>

const ativas = (p: Parte) => p.opcoes.filter((o) => o.ativo)
const padraoDe = (p: Parte) => ativas(p).find((o) => o.padrao)

export const partesDoCliente = (m: Modelo) => m.partes.filter((p) => p.permissao !== 'fixa' && ativas(p).length > 0)
export const opcoesAtivas = ativas

/** Tudo o que a peça leva: as escolhas e o padrão das partes fixas. */
export function selecionadas(m: Modelo, escolhas: Escolhas): { codigo: string; parte: Parte; opcao: Opcao }[] {
  return m.partes.flatMap((parte) => {
    const opcao = parte.permissao === 'fixa' ? padraoDe(parte) : ativas(parte).find((o) => o.id === escolhas[parte.id])
    return opcao ? [{ codigo: parte.codigo, parte, opcao }] : []
  })
}

const nomeCompleto = (m: Modelo, id: string) => {
  const parte = m.partes.find((p) => p.opcoes.some((o) => o.id === id))
  return parte ? `${parte.nome} (${parte.opcoes.find((o) => o.id === id)!.nome})` : 'outra opção'
}

/** Por que a opção não pode ser marcada agora; nada quando pode. */
export function bloqueio(m: Modelo, escolhas: Escolhas, parte: Parte, opcaoId: string): string | undefined {
  const outras = new Set(selecionadas(m, escolhas).filter((s) => s.parte.id !== parte.id).map((s) => s.opcao.id))
  const incompativel = m.incompatibilidades.find(
    (i) => (i.opcaoAId === opcaoId && outras.has(i.opcaoBId)) || (i.opcaoBId === opcaoId && outras.has(i.opcaoAId)),
  )
  if (incompativel) {
    const outra = incompativel.opcaoAId === opcaoId ? incompativel.opcaoBId : incompativel.opcaoAId
    const nome = m.partes.flatMap((p) => p.opcoes).find((o) => o.id === outra)!.nome
    // Sem repetir o nome quando a mensagem do cadastro já o diz (#29).
    const diz = incompativel.mensagem.toLocaleLowerCase('pt-BR').includes(nome.toLocaleLowerCase('pt-BR'))
    return diz ? `Indisponível: ${incompativel.mensagem}` : `Indisponível com ${nome}: ${incompativel.mensagem}`
  }
  const falta = m.dependencias.filter((d) => d.opcaoId === opcaoId && !outras.has(d.requerOpcaoId))
  if (falta.length > 0) return `Indisponível: precisa de ${falta.map((d) => nomeCompleto(m, d.requerOpcaoId)).join(' e ')}.`
}

/** Marca a opção e tira o que dependia da que saiu (RN29), dizendo o que mudou. */
export function marcar(m: Modelo, escolhas: Escolhas, parteId: string, opcaoId: string) {
  const novas: Escolhas = { ...escolhas, [parteId]: opcaoId }
  const sairam: string[] = []
  for (let mudou = true; mudou; ) {
    mudou = false
    const tem = new Set(selecionadas(m, novas).map((s) => s.opcao.id))
    for (const parte of partesDoCliente(m)) {
      const atual = novas[parte.id]
      if (!atual || !m.dependencias.some((d) => d.opcaoId === atual && !tem.has(d.requerOpcaoId))) continue
      const padrao = parte.obrigatoria ? padraoDe(parte) : undefined
      novas[parte.id] = padrao && padrao.id !== atual && !bloqueio(m, novas, parte, padrao.id) ? padrao.id : ''
      sairam.push(nomeCompleto(m, atual))
      mudou = true
    }
  }
  const [verbo, depende] = sairam.length > 1 ? ['Saíram', 'dependem'] : ['Saiu', 'depende']
  return { escolhas: novas, aviso: sairam.length > 0 ? `${verbo} ${sairam.join(' e ')}, porque ${depende} do que você mudou.` : '' }
}

/** O ponto de partida: o que o item já tinha, senão o padrão. Parte opcional sem escolha continua sem. */
export function escolhasIniciais(m: Modelo, antes?: Escolhas): Escolhas {
  return Object.fromEntries(
    partesDoCliente(m).map((parte) => {
      const padrao = padraoDe(parte)?.id ?? ''
      if (!antes) return [parte.id, padrao]
      const anterior = antes[parte.id]
      if (anterior && ativas(parte).some((o) => o.id === anterior)) return [parte.id, anterior]
      return [parte.id, anterior || parte.obrigatoria ? padrao : '']
    }),
  )
}

/** Combinações proibidas que já estão na peça (o catálogo pode ter mudado depois). */
export function problemas(m: Modelo, escolhas: Escolhas): string[] {
  const tem = new Set(selecionadas(m, escolhas).map((s) => s.opcao.id))
  return [...new Set(m.incompatibilidades.filter((i) => tem.has(i.opcaoAId) && tem.has(i.opcaoBId)).map((i) => i.mensagem))]
}

const centavos = (v: number) => Math.round((v + Math.sign(v) * Number.EPSILON) * 100) / 100

/** Preço unitário como o servidor calcula (RN02); o desconto é a soma dos acréscimos negativos. */
export function preco(m: Modelo, escolhas: Escolhas) {
  const acrescimos = selecionadas(m, escolhas).map((s) => ({ nome: `${s.parte.nome}: ${s.opcao.nome}`, valor: Number(s.opcao.acrescimo) }))
  return {
    base: Number(m.precoBase),
    acrescimos: acrescimos.filter((a) => a.valor > 0),
    descontos: acrescimos.filter((a) => a.valor < 0),
    unitario: Math.max(0, centavos(acrescimos.reduce((soma, a) => soma + a.valor, Number(m.precoBase)))),
  }
}
