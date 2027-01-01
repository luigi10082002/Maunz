// A foto de fundo: escolher, ver o prazo de guarda, enviar e ajustar o recorte (CA234, CA235).
import { useEffect, useRef, useState, type KeyboardEvent, type PointerEvent } from 'react'
import { chamar, ErroDaApi } from '../api/cliente'
import { Botao } from '../componentes/Botao'
import { useConsulta } from '../componentes/useConsulta'
import {
  abrirFoto, DPI_MINIMO, encaixe, fotoAberta, guardarFoto, qualidade, TAMANHO_MAXIMO, ZOOM_MAXIMO, zoomMinimo, desenharFoto,
  type AreaDaFoto, type Face, type Fundo, type Fundos,
} from './fotos'

type Props = {
  areas: AreaDaFoto[]
  fundos: Fundos
  erros: Record<string, string>
  token: () => Promise<string>
  aoMudar: (fundos: Fundos) => void
}

const NOMES: Record<Face, string> = { frente: 'Frente', verso: 'Verso' }

export function PrazoDasFotos() {
  const { dados } = useConsulta('guarda das fotos', (_, sinal) => chamar<{ diasRetencaoFoto: number | string | null }>('', 'GET', '/api/v1/papelaria/fotos', undefined, sinal))
  if (!dados) return null
  const dias = Number(dados.diasRetencaoFoto)
  return (
    <p className="dica prazo-fotos">
      {dias > 0
        ? `A papelaria guarda as fotos por ${dias} ${dias === 1 ? 'dia' : 'dias'} depois da entrega e então as apaga.`
        : 'A papelaria ainda não definiu por quanto tempo guarda as fotos.'}
    </p>
  )
}

export function FotoDeFundo({ areas, fundos, erros, token, aoMudar }: Props) {
  const [face, setFace] = useState<Face>(areas[0]?.face ?? 'frente')
  const [escolhida, setEscolhida] = useState<{ face: Face; arquivo: File }>()
  const [falha, setFalha] = useState('')
  const [enviando, setEnviando] = useState(false)
  const area = areas.find((a) => a.face === face) ?? areas[0]
  if (!area) return null
  const fundo = fundos[area.face]
  const pendente = escolhida?.face === area.face ? escolhida.arquivo : undefined

  function escolher(arquivo: File | undefined) {
    setFalha('')
    setEscolhida(undefined)
    if (!arquivo) return
    if (!['image/jpeg', 'image/png'].includes(arquivo.type)) return setFalha('Envie uma foto JPEG ou PNG.')
    if (arquivo.size > TAMANHO_MAXIMO) return setFalha('A foto passa de 20 MB.')
    setEscolhida({ face: area!.face, arquivo })
  }

  async function enviar() {
    if (!pendente || enviando) return
    setEnviando(true)
    setFalha('')
    try {
      const corpo = new FormData()
      corpo.append('arquivo', pendente)
      const enviada = await chamar<{ id: string; larguraPx: number | string; alturaPx: number | string }>(await token(), 'POST', '/api/v1/arquivos', corpo)
      // Vale o tamanho que o servidor gravou; a imagem para desenhar é a do aparelho.
      const local = await abrirFoto(pendente).catch(() => undefined)
      if (local) guardarFoto(enviada.id, { ...local, largura: Number(enviada.larguraPx), altura: Number(enviada.alturaPx) })
      aoMudar({ ...fundos, [area!.face]: { arquivoId: enviada.id, zoom: 1, x: 0, y: 0, cobrir: true } })
      setEscolhida(undefined)
    } catch (erro) {
      if (!(erro instanceof ErroDaApi)) setFalha('Algo deu errado. Tente de novo.')
      else if (erro.status === 403) setFalha('Confirme seu e-mail para enviar fotos.')
      else setFalha(erro.erros.arquivo?.join(' ') ?? erro.message)
    } finally {
      setEnviando(false)
    }
  }

  return (
    <section className="foto-fundo" aria-label="Foto de fundo">
      <h2>Foto de fundo</h2>
      {areas.length > 1 && (
        <div className="vistas" role="group" aria-label="Face da foto">
          {areas.map((a) => (
            <button key={a.face} type="button" className="secundario" data-face={a.face} aria-pressed={area.face === a.face} onClick={() => { setFace(a.face); setFalha('') }}>
              {NOMES[a.face]}
            </button>
          ))}
        </div>
      )}
      <div className="campo">
        <label htmlFor="foto">{fundo ? 'Trocar a foto' : 'Escolher foto (JPEG ou PNG, até 20 MB)'}</label>
        <input
          id="foto"
          type="file"
          accept="image/jpeg,image/png"
          onChange={(e) => {
            escolher(e.target.files?.[0])
            e.target.value = '' // escolher o mesmo arquivo de novo também conta
          }}
        />
      </div>
      {pendente && (
        <div className="confirmar-foto">
          <p>Foto escolhida: {pendente.name}</p>
          <PrazoDasFotos />
          <div className="acoes">
            <Botao disabled={enviando} onClick={() => void enviar()}>{enviando ? 'Enviando...' : 'Enviar foto'}</Botao>
            <Botao variante="secundario" onClick={() => { setEscolhida(undefined); setFalha('') }}>Cancelar</Botao>
          </div>
        </div>
      )}
      {falha && <p role="alert" className="caixa-erro">{falha}</p>}
      {fundo && (
        <>
          <Recorte
            key={`${area.face} ${fundo.arquivoId}`}
            area={area}
            fundo={fundo}
            erro={erros[fundo.arquivoId]}
            aoMudar={(novo) => aoMudar({ ...fundos, [area.face]: novo })}
          />
          <Botao variante="secundario" onClick={() => aoMudar({ ...fundos, [area.face]: null })}>Tirar foto</Botao>
        </>
      )}
    </section>
  )
}

