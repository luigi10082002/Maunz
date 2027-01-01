// Foto de fundo: área impressa, encaixe e qualidade, com a conta do servidor (CA100, CA234).
import type { Modelo } from '../api/cliente'

export type Face = 'frente' | 'verso'
/** Como o servidor grava (Apêndice B): zoom 1 cobre a área; x e y vão de -1 a 1. */
export type Fundo = { arquivoId: string; zoom: number; x: number; y: number; cobrir: boolean }
export type Fundos = { frente: Fundo | null; verso: Fundo | null }
export type AreaDaFoto = { face: Face; x: number; y: number; largura: number; altura: number }
/** O que a arte precisa; `pronta` diz que a imagem já está neste aparelho. */
export type FundoNaArte = Fundo & AreaDaFoto & { pronta: boolean }
export type Foto = { imagem: CanvasImageSource; largura: number; altura: number }

export const SEM_FUNDOS: Fundos = { frente: null, verso: null }
export const ZOOM_MAXIMO = 3
export const DPI_MINIMO = 200
const DPI_BOM = 300
export const TAMANHO_MAXIMO = 20 * 1024 * 1024

/** A maior área de imagem de cada face: é o tamanho impresso que o servidor usa. */
export function areasDeImagem(modelo: Modelo): AreaDaFoto[] {
  const todas = modelo.partes.flatMap((p) => (p.area && p.area.tipo === 'imagem' ? [p.area] : []))
  return (['frente', 'verso'] as const).flatMap((face) => {
    const maior = todas
      .filter((a) => a.face === face)
      .sort((a, b) => Number(b.larguraMm) * Number(b.alturaMm) - Number(a.larguraMm) * Number(a.alturaMm))[0]
    return maior ? [{ face, x: Number(maior.xMm), y: Number(maior.yMm), largura: Number(maior.larguraMm), altura: Number(maior.alturaMm) }] : []
  })
}

export function lerFundos(gravados?: { frente?: FundoDaApi | null; verso?: FundoDaApi | null } | null): Fundos {
  const ler = (f?: FundoDaApi | null): Fundo | null =>
    f?.arquivoId ? { arquivoId: f.arquivoId, zoom: Number(f.zoom ?? 1), x: Number(f.x ?? 0), y: Number(f.y ?? 0), cobrir: f.cobrir ?? true } : null
  return { frente: ler(gravados?.frente), verso: ler(gravados?.verso) }
}

type FundoDaApi = { arquivoId: string | null; zoom?: number | string | null; x?: number | string | null; y?: number | string | null; cobrir?: boolean | null }

/**
 * dpi = 25,4 × menor(px ÷ mm) ÷ zoom: ampliar divide. A conta é feita em inteiros (área em centésimos de mm e zoom em
 * milésimos), para a borda dos 200 dpi cair do mesmo lado que no servidor, que usa decimal.
 */
export function qualidade(foto: { largura: number; altura: number }, area: { largura: number; altura: number }, zoom: number) {
  const z = Math.round(zoom * 1000)
  const lados = [[foto.largura, Math.round(area.largura * 100)], [foto.altura, Math.round(area.altura * 100)]]
  const abaixo = (dpi: number) => lados.some(([px, mm]) => 2_540_000 * px < dpi * mm * z)
  // Décimos cortados, como na mensagem do servidor: 199,96 aparece como 199,9.
  const dpi = Math.min(...lados.map(([px, mm]) => Math.floor((25_400_000 * px) / (mm * z)))) / 10
  return { dpi, nivel: abaixo(DPI_MINIMO) ? ('borrada' as const) : abaixo(DPI_BOM) ? ('atencao' as const) : ('boa' as const) }
}

/** Menor zoom: com "ocupar a capa toda" não sobra borda; sem, a foto pode aparecer inteira. */
export function zoomMinimo(foto: { largura: number; altura: number }, area: { largura: number; altura: number }, cobrir: boolean) {
  if (cobrir) return 1
  const [w, h] = [area.largura / foto.largura, area.altura / foto.altura]
  return Math.max(0.1, Math.ceil((Math.min(w, h) / Math.max(w, h)) * 1000) / 1000)
}

/** Onde a foto inteira cai, na medida da área. */
export function encaixe(foto: { largura: number; altura: number }, area: { largura: number; altura: number }, f: Pick<Fundo, 'zoom' | 'x' | 'y'>) {
  const escala = Math.max(area.largura / foto.largura, area.altura / foto.altura) * f.zoom
  const [largura, altura] = [foto.largura * escala, foto.altura * escala]
  return { x: ((area.largura - largura) * (1 + f.x)) / 2, y: ((area.altura - altura) * (1 + f.y)) / 2, largura, altura }
}

/** Desenha a foto recortada na área, na transformação atual (1 unidade = 1 mm). A sobra fica branca. */
export function desenharFoto(c: CanvasRenderingContext2D, foto: Foto, area: { x: number; y: number; largura: number; altura: number }, f: Fundo) {
  const onde = encaixe(foto, area, f)
  c.save()
  c.beginPath()
  c.rect(area.x, area.y, area.largura, area.altura)
  c.clip()
  c.fillStyle = '#ffffff'
  c.fillRect(area.x, area.y, area.largura, area.altura)
  c.drawImage(foto.imagem, area.x + onde.x, area.y + onde.y, onde.largura, onde.altura)
  c.restore()
}

// As fotos abertas neste aparelho, pelo id do arquivo. A cópia é reduzida; as medidas são as do original.
const abertas = new Map<string, Foto>()
const LADO_DA_COPIA = 2048

export const fotoAberta = (id: string) => abertas.get(id)
export const esquecerFotos = () => abertas.clear()

/** Abre a imagem (com a orientação do EXIF aplicada) e guarda uma cópia reduzida para desenhar. */
export async function abrirFoto(blob: Blob): Promise<Foto> {
  const original = await createImageBitmap(blob, { imageOrientation: 'from-image' })
  const escala = Math.min(1, LADO_DA_COPIA / Math.max(original.width, original.height))
  const copia = document.createElement('canvas')
  copia.width = Math.round(original.width * escala)
  copia.height = Math.round(original.height * escala)
  copia.getContext('2d')!.drawImage(original, 0, 0, copia.width, copia.height)
  const foto = { imagem: copia, largura: original.width, altura: original.height }
  original.close()
  return foto
}

export const guardarFoto = (id: string, foto: Foto) => void abertas.set(id, foto)

export function fundosNaArte(modelo: Modelo, fundos: Fundos): FundoNaArte[] {
  return areasDeImagem(modelo).flatMap((area) => {
    const f = fundos[area.face]
    return f ? [{ ...f, ...area, pronta: abertas.has(f.arquivoId) }] : []
  })
}
