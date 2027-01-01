// Textos da capa: as regras do protótipo (textos.js), para a resposta rápida na tela. Quem decide é a API (RN137 a RN139).
// Medidas em milímetros, a partir do canto superior esquerdo de cada face.
import type { ItemEntrada, Modelo } from '../api/cliente'

export type Face = 'frente' | 'verso'
export const FACES: { id: Face; nome: string }[] = [{ id: 'frente', nome: 'Frente' }, { id: 'verso', nome: 'Verso' }]

export type TextoEntrada = NonNullable<NonNullable<ItemEntrada['personalizacao']>['itens']>[number]

export type Posicao = { tipo: 'auto' } | { tipo: 'grade'; coluna: number; linha: number } | { tipo: 'livre'; x: number; y: number }

export type Texto = {
  id: string
  face: Face
  conteudo: string
  fonte: string
  tamanho: number
  letra: string | null
  fundo: string | null
  giro: number
  posicao: Posicao
  negrito: boolean
  italico: boolean
  sublinhado: boolean
  maiusculas: boolean
  alinhar: 'esquerda' | 'centro' | 'direita'
  efeito: 'nenhum' | 'sombra' | 'contorno'
  opacidade: number
  espaco: number
  entrelinha: number
}

/** O texto já posto na face: tamanho que cabe, caixa antes do giro e centro. */
export type Bloco = { texto: Texto; conteudo: string; tamanho: number; w: number; h: number; x: number; y: number; reduzido: boolean }

export const PAPEL = '#fffdf8'
const TINTA = '#1d1d20'
export const CORES_DA_LETRA = [
  { nome: 'Preto', hex: '#1d1d20' }, { nome: 'Branco', hex: '#ffffff' }, { nome: 'Vinho', hex: '#7c2340' }, { nome: 'Rosa', hex: '#d0527a' },
  { nome: 'Azul', hex: '#24508f' }, { nome: 'Verde', hex: '#2f6b46' }, { nome: 'Dourado', hex: '#b97a1a' },
]
export const CORES_DO_FUNDO = [
  { nome: 'Creme', hex: '#fffdf8' }, { nome: 'Kraft', hex: '#f3e3c3' }, { nome: 'Rosa claro', hex: '#f4cfd8' },
  { nome: 'Azul claro', hex: '#cfe0f2' }, { nome: 'Verde claro', hex: '#d3e5d2' }, { nome: 'Preto', hex: '#1d1d20' },
]
// As mesmas faixas do servidor e do protótipo.
export const FAIXAS = { tamanho: [4, 60], giro: [-180, 180], opacidade: [0.1, 1], espaco: [-0.05, 0.6], entrelinha: [0.8, 2.4] } as const
const LIMITE_DE_LETRAS = 60
const ELASTICO_MM = 21
/** Folga do fundo em volta do texto, proporcional à letra. */
export const MARGEM = { x: 0.45, y: 0.15 }
/** Altura do primeiro texto de cada face (a do protótipo); os seguintes procuram um espaço livre. */
const ALTURA_AUTOMATICA = 100

export const limitar = (v: number, min: number, max: number) => Math.max(min, Math.min(max, v))
/** Direções prontas (RF15, RF38), as do protótipo. */
export const DIRECOES = [{ giro: 0, nome: 'Horizontal' }, { giro: -90, nome: 'De baixo para cima' }, { giro: 90, nome: 'De cima para baixo' }, { giro: -12, nome: 'Inclinado' }]
const arredondar = (v: number) => Math.round(v * 100) / 100

export type Area = {
  face: Face
  x: number
  y: number
  largura: number
  altura: number
  posicaoLivre: boolean
  corLivre: boolean
  maximo: number
  limite: number
  tamanhoMin: number
  tamanhoMax: number
  fontes: { id: string; nome: string; url: string }[]
}

/** A área de texto de cada face do modelo (a primeira, como o servidor faz). */
export function areasDeTexto(modelo: Modelo): Area[] {
  const todas = modelo.partes.flatMap((p) => (p.area && p.area.tipo === 'texto' ? [p.area] : []))
  return FACES.flatMap(({ id }) => {
    const a = todas.find((t) => t.face === id)
    if (!a) return []
    return [{
      face: id, x: Number(a.xMm), y: Number(a.yMm), largura: Number(a.larguraMm), altura: Number(a.alturaMm),
      posicaoLivre: a.posicaoLivre, corLivre: a.corLivre, maximo: Number(a.quantidadeMaxima),
      limite: Number(a.limiteCaracteres ?? LIMITE_DE_LETRAS),
      tamanhoMin: Number(a.tamanhoMinMm ?? FAIXAS.tamanho[0]), tamanhoMax: Number(a.tamanhoMaxMm ?? FAIXAS.tamanho[1]),
      fontes: modelo.fontes.filter((f) => a.fontes.includes(f.id)),
    }]
  })
}