const entre = (v: number, min: number, max: number) => Math.round(Math.min(max, Math.max(min, v)) * 1000) / 1000

function Faixa({ id, rotulo, valor, min, max, aoTrocar }: { id: string; rotulo: string; valor: number; min: number; max: number; aoTrocar: (v: number) => void }) {
  return (
    <div className="campo">
      <label htmlFor={id}>{rotulo}</label>
      <input id={id} type="range" min={min} max={max} step="any" value={valor} onChange={(e) => aoTrocar(Number(e.target.value))} />
    </div>
  )
}

function Recorte({ area, fundo, erro, aoMudar }: { area: AreaDaFoto; fundo: Fundo; erro?: string; aoMudar: (f: Fundo) => void }) {
  const tela = useRef<HTMLCanvasElement>(null)
  const dedos = useRef(new Map<number, { x: number; y: number }>())
  const foto = fotoAberta(fundo.arquivoId)
  const atual = useRef(fundo)
  useEffect(() => {
    atual.current = fundo
  }, [fundo])

  useEffect(() => {
    const c = tela.current?.getContext('2d')
    if (!c || !foto) return
    const px = 4
    tela.current!.width = Math.round(area.largura * px)
    tela.current!.height = Math.round(area.altura * px)
    c.setTransform(px, 0, 0, px, 0, 0)
    desenharFoto(c, foto, { x: 0, y: 0, largura: area.largura, altura: area.altura }, fundo)
  }, [foto, area, fundo])

  if (erro) return <p role="alert" className="caixa-erro">{erro}</p>
  if (!foto) return <p role="status">Carregando a foto...</p>

  const minimo = zoomMinimo(foto, area, fundo.cobrir)
  const maximo = Math.max(ZOOM_MAXIMO, fundo.zoom)
  const q = qualidade(foto, area, fundo.zoom)
  const dpi = q.dpi.toLocaleString('pt-BR', { maximumFractionDigits: 1 })
  const mudar = (novo: Partial<Fundo>) => {
    atual.current = { ...atual.current, ...novo }
    aoMudar(atual.current)
  }
  const ampliar = (zoom: number) => mudar({ zoom: entre(zoom, minimo, maximo) })

  /** Leva a foto junto com o dedo: de pixels da tela para a faixa -1 a 1 da sobra. */
  function mover(dx: number, dy: number) {
    const porPixel = area.largura / tela.current!.getBoundingClientRect().width
    const onde = encaixe(foto!, area, atual.current)
    const eixo = (v: number, sobra: number, d: number) => (Math.abs(sobra) < 0.01 ? v : entre(v + (2 * d * porPixel) / sobra, -1, 1))
    mudar({ x: eixo(atual.current.x, area.largura - onde.largura, dx), y: eixo(atual.current.y, area.altura - onde.altura, dy) })
  }

  function arrastar(e: PointerEvent) {
    const antes = dedos.current.get(e.pointerId)
    if (!antes) return
    const outro = [...dedos.current].find(([id]) => id !== e.pointerId)?.[1]
    dedos.current.set(e.pointerId, { x: e.clientX, y: e.clientY })
    if (!outro) return mover(e.clientX - antes.x, e.clientY - antes.y)
    // Dois dedos: a distância entre eles dá o zoom.
    const [de, para] = [Math.hypot(antes.x - outro.x, antes.y - outro.y), Math.hypot(e.clientX - outro.x, e.clientY - outro.y)]
    if (de > 0) ampliar(atual.current.zoom * (para / de))
  }

  function teclas(e: KeyboardEvent) {
    const passo = { ArrowLeft: [-8, 0], ArrowRight: [8, 0], ArrowUp: [0, -8], ArrowDown: [0, 8] }[e.key]
    if (passo) mover(passo[0], passo[1])
    else if (e.key === '+' || e.key === '=') ampliar(atual.current.zoom + 0.05)
    else if (e.key === '-') ampliar(atual.current.zoom - 0.05)
    else return
    e.preventDefault()
  }

  const soltar = (e: PointerEvent) => dedos.current.delete(e.pointerId)
  return (
    <div className="ajuste-foto">
      <canvas
        ref={tela}
        className="recorte"
        style={{ aspectRatio: `${area.largura} / ${area.altura}` }}
        tabIndex={0}
        role="application"
        aria-label="Recorte da foto: arraste ou use as setas para mover, mais e menos para ampliar."
        onKeyDown={teclas}
        onPointerDown={(e) => {
          e.currentTarget.setPointerCapture(e.pointerId)
          dedos.current.set(e.pointerId, { x: e.clientX, y: e.clientY })
        }}
        onPointerMove={arrastar}
        onPointerUp={soltar}
        onPointerCancel={soltar}
      />
      <p className={`qualidade ${q.nivel}`} aria-live="polite" data-nivel={q.nivel}>
        {q.nivel === 'borrada'
          ? `Vai sair borrada: ${dpi} dpi no tamanho impresso, e precisa de ${DPI_MINIMO}. Assim o pedido não pode ser enviado: diminua o zoom ou use uma foto maior.`
          : q.nivel === 'atencao'
            ? `Pode perder um pouco de nitidez: ${dpi} dpi no tamanho impresso.`
            : `Qualidade boa: ${dpi} dpi no tamanho impresso.`}
      </p>
      <div className="passos">
        <Botao variante="secundario" aria-label="Diminuir a foto" onClick={() => ampliar(fundo.zoom - 0.05)}>−</Botao>
        <Botao variante="secundario" aria-label="Ampliar a foto" onClick={() => ampliar(fundo.zoom + 0.05)}>+</Botao>
      </div>
      <Faixa id="zoom-foto" rotulo="Zoom" valor={fundo.zoom} min={minimo} max={maximo} aoTrocar={ampliar} />
      <Faixa id="foto-x" rotulo="Para os lados" valor={fundo.x} min={-1} max={1} aoTrocar={(x) => mudar({ x: entre(x, -1, 1) })} />
      <Faixa id="foto-y" rotulo="Para cima e para baixo" valor={fundo.y} min={-1} max={1} aoTrocar={(y) => mudar({ y: entre(y, -1, 1) })} />
      <label className="opcao">
        <input
          type="checkbox"
          checked={fundo.cobrir}
          onChange={(e) => mudar({ cobrir: e.target.checked, ...(e.target.checked && { zoom: Math.max(1, fundo.zoom) }) })}
        />
        Ocupar a capa toda
      </label>
    </div>
  )
}
