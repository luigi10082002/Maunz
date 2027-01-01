// Fontes e desenho dos textos em canvas: o mesmo para o editor, a capa plana e o 3D (CA17).
import { corDaLetra, larguraDaLinha, linhasDe, MARGEM, oposta, type Area, type Bloco, type Medir, type Texto } from './textos'

const familia = (fonte: string) => `maunz-${fonte}`
const fonteDe = (t: Texto, tamanho: number) => `${t.italico ? 'italic ' : ''}${t.negrito ? '700 ' : ''}${tamanho}px "${familia(t.fonte)}"`

let medidor: CanvasRenderingContext2D | null = null

export const medir: Medir = (t, trecho) => {
  medidor ??= document.createElement('canvas').getContext('2d')!
  medidor.font = fonteDe(t, 100)
  return medidor.measureText(trecho).width
}

const carregadas = new Map<string, Promise<unknown>>()

/** Carrega os arquivos das fontes (os mesmos do servidor). Medir antes disto daria a caixa errada. */
export function carregarFontes(areas: Area[]) {
  return Promise.all(areas.flatMap((a) => a.fontes).map((f) => {
    let carga = carregadas.get(f.id)
    if (!carga) {
      carga = new FontFace(familia(f.id), `url(${encodeURI(f.url)})`).load().then((face) => document.fonts.add(face))
      carga.catch(() => carregadas.delete(f.id))
      carregadas.set(f.id, carga)
    }
    return carga
  }))
}

function desenharLetras(c: CanvasRenderingContext2D, b: Bloco, corDaCapa: string) {
  const { texto: t, tamanho } = b
  const letra = corDaLetra(t, corDaCapa)
  // Desenha com a letra de 100 unidades, como na medida, e reduz: a fonte não muda de proporção no tamanho pequeno.
  c.scale(tamanho / 100, tamanho / 100)
  c.font = fonteDe(t, 100)
  c.textAlign = 'left'
  c.textBaseline = 'alphabetic'
  c.lineJoin = 'round'
  // Centraliza pela altura da fonte, para o texto não pular conforme as letras.
  const m = c.measureText('Ág')
  const base = (m.actualBoundingBoxAscent - m.actualBoundingBoxDescent) / 2
  const [largura, altura] = [(b.w / tamanho) * 100, (b.h / tamanho) * 100]
  const livre = largura - MARGEM.x * 200
  const linhas = linhasDe(t, b.conteudo).map((linha, i) => {
    const w = larguraDaLinha(medir, t, linha)
    return {
      linha,
      w,
      x: -livre / 2 + (livre - w) * { esquerda: 0, centro: 0.5, direita: 1 }[t.alinhar],
      y: -altura / 2 + (MARGEM.y + (i + 0.5) * t.entrelinha) * 100 + base,
    }
  })
  const pintar = (contorno: boolean, d = 0) => {
    for (const { linha, w, x, y } of linhas) {
      let px = x + d
      for (const trecho of t.espaco ? [...linha] : [linha]) {
        c[contorno ? 'strokeText' : 'fillText'](trecho, px, y + d)
        if (t.espaco) px += c.measureText(trecho).width + t.espaco * 100
      }
      if (t.sublinhado) c[contorno ? 'strokeRect' : 'fillRect'](x + d, y + d + 13, w, 6)
    }
  }
  if (t.efeito === 'sombra') {
    c.fillStyle = 'rgba(0,0,0,.4)'
    pintar(false, 6)
  }
  if (t.efeito === 'contorno') {
    c.strokeStyle = oposta(letra)
    c.lineWidth = 16
    pintar(true)
  }
  c.fillStyle = letra
  pintar(false)
}

/** Desenha os textos de uma face, na transformação atual (1 unidade = 1 mm). O que passa da face é cortado. */
export function desenharBlocos(c: CanvasRenderingContext2D, blocos: Bloco[], larguraCapa: number, alturaCapa: number, corDaCapa: string) {
  c.save()
  c.beginPath()
  c.rect(0, 0, larguraCapa, alturaCapa)
  c.clip()
  for (const b of blocos) {
    c.save()
    c.translate(b.x, b.y)
    c.rotate((b.texto.giro * Math.PI) / 180)
    c.globalAlpha = b.texto.opacidade
    if (b.texto.fundo) {
      c.fillStyle = b.texto.fundo
      c.beginPath()
      c.roundRect(-b.w / 2, -b.h / 2, b.w, b.h, Math.min(3, b.h / 5))
      c.fill()
    }
    desenharLetras(c, b, corDaCapa)
    c.restore()
  }
  c.restore()
}