export type Segura = { x0: number; x1: number; y0: number; y1: number }

/** A área do catálogo, menos a faixa do elástico: do lado oposto ao wire-o. */
export function areaSegura(area: Area, larguraCapa: number, elastico: boolean): Segura {
  let x0 = area.x
  let x1 = area.x + area.largura
  if (elastico && area.face === 'frente') x1 = Math.min(x1, larguraCapa - ELASTICO_MM)
  if (elastico && area.face === 'verso') x0 = Math.max(x0, ELASTICO_MM)
  return { x0, x1, y0: area.y, y1: area.y + area.altura }
}

export function novoTexto(area: Area, id: string): Texto {
  return {
    id, face: area.face, conteudo: 'Texto', fonte: area.fontes[0]?.id ?? '', tamanho: limitar(12, area.tamanhoMin, area.tamanhoMax),
    letra: null, fundo: null, giro: 0, posicao: { tipo: 'auto' }, negrito: false, italico: false, sublinhado: false, maiusculas: false,
    alinhar: 'centro', efeito: 'nenhum', opacidade: 1, espaco: 0, entrelinha: 1.2,
  }
}

export const linhasDe = (t: Texto, conteudo: string) => (t.maiusculas ? conteudo.toLocaleUpperCase('pt-BR') : conteudo).split('\n')

/** Largura de uma linha com a letra de 100 unidades, sem o espaço entre letras. Quem sabe é o navegador. */
export type Medir = (t: Texto, trecho: string) => number

/** Com espaço entre letras, cada uma é medida sozinha, igual em todos os navegadores. */
export function larguraDaLinha(medir: Medir, t: Texto, linha: string) {
  if (!t.espaco) return medir(t, linha)
  const letras = [...linha]
  return letras.reduce((soma, l) => soma + medir(t, l), 0) + Math.max(0, letras.length - 1) * t.espaco * 100
}

/** Caixa do texto em múltiplos do tamanho da letra. */
function proporcao(medir: Medir, t: Texto, conteudo: string) {
  const linhas = linhasDe(t, conteudo)
  return {
    lw: Math.max(0.3, ...linhas.map((l) => larguraDaLinha(medir, t, l) / 100)) + MARGEM.x * 2,
    lh: linhas.length * t.entrelinha + MARGEM.y * 2,
  }
}

/** Largura e altura que a caixa ocupa depois de girada. */
export function girada(w: number, h: number, giro: number): [number, number] {
  const rad = (giro * Math.PI) / 180
  const cos = Math.abs(Math.cos(rad))
  const sen = Math.abs(Math.sin(rad))
  return [w * cos + h * sen, w * sen + h * cos]
}

type Posto = { x: number; y: number; cw: number; ch: number }

/** Altura livre mais perto da desejada, sem cobrir os vizinhos; sem espaço, nada. */
function alturaLivre(b: Posto, min: number, max: number, vizinhos: Posto[]) {
  const perto = vizinhos.filter((o) => Math.abs(o.x - b.x) < (o.cw + b.cw) / 2)
  const distancia = (o: Posto) => (o.ch + b.ch) / 2 + 2
  return [b.y, ...perto.flatMap((o) => [o.y + distancia(o), o.y - distancia(o)])]
    .filter((v) => v >= min && v <= max && perto.every((o) => Math.abs(o.y - v) >= distancia(o) - 0.01))
    .sort((p, q) => Math.abs(p - b.y) - Math.abs(q - b.y) || q - p)[0]
}

