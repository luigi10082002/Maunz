// Arte da capa (estampa) e do miolo, desenhada em canvas.
import { desenharBlocos } from './desenhoDeTextos'
import { desenharFoto, fotoAberta } from './fotos'
import type { Peca } from './peca'

const PX = 6 // unidades de desenho das estampas por milímetro

function aleatorio(semente: number) {
  let s = semente
  return () => (s = (s * 16807) % 2147483647) / 2147483647
}

type Desenho = (c: CanvasRenderingContext2D, w: number, h: number, p: Peca) => void

/** Distribui pontos em grade deslocada, com leve variação. */
function espalhar(w: number, h: number, passo: number, variacao: number, fn: (x: number, y: number, r: () => number) => void) {
  const r = aleatorio(77)
  let linha = 0
  for (let y = 0; y <= h + passo; y += passo * 0.86, linha++)
    for (let x = linha % 2 ? passo / 2 : 0; x <= w + passo; x += passo) fn(x + (r() - 0.5) * variacao, y + (r() - 0.5) * variacao, r)
}

function folha(c: CanvasRenderingContext2D, comp: number, larg: number) {
  c.beginPath()
  c.moveTo(0, 0)
  c.quadraticCurveTo(larg, -comp * 0.45, 0, -comp)
  c.quadraticCurveTo(-larg, -comp * 0.45, 0, 0)
  c.fill()
}

const desenhos: Record<string, Desenho> = {
  lisa() {},
  poa(c, w, h, p) {
    c.fillStyle = p.clara
    espalhar(w, h, 84, 0, (x, y) => {
      c.beginPath()
      c.arc(x, y, 15, 0, 7)
      c.fill()
    })
  },
  listras(c, w, h, p) {
    for (let x = 0; x < w; x += 72) {
      c.fillStyle = p.clara
      c.fillRect(x, 0, 24, h)
      c.fillStyle = p.viva
      c.fillRect(x + 36, 0, 5, h)
    }
  },
  flores(c, w, h, p) {
    espalhar(w, h, 190, 46, (x, y, r) => {
      c.save()
      c.translate(x, y)
      c.rotate(r() * 6.28)
      const t = 0.75 + r() * 0.5
      c.scale(t, t)
      c.fillStyle = p.clara
      for (let i = 0; i < 5; i++) {
        c.rotate(Math.PI * 0.4)
        c.beginPath()
        c.ellipse(0, -34, 21, 32, 0, 0, 7)
        c.fill()
      }
      c.fillStyle = p.viva
      c.beginPath()
      c.arc(0, 0, 15, 0, 7)
      c.fill()
      c.restore()
    })
  },
  ramos(c, w, h, p) {
    espalhar(w, h, 230, 60, (x, y, r) => {
      c.save()
      c.translate(x, y)
      c.rotate((r() - 0.5) * 2.4)
      c.strokeStyle = c.fillStyle = r() > 0.28 ? p.clara : p.viva
      c.lineWidth = 4
      c.lineCap = 'round'
      c.beginPath()
      c.moveTo(0, 95)
      c.lineTo(0, -70)
      c.stroke()
      c.save()
      c.translate(0, -62)
      folha(c, 58, 22)
      c.restore()
      for (let i = 0; i < 4; i++)
        for (const lado of [-1, 1]) {
          c.save()
          c.translate(0, 66 - i * 38)
          c.rotate(lado * 0.95)
          folha(c, 66 - i * 5, 22)
          c.restore()
        }
      c.restore()
    })
  },
}

/** Tira a cor do que já está no canvas (impressão em preto e branco, RN31). */
function semCor(c: CanvasRenderingContext2D) {
  c.setTransform(1, 0, 0, 1, 0, 0)
  c.globalCompositeOperation = 'saturation'
  c.fillStyle = '#808080'
  c.fillRect(0, 0, c.canvas.width, c.canvas.height)
  c.globalCompositeOperation = 'source-over'
}

/** Arte aberta: verso e frente, nesta ordem. */
export function desenharCapa(canvas: HTMLCanvasElement, p: Peca, pxPorMm: number) {
  canvas.width = Math.round(p.largura * 2 * pxPorMm)
  canvas.height = Math.round(p.altura * pxPorMm)
  const c = canvas.getContext('2d')!
  c.setTransform(pxPorMm / PX, 0, 0, pxPorMm / PX, 0, 0)
  c.fillStyle = p.cor
  c.fillRect(0, 0, p.largura * 2 * PX, p.altura * PX)
  ;(desenhos[p.estampa] ?? desenhos.lisa)(c, p.largura * 2 * PX, p.altura * PX, p)
  // Verso à esquerda, frente à direita, em milímetros.
  for (const [face, inicio] of [['verso', 0], ['frente', p.largura]] as const) {
    const daFace = p.textos?.filter((b) => b.texto.face === face) ?? []
    c.setTransform(pxPorMm, 0, 0, pxPorMm, inicio * pxPorMm, 0)
    const fundo = p.fundos?.find((f) => f.face === face)
    const foto = fundo && fotoAberta(fundo.arquivoId)
    if (foto) desenharFoto(c, foto, fundo, fundo)
    desenharBlocos(c, daFace, p.largura, p.altura, p.cor)
  }
  if (p.pb) semCor(c)
}

export function desenharPagina(canvas: HTMLCanvasElement, p: Peca) {
  const px = 3
  const w = (canvas.width = Math.round(p.larguraMiolo * px))
  const h = (canvas.height = Math.round(p.alturaMiolo * px))
  const c = canvas.getContext('2d')!
  c.fillStyle = '#fdfcf8'
  c.fillRect(0, 0, w, h)
  if (p.pauta !== 'pautado') return
  c.fillStyle = '#9fb0bd'
  for (let y = 22 * px; y < h - 8 * px; y += 7 * px) c.fillRect(8 * px, y, w - 16 * px, 1.5)
}

export function desenharBordaDasFolhas(canvas: HTMLCanvasElement) {
  canvas.width = 128
  canvas.height = 8
  const c = canvas.getContext('2d')!
  c.fillStyle = '#f5f2ea'
  c.fillRect(0, 0, 128, 8)
  c.fillStyle = '#d8d3c7'
  for (let x = 0; x < 128; x += 4) c.fillRect(x, 0, 1, 8)
}
