// A peça montada a partir do modelo e das opções. Medidas em milímetros; nada aqui depende do 3D.
import type { Modelo } from '../api/cliente'
import type { FundoNaArte } from './fotos'
import type { Bloco } from './textos'

export type Opcao = Modelo['partes'][number]['opcoes'][number]

/** O que uma opção muda na aparência (formato de `opcao.valor`, conferido no cadastro pela API). */
export type Aparencia = {
  cor?: string
  clara?: string
  viva?: string
  estampa?: string
  impressao?: string
  acabamento?: string
  glossy?: boolean
  pauta?: string
  gramatura?: number
  folhaMm?: number
  diametroMm?: number
  presente?: boolean
}

const ADICIONAIS = ['elastico', 'tag', 'tassel', 'ponteiras', 'letra'] as const

/** O valor gravado é um objeto; valor antigo, na forma curta, ainda é entendido. */
export function lerAparencia(codigo: string, valor: unknown): Aparencia {
  if (valor !== null && typeof valor === 'object') return valor as Aparencia
  const texto = String(valor).trim().toLowerCase()
  if (codigo === 'capa' || codigo === 'cor' || (ADICIONAIS as readonly string[]).includes(codigo)) {
    if (texto.startsWith('#')) return { cor: texto }
    return texto === 'sem' || texto === 'false' ? { presente: false } : {}
  }
  if (codigo === 'wireo' || codigo === 'wire-o') return { diametroMm: Number(texto.replace(',', '.')) || undefined }
  if (codigo === 'glossy') return { glossy: texto !== 'sem' && texto !== 'false' }
  if (codigo === 'miolo') return { pauta: texto }
  return { [codigo]: texto }
}

export type Peca = {
  largura: number
  altura: number
  espessuraCapa: number
  larguraMiolo: number
  alturaMiolo: number
  folhas: number
  folhaMm: number
  furo: number
  espacoFuros: number
  margemVertical: number
  margemFuro: number
  maximoFuros: number
  cor: string
  clara: string
  viva: string
  estampa: string
  pb: boolean
  brilho: boolean
  glossy: boolean
  pauta: string
  wireo: number
  corWireo: string
  /** Cor de cada adicional presente; nulo quando a peça não leva. */
  elastico: string | null
  tag: string | null
  tassel: string | null
  ponteiras: string | null
  letra: string | null
  /** Textos já postos em cada face. */
  textos?: Bloco[]
  /** Fotos de fundo já postas. */
  fundos?: FundoNaArte[]
}

const DOURADO = '#e2bf63'
const PADRAO_DO_ADICIONAL = { elastico: '#1f2f57', tag: '#f0d48a', tassel: '#efe4d2', ponteiras: DOURADO, letra: DOURADO }

/** Mistura a cor com branco (0 a 1), para a estampa ter tons quando a opção só diz a cor. */
function clarear(hex: string, quanto: number) {
  const h = hex.length === 4 ? [...hex.slice(1)].map((c) => c + c).join('') : hex.slice(1)
  const canais = [0, 2, 4].map((i) => Math.round(parseInt(h.slice(i, i + 2), 16) * (1 - quanto) + 255 * quanto))
  return `#${canais.map((c) => c.toString(16).padStart(2, '0')).join('')}`
}

export function montarPeca(modelo: Modelo, folhaMm: number, escolhidas: { codigo: string; opcao: Opcao }[]): Peca {
  const partes = new Map(escolhidas.map((e) => [e.codigo.toLowerCase(), lerAparencia(e.codigo.toLowerCase(), e.opcao.valor)]))
  const tudo: Aparencia = Object.assign({}, partes.get('cor'), partes.get('capa'))
  const de = (...codigos: string[]) => codigos.map((c) => partes.get(c)).find(Boolean)
  const adicional = (codigo: keyof typeof PADRAO_DO_ADICIONAL) => {
    const a = partes.get(codigo)
    return a && a.presente !== false ? (a.cor ?? PADRAO_DO_ADICIONAL[codigo]) : null
  }
  const m = modelo.medidas
  const cor = tudo.cor ?? '#d9d2c5'
  const miolo = de('miolo')
  const espessuraFolha = miolo?.folhaMm ?? folhaMm
  const wireo = de('wireo', 'wire-o')
  const grossura = Number(m.folhas) * espessuraFolha + 2 * Number(m.espessuraCapaMm)
  return {
    largura: Number(m.larguraCapaMm),
    altura: Number(m.alturaCapaMm),
    espessuraCapa: Number(m.espessuraCapaMm),
    larguraMiolo: Number(m.larguraMioloMm),
    alturaMiolo: Number(m.alturaMioloMm),
    folhas: Number(m.folhas),
    folhaMm: espessuraFolha,
    furo: Number(m.ladoFuroMm),
    espacoFuros: Number(m.espacoFurosMm),
    margemVertical: Number(m.margemVerticalMm),
    margemFuro: Number(m.margemFuroMm),
    maximoFuros: Number(m.maximoFuros),
    cor,
    clara: tudo.clara ?? clarear(cor, 0.6),
    viva: tudo.viva ?? clarear(cor, 0.35),
    estampa: partes.get('estampa')?.estampa ?? 'lisa',
    pb: partes.get('impressao')?.impressao === 'pb',
    brilho: partes.get('acabamento')?.acabamento !== 'fosco',
    glossy: partes.get('glossy')?.glossy ?? false,
    pauta: partes.get('pauta')?.pauta ?? miolo?.pauta ?? 'pautado',
    // Sem parte de wire-o, um arame que envolve a grossura com folga (só para a prévia).
    wireo: wireo?.diametroMm ?? Math.max(15.9, grossura * 2),
    corWireo: wireo?.cor ?? '#f4f4f2',
    elastico: adicional('elastico'),
    tag: adicional('tag'),
    tassel: adicional('tassel'),
    ponteiras: adicional('ponteiras'),
    letra: adicional('letra'),
  }
}

// Posição dos ilhós e sobras do elástico: as mesmas da fórmula "corte_elastico" do servidor.
export const ELASTICO = { largura: 7, distancia: 18, ilhos: 15, prender: 15, tensao: 30 }

export function medidas(p: Peca) {
  const espessuraMiolo = p.folhas * p.folhaMm
  const grossura = espessuraMiolo + p.espessuraCapa * 2
  return { espessuraMiolo, grossura, corteElastico: p.altura + grossura * 2 + ELASTICO.ilhos * 2 + ELASTICO.prender * 2 - ELASTICO.tensao }
}

/** Centro de cada furo, em mm a partir do topo da capa. Cada argola do wire-o passa por um furo. */
export function furosDoWireo(p: Peca) {
  const passo = p.furo + p.espacoFuros
  const furos = Math.max(0, Math.min(p.maximoFuros, Math.floor((p.altura - 2 * p.margemVertical + p.espacoFuros) / passo)))
  const ocupado = furos * p.furo + (furos - 1) * p.espacoFuros
  return Array.from({ length: furos }, (_, i) => (p.altura - ocupado) / 2 + p.furo / 2 + i * passo)
}