/** Os textos de uma face, na ordem das camadas. O vazio não é desenhado nem gravado. */
export function blocos(textos: Texto[], area: Area, segura: Segura, medir: Medir): Bloco[] {
  const postos: (Bloco & Posto)[] = []
  for (const t of textos) {
    const conteudo = t.conteudo.trim() ? t.conteudo : ''
    if (t.face !== area.face || !conteudo) continue
    const { lw, lh } = proporcao(medir, t, conteudo)
    const [cw, ch] = girada(lw, lh, t.giro)
    // Largura e altura são proporcionais à letra: uma só redução basta para caber.
    const cabe = Math.min(t.tamanho, (segura.x1 - segura.x0) / cw, (segura.y1 - segura.y0) / ch)
    const tamanho = cabe < t.tamanho ? Math.floor(cabe * 10) / 10 : t.tamanho
    const b = { texto: t, conteudo, tamanho, reduzido: tamanho < t.tamanho, w: lw * tamanho, h: lh * tamanho, cw: cw * tamanho, ch: ch * tamanho, x: 0, y: 0 }
    const [minX, maxX, minY, maxY] = [segura.x0 + b.cw / 2, segura.x1 - b.cw / 2, segura.y0 + b.ch / 2, segura.y1 - b.ch / 2]
    const p = t.posicao
    if (p.tipo === 'livre') [b.x, b.y] = [p.x, p.y]
    else if (p.tipo === 'grade') [b.x, b.y] = [minX + ((maxX - minX) * p.coluna) / 2, minY + ((maxY - minY) * p.linha) / 2]
    else [b.x, b.y] = [(segura.x0 + segura.x1) / 2, ALTURA_AUTOMATICA]
    b.x = limitar(b.x, minX, maxX)
    b.y = limitar(b.y, minY, maxY)
    // Nas posições prontas, cada texto desvia dos outros; sem espaço, fica um pouco deslocado.
    if (p.tipo !== 'livre') {
      const livre = alturaLivre(b, minY, maxY, postos)
      if (livre !== undefined) b.y = livre
      else [b.x, b.y] = [limitar(b.x + postos.length * 6, minX, maxX), limitar(b.y + postos.length * 6, minY, maxY)]
    }
    postos.push(b)
  }
  return postos.map(({ texto, conteudo, tamanho, w, h, x, y, reduzido }) => ({ texto, conteudo, tamanho, w, h, x, y, reduzido }))
}

/** Move o centro para o ponto pedido, parando no limite da área segura (CA03). É o mesmo caminho do arraste, dos botões e do teclado. */
export function mover(b: Bloco, segura: Segura, x: number, y: number): Posicao {
  const [cw, ch] = girada(b.w, b.h, b.texto.giro)
  return { tipo: 'livre', x: arredondar(limitar(x, segura.x0 + cw / 2, segura.x1 - cw / 2)), y: arredondar(limitar(y, segura.y0 + ch / 2, segura.y1 - ch / 2)) }
}

/** Giro entre -180 e 180 graus. */
export const normalizarGiro = (graus: number) => ((((Math.round(graus) + 180) % 360) + 360) % 360) - 180

export type Conjunto = { textos: Texto[]; areas: Area[]; larguraCapa: number; elastico: boolean }

/** Alça de canto: a letra cresce na proporção em que o dedo se afasta do centro. */
export const tamanhoPelaAlca = (tamanho: number, antes: number, agora: number, min: number, max: number) =>
  limitar(Math.round((tamanho * agora * 10) / Math.max(antes, 1)) / 10, min, max)

/** Alça de giro: soma o ângulo percorrido em volta do centro (em radianos) e gruda nos múltiplos de 45 graus. */
export function giroPelaAlca(giro: number, antes: number, agora: number) {
  const solto = giro + ((agora - antes) * 180) / Math.PI
  const reto = Math.round(solto / 45) * 45
  return normalizarGiro(Math.abs(solto - reto) < 4 ? reto : solto)
}

/** Os blocos das duas faces. */
export function montarBlocos({ textos, areas, larguraCapa, elastico }: Conjunto, medir: Medir) {
  return areas.flatMap((a) => blocos(textos, a, areaSegura(a, larguraCapa, elastico), medir))
}

/**
 * O que vai para a API: sem os vazios, com o tamanho que coube, a caixa medida e o centro resolvido também das posições
 * automáticas, para a ficha pôr o texto onde a tela pôs. <c>ids</c> segue a ordem enviada, para achar o campo de um 422.
 */
export function paraApi(conjunto: Conjunto, medir: Medir): { itens: TextoEntrada[]; ids: string[] } {
  const postos = new Map(montarBlocos(conjunto, medir).map((b) => [b.texto.id, b]))
  // Como no servidor ao trocar de modelo (RN139), texto de face sem área não segue.
  const enviados = conjunto.textos.filter((t) => t.conteudo.trim() && conjunto.areas.some((a) => a.face === t.face))
  const itens = enviados.map((t): TextoEntrada => {
    const b = postos.get(t.id)
    return {
      id: t.id, tipo: 'texto', face: t.face, conteudo: t.conteudo, fonte: t.fonte, tamanhoMm: b?.tamanho ?? t.tamanho,
      cores: { letra: t.letra, fundo: t.fundo }, giro: t.giro,
      posicao: {
        tipo: t.posicao.tipo,
        xMm: b ? arredondar(b.x) : null, yMm: b ? arredondar(b.y) : null,
        coluna: t.posicao.tipo === 'grade' ? t.posicao.coluna : null, linha: t.posicao.tipo === 'grade' ? t.posicao.linha : null,
      },
      caixa: b ? { larguraMm: arredondar(b.w), alturaMm: arredondar(b.h) } : null,
      estilo: { negrito: t.negrito, italico: t.italico, sublinhado: t.sublinhado, maiusculas: t.maiusculas },
      alinhar: t.alinhar, espacamento: { letras: t.espaco, linhas: t.entrelinha }, efeito: t.efeito, opacidade: t.opacidade,
    }
  })
  return { itens, ids: enviados.map((t) => t.id) }
}

/** O texto gravado, de volta à tela (CA89). */
export function daApi(itens: TextoEntrada[] | null | undefined): Texto[] {
  return (itens ?? []).map((t, i) => {
    const p = t.posicao
    return {
      id: t.id ?? `texto-${i + 1}`,
      face: t.face === 'verso' ? 'verso' : 'frente',
      conteudo: t.conteudo ?? '',
      fonte: t.fonte ?? '',
      tamanho: Number(t.tamanhoMm),
      letra: t.cores?.letra ?? null,
      fundo: t.cores?.fundo ?? null,
      giro: Number(t.giro ?? 0),
      posicao: p?.tipo === 'livre' ? { tipo: 'livre', x: Number(p.xMm), y: Number(p.yMm) }
        : p?.tipo === 'grade' ? { tipo: 'grade', coluna: Number(p.coluna), linha: Number(p.linha) } : { tipo: 'auto' },
      negrito: t.estilo?.negrito ?? false,
      italico: t.estilo?.italico ?? false,
      sublinhado: t.estilo?.sublinhado ?? false,
      maiusculas: t.estilo?.maiusculas ?? false,
      alinhar: (t.alinhar ?? 'centro') as Texto['alinhar'],
      efeito: (t.efeito ?? 'nenhum') as Texto['efeito'],
      opacidade: Number(t.opacidade ?? 1),
      espaco: Number(t.espacamento?.letras ?? 0),
      entrelinha: Number(t.espacamento?.linhas ?? 1.2),
    }
  })
}

function luminancia(hex: string) {
  const [r, g, b] = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255).map((v) => (v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4))
  return 0.2126 * r + 0.7152 * g + 0.0722 * b
}

function contraste(a: string, b: string) {
  const x = luminancia(a)
  const y = luminancia(b)
  return (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05)
}

export const oposta = (hex: string) => (contraste(hex, PAPEL) > contraste(hex, TINTA) ? PAPEL : TINTA)

/** A cor automática usa a da capa, quando ela aparece bem no fundo escolhido. */
export function corDaLetra(t: Texto, corDaCapa: string) {
  if (t.letra) return t.letra
  if (!t.fundo) return PAPEL
  return /^#[0-9a-f]{6}$/i.test(corDaCapa) && contraste(corDaCapa, t.fundo) >= 3 ? corDaCapa : oposta(t.fundo)
}

/** Um erro do 422 sobre os textos; sem <c>id</c>, vale para a lista. */
export type ErroDeTexto = { id?: string; campo: string; mensagem: string }

/** Separa as chaves "itens[0].personalizacao.itens[1].tamanhoMm" do item enviado; <c>ids</c> é a ordem em que os textos foram. */
export function errosDosTextos(erros: Record<string, string[]>, ids: string[], item: number): ErroDeTexto[] {
  return Object.entries(erros).flatMap(([chave, mensagens]) => {
    const achado = /^itens\[(\d+)\]\.personalizacao\.itens\[(\d+)\](?:\.(.+))?$/.exec(chave)
    if (!achado || Number(achado[1]) !== item) return []
    return mensagens.map((mensagem) => ({ id: ids[Number(achado[2])], campo: achado[3] ?? '', mensagem }))
  })
}

/** Compara a letra com o que fica atrás dela (RF16): o fundo do texto ou as cores da capa e da estampa. */
export function avisoDeLeitura(t: Texto, capa: { cor: string; clara: string; viva: string; estampa: string }) {
  if (t.opacidade < 0.5) return 'O texto está muito transparente e pode sumir na impressão.'
  if (t.efeito === 'contorno') return ''
  const letra = corDaLetra(t, capa.cor)
  const fraco = (hex: string) => /^#[0-9a-f]{6}$/i.test(hex) && contraste(letra, hex) < 3
  if (t.fundo) return fraco(t.fundo) ? 'A letra está pouco visível no fundo. Troque uma das cores.' : ''
  if (fraco(capa.cor)) return 'A letra está pouco visível na capa. Troque a cor ou escolha um fundo.'
  const desenho = capa.estampa === 'lisa' ? [] : capa.estampa === 'poa' ? [capa.clara] : [capa.clara, capa.viva]
  return desenho.some(fraco) ? 'A letra pode se misturar com a estampa. Um fundo ou contorno ajuda a ler.' : ''
}
