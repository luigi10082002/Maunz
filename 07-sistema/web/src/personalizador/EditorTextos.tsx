// O editor dos textos sobre a face, em milímetros. O que se faz arrastando também se faz por botão e teclado (CA233).
import { useEffect, useRef, useState, type KeyboardEvent, type PointerEvent } from 'react'
import { desenharCapa } from './arte'
import { carregarFontes, medir } from './desenhoDeTextos'
import type { Peca } from './peca'
import {
  areaSegura, avisoDeLeitura, DIRECOES, giroPelaAlca, tamanhoPelaAlca, CORES_DA_LETRA, CORES_DO_FUNDO, FACES, FAIXAS, limitar, montarBlocos, mover, normalizarGiro, novoTexto,
  type Area, type Bloco, type Conjunto, type ErroDeTexto, type Face, type Posicao, type Texto,
} from './textos'

type Props = { conjunto: Conjunto; peca: Peca; erros: ErroDeTexto[]; aoMudar: (textos: Texto[]) => void }

const COLUNAS = ['à esquerda', 'no centro', 'à direita']
const LINHAS = ['No alto', 'No meio', 'Embaixo']
const SETAS: Record<string, [number, number]> = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] }
type Gesto = 'mover' | 'tamanho' | 'giro'
const numero = (v: number) => v.toLocaleString('pt-BR', { maximumFractionDigits: 1 })

const codigoDaPosicao = (p: Posicao) => (p.tipo === 'grade' ? `${p.coluna}-${p.linha}` : p.tipo)

function lerPosicao(codigo: string): Posicao {
  if (codigo === 'auto') return { tipo: 'auto' }
  const [coluna, linha] = codigo.split('-').map(Number)
  return { tipo: 'grade', coluna, linha }
}

export function EditorTextos({ conjunto, peca, erros, aoMudar }: Props) {
  const { textos, areas } = conjunto
  const [face, setFace] = useState<Face>(areas[0]?.face ?? 'frente')
  const [selecionado, setSelecionado] = useState('')
  const [anuncio, setAnuncio] = useState('')
  const [apagado, setApagado] = useState<{ texto: Texto; indice: number }>()
  const [arrasto, setArrasto] = useState<{ id: string; novo: Partial<Texto> }>()
  const [fontes, setFontes] = useState<'carregando' | 'prontas' | 'falhou'>('carregando')
  const tela = useRef<HTMLCanvasElement>(null)
  const faces = useRef<HTMLDivElement>(null)
  const gesto = useRef<{ tipo: Gesto; bloco: Bloco; x: number; y: number; moveu: boolean }>(null)
  const chaveDasAreas = areas.flatMap((a) => a.fontes.map((f) => f.id)).join()
  const areasAtuais = useRef(areas)

  useEffect(() => {
    areasAtuais.current = areas
  })
  useEffect(() => {
    let ativo = true
    carregarFontes(areasAtuais.current).then(() => ativo && setFontes('prontas'), () => ativo && setFontes('falhou'))
    return () => {
      ativo = false
    }
  }, [chaveDasAreas])

  const area = areas.find((a) => a.face === face) ?? areas[0]
  const vistos = arrasto ? textos.map((t) => (t.id === arrasto.id ? { ...t, ...arrasto.novo } : t)) : textos
  const blocos = fontes === 'prontas' ? montarBlocos({ ...conjunto, textos: vistos }, medir) : []
  const daFace = blocos.filter((b) => b.texto.face === area?.face)
  const segura = area && areaSegura(area, conjunto.larguraCapa, conjunto.elastico)
  const chaveDoDesenho = JSON.stringify([peca, daFace])

  useEffect(() => {
    if (!tela.current || !area) return
    // A arte aberta inteira (verso e frente), de onde sai o recorte da face: a mesma do 3D.
    const [p, postos] = JSON.parse(chaveDoDesenho) as [Peca, Bloco[]]
    const arte = document.createElement('canvas')
    desenharCapa(arte, { ...p, textos: postos }, 4)
    tela.current.width = arte.width / 2
    tela.current.height = arte.height
    tela.current.getContext('2d')!.drawImage(arte, area.face === 'verso' ? 0 : -arte.width / 2, 0)
  }, [chaveDoDesenho, area])

  if (!area || !segura) return <p>Este modelo não aceita texto na capa.</p>

  const atual = textos.find((t) => t.id === selecionado && t.face === area.face)
  const blocoAtual = daFace.find((b) => b.texto.id === atual?.id)
  const quantos = textos.filter((t) => t.face === area.face).length

  const trocar = (id: string, novo: Partial<Texto>) => {
    aoMudar(textos.map((t) => (t.id === id ? { ...t, ...novo } : t)))
    setApagado(undefined)
  }

  function moverPara(b: Bloco, x: number, y: number) {
    const posicao = mover(b, segura!, x, y)
    trocar(b.texto.id, { posicao })
    anunciar({ posicao })
  }

  /** Diz o valor novo, o mesmo para alça, botão e teclado (CA233). */
  function anunciar({ posicao, giro, tamanho }: Partial<Texto>) {
    if (posicao?.tipo === 'livre') setAnuncio(`Texto a ${numero(posicao.x)} mm da esquerda e ${numero(posicao.y)} mm do alto.`)
    if (giro !== undefined) setAnuncio(`Giro de ${giro} graus.`)
    if (tamanho !== undefined) setAnuncio(`Letra de ${numero(tamanho)} mm.`)
  }

  function girar(t: Texto, graus: number) {
    const giro = normalizarGiro(graus)
    trocar(t.id, { giro })
    anunciar({ giro })
  }

  function redimensionar(t: Texto, mm: number) {
    const tamanho = limitar(Math.round(mm * 10) / 10, area!.tamanhoMin, area!.tamanhoMax)
    trocar(t.id, { tamanho })
    anunciar({ tamanho })
  }

  function adicionar() {
    if (quantos >= area!.maximo) return setAnuncio(`Esta face leva até ${area!.maximo} textos.`)
    const texto = novoTexto(area!, `t-${Math.random().toString(36).slice(2, 10)}`)
    aoMudar([...textos, texto])
    setSelecionado(texto.id)
    setApagado(undefined)
    setAnuncio('Texto adicionado.')
  }

  function apagar(t: Texto) {
    setApagado({ texto: t, indice: textos.indexOf(t) })
    aoMudar(textos.filter((o) => o.id !== t.id))
    setSelecionado('')
    setAnuncio('Texto apagado.')
  }

  function desfazer() {
    if (!apagado) return
    aoMudar(textos.toSpliced(apagado.indice, 0, apagado.texto))
    setFace(apagado.texto.face)
    setSelecionado(apagado.texto.id)
    setApagado(undefined)
    setAnuncio('O texto voltou.')
  }

  function teclas(e: KeyboardEvent, b: Bloco) {
    const seta = SETAS[e.key]
    if (!seta || !area!.posicaoLivre) return
    e.preventDefault()
    const passo = e.shiftKey ? 5 : 1
    moverPara(b, b.x + seta[0] * passo, b.y + seta[1] * passo)
  }

  function segurar(e: PointerEvent, b: Bloco, tipo: Gesto = 'mover') {
    setSelecionado(b.texto.id)
    if (tipo === 'mover' && !area!.posicaoLivre) return
    e.currentTarget.setPointerCapture(e.pointerId)
    gesto.current = { tipo, bloco: b, x: e.clientX, y: e.clientY, moveu: false }
  }

  /** O que o arraste muda no texto, de pixels da tela para a face: posição, tamanho da letra ou giro. */
  function mudanca(e: PointerEvent): Partial<Texto> {
    const { tipo, bloco: b, x, y } = gesto.current!
    const face = faces.current!.getBoundingClientRect()
    const porPixel = conjunto.larguraCapa / face.width
    if (tipo === 'mover') return { posicao: mover(b, segura!, b.x + (e.clientX - x) * porPixel, b.y + (e.clientY - y) * porPixel) }
    const [cx, cy] = [face.left + b.x / porPixel, face.top + b.y / porPixel]
    if (tipo === 'giro') return { giro: giroPelaAlca(b.texto.giro, Math.atan2(y - cy, x - cx), Math.atan2(e.clientY - cy, e.clientX - cx)) }
    return { tamanho: tamanhoPelaAlca(b.tamanho, Math.hypot(x - cx, y - cy), Math.hypot(e.clientX - cx, e.clientY - cy), area!.tamanhoMin, area!.tamanhoMax) }
  }

  function arrastar(e: PointerEvent) {
    const g = gesto.current
    if (!g || (!g.moveu && Math.hypot(e.clientX - g.x, e.clientY - g.y) < 4)) return
    g.moveu = true
    setArrasto({ id: g.bloco.texto.id, novo: mudanca(e) })
  }

  function soltar(e: PointerEvent) {
    const g = gesto.current
    if (g?.moveu) {
      const novo = mudanca(e)
      trocar(g.bloco.texto.id, novo)
      anunciar(novo)
    }
    cancelar()
  }

  function cancelar() {
    gesto.current = null
    setArrasto(undefined)
  }

  const pct = (v: number, total: number) => `${(v / total) * 100}%`
  const errosDe = (id: string | undefined) => erros.filter((e) => e.id === id)

  return (
    <section className="editor-textos" aria-label="Textos da capa">
      {areas.length > 1 && (
        <div className="vistas" role="group" aria-label="Face">
          {FACES.filter((f) => areas.some((a) => a.face === f.id)).map((f) => (
            <button key={f.id} type="button" className="secundario" data-face={f.id} aria-pressed={area.face === f.id} onClick={() => setFace(f.id)}>
              {f.nome}
            </button>
          ))}
        </div>
      )}
      {fontes === 'carregando' && <p>Carregando as letras...</p>}
      {fontes === 'falhou' && <p role="alert" className="caixa-erro">Não deu para carregar as letras. Recarregue a página.</p>}
      <div ref={faces} className="face-textos" style={{ aspectRatio: `${peca.largura} / ${peca.altura}` }}>
        <canvas ref={tela} aria-hidden="true" />
        <div
          className="area-segura"
          style={{ left: pct(segura.x0, peca.largura), top: pct(segura.y0, peca.altura), width: pct(segura.x1 - segura.x0, peca.largura), height: pct(segura.y1 - segura.y0, peca.altura) }}
        />
        {daFace.map((b) => (
          <button
            key={b.texto.id}
            type="button"
            className="caixa-texto"
            aria-label={`Texto: ${b.conteudo}`}
            aria-pressed={b.texto.id === atual?.id}
            data-x={Math.round(b.x * 100) / 100}
            data-y={Math.round(b.y * 100) / 100}
            style={{
              left: pct(b.x - b.w / 2, peca.largura), top: pct(b.y - b.h / 2, peca.altura), width: pct(b.w, peca.largura),
              height: pct(b.h, peca.altura), transform: `rotate(${b.texto.giro}deg)`,
            }}
            onClick={() => setSelecionado(b.texto.id)}
            onKeyDown={(e) => teclas(e, b)}
            onPointerDown={(e) => segurar(e, b)}
            onPointerMove={arrastar}
            onPointerUp={soltar}
            onPointerCancel={cancelar}
          />
        ))}
        {blocoAtual && (
          // Só para o dedo e o mouse: por teclado valem os botões de tamanho e giro.
          <div
            className={`alcas${blocoAtual.y + blocoAtual.h / 2 > peca.altura - 20 ? ' em-cima' : ''}`}
            aria-hidden="true"
            style={{
              left: pct(blocoAtual.x - blocoAtual.w / 2, peca.largura), top: pct(blocoAtual.y - blocoAtual.h / 2, peca.altura),
              width: pct(blocoAtual.w, peca.largura), height: pct(blocoAtual.h, peca.altura), transform: `rotate(${blocoAtual.texto.giro}deg)`,
            }}
          >
            {(['tamanho', 'giro'] as const).map((tipo) => (
              <span key={tipo} className={`alca-${tipo}`} onPointerDown={(e) => segurar(e, blocoAtual, tipo)} onPointerMove={arrastar} onPointerUp={soltar} onPointerCancel={cancelar} />
            ))}
          </div>
        )}
      </div>
      <div className="acoes">
        <button type="button" onClick={adicionar}>Adicionar texto</button>
        {apagado && <button type="button" className="secundario" onClick={desfazer}>Desfazer</button>}
      </div>
      {/* Sem role="status": o que está vazio não é anunciado (#29). */}
      <p className="dica anuncio" aria-live="polite">{anuncio}</p>
      {erros.length > 0 && (
        <div role="alert" className="caixa-erro">
          {erros.map((e) => {
            const i = textos.findIndex((t) => t.id === e.id)
            return <p key={`${e.id}-${e.campo}-${e.mensagem}`}>{i < 0 ? '' : `Texto ${i + 1} (${textos[i].face}): `}{e.mensagem}</p>
          })}
        </div>
      )}
      {textos.some((t) => t.face === area.face) && (
        <div className="lista-textos" role="group" aria-label="Textos desta face">
          {textos.filter((t) => t.face === area.face).map((t) => (
            <button key={t.id} type="button" className="secundario" aria-pressed={t.id === atual?.id} onClick={() => setSelecionado(t.id)}>
              {t.conteudo.trim() || '(vazio)'}
            </button>
          ))}
        </div>
      )}
      {atual && (
        <Ajustes
          key={atual.id}
          texto={atual}
          bloco={blocoAtual}
          area={area}
          peca={peca}
          erros={errosDe(atual.id)}
          trocar={(novo) => trocar(atual.id, novo)}
          moverPara={moverPara}
          girar={(graus) => girar(atual, graus)}
          redimensionar={(mm) => redimensionar(atual, mm)}
          apagar={() => apagar(atual)}
        />
      )}
    </section>
  )
}

type AjustesProps = {
  texto: Texto
  bloco?: Bloco
  area: Area
  peca: Peca
  erros: ErroDeTexto[]
  trocar: (novo: Partial<Texto>) => void
  moverPara: (b: Bloco, x: number, y: number) => void
  girar: (graus: number) => void
  redimensionar: (mm: number) => void
  apagar: () => void
}

function Ajustes({ texto, bloco, area, peca, erros, trocar, moverPara, girar, redimensionar, apagar }: AjustesProps) {
  const errado = (campo: string) => (erros.some((e) => e.campo === campo) ? true : undefined)
  const marca = (chave: 'negrito' | 'italico' | 'sublinhado' | 'maiusculas', nome: string) => (
    <label className="marca-linha">
      <input type="checkbox" checked={texto[chave]} onChange={(e) => trocar({ [chave]: e.target.checked })} />
      {nome}
    </label>
  )
  const faixa = (chave: 'espaco' | 'entrelinha' | 'opacidade', nome: string, passo: number, campo: string) => {
    const [min, max] = FAIXAS[chave]
    return (
      <div className="campo">
        <label htmlFor={`texto-${chave}`}>{nome}</label>
        <input id={`texto-${chave}`} type="range" min={min} max={max} step={passo} value={texto[chave]} aria-invalid={errado(campo)} onChange={(e) => trocar({ [chave]: Number(e.target.value) })} />
      </div>
    )
  }
  const cor = (chave: 'letra' | 'fundo', nome: string, nenhuma: string, paleta: { nome: string; hex: string }[]) => (
    <div className="campo">
      <label htmlFor={`texto-${chave}`}>{nome}</label>
      <div className="com-lado">
        <select id={`texto-${chave}`} value={texto[chave]?.toLowerCase() ?? ''} aria-invalid={errado(`cores.${chave}`)} onChange={(e) => trocar({ [chave]: e.target.value || null })}>
          <option value="">{nenhuma}</option>
          {paleta.map((c) => (
            <option key={c.hex} value={c.hex}>{c.nome}</option>
          ))}
          {texto[chave] && !paleta.some((c) => c.hex === texto[chave]!.toLowerCase()) && <option value={texto[chave]!.toLowerCase()}>Outra cor</option>}
        </select>
        {area.corLivre && <input type="color" aria-label={`${nome}: outra cor`} value={texto[chave] ?? '#1d1d20'} onChange={(e) => trocar({ [chave]: e.target.value })} />}
      </div>
    </div>
  )
  const leitura = avisoDeLeitura(texto, peca)
  const lista = <V extends string>(id: string, nome: string, valor: V, opcoes: [V, string][], campo: string, aoEscolher: (v: V) => void) => (
    <div className="campo">
      <label htmlFor={`texto-${id}`}>{nome}</label>
      <select id={`texto-${id}`} value={valor} aria-invalid={errado(campo)} onChange={(e) => aoEscolher(e.target.value as V)}>
        {opcoes.map(([v, rotulo]) => (
          <option key={v} value={v}>{rotulo}</option>
        ))}
      </select>
    </div>
  )
  const botao = (nome: string, rotulo: string, acao: () => void) => (
    <button type="button" className="secundario" aria-label={nome} onClick={acao}>{rotulo}</button>
  )
  const posicoes: [string, string][] = [
    ['auto', 'Automática'],
    ...LINHAS.flatMap((linha, l) => COLUNAS.map((coluna, c): [string, string] => [`${c}-${l}`, `${linha}, ${coluna}`])),
    ...(texto.posicao.tipo === 'livre' ? ([['livre', 'Livre (movido)']] as [string, string][]) : []),
  ]

  return (
    <fieldset className="bloco ajustes-texto">
      <legend>Texto escolhido</legend>
      <div className="campo">
        <label htmlFor="texto-conteudo">Texto</label>
        <textarea id="texto-conteudo" rows={2} maxLength={area.limite} value={texto.conteudo} aria-invalid={errado('conteudo')} onChange={(e) => trocar({ conteudo: e.target.value })} />
        <p className="dica">{texto.conteudo.length} de {area.limite} letras</p>
      </div>
      {lista('fonte', 'Letra', texto.fonte, area.fontes.map((f): [string, string] => [f.id, f.nome]), 'fonte', (fonte) => trocar({ fonte }))}
      <div className="campo">
        <label htmlFor="texto-tamanho">Tamanho da letra (mm)</label>
        <div className="passos">
          {botao('Diminuir a letra', '−', () => redimensionar(texto.tamanho - 1))}
          <input
            key={texto.tamanho}
            id="texto-tamanho"
            type="number"
            min={area.tamanhoMin}
            max={area.tamanhoMax}
            defaultValue={texto.tamanho}
            aria-invalid={errado('tamanhoMm')}
            onBlur={(e) => Number(e.target.value) !== texto.tamanho && redimensionar(Number(e.target.value) || texto.tamanho)}
            onKeyDown={(e) => {
              if (e.key !== 'Enter') return
              e.preventDefault()
              redimensionar(Number(e.currentTarget.value) || texto.tamanho)
            }}
          />
          {botao('Aumentar a letra', '+', () => redimensionar(texto.tamanho + 1))}
        </div>
        {bloco?.reduzido && <p className="dica">Reduzido para {numero(bloco.tamanho)} mm, para caber na capa.</p>}
      </div>
      {lista('posicao', 'Posição', codigoDaPosicao(texto.posicao), posicoes, 'posicao', (v) => v !== 'livre' && trocar({ posicao: lerPosicao(v) }))}
      {area.posicaoLivre && bloco && (
        <div className="passos" role="group" aria-label="Mover o texto">
          {botao('Mover para a esquerda', '←', () => moverPara(bloco, bloco.x - 1, bloco.y))}
          {botao('Mover para cima', '↑', () => moverPara(bloco, bloco.x, bloco.y - 1))}
          {botao('Mover para baixo', '↓', () => moverPara(bloco, bloco.x, bloco.y + 1))}
          {botao('Mover para a direita', '→', () => moverPara(bloco, bloco.x + 1, bloco.y))}
        </div>
      )}
      {lista('direcao', 'Direção', String(texto.giro), [
        ...DIRECOES.map((d): [string, string] => [String(d.giro), d.nome]),
        ...(DIRECOES.some((d) => d.giro === texto.giro) ? [] : ([[String(texto.giro), `Outra (${texto.giro}°)`]] as [string, string][])),
      ], 'giro', (v) => girar(Number(v)))}
      <div className="passos" role="group" aria-label="Girar o texto">
        {botao('Girar 5 graus para a esquerda', '⟲', () => girar(texto.giro - 5))}
        <span>{texto.giro}°</span>
        {botao('Girar 5 graus para a direita', '⟳', () => girar(texto.giro + 5))}
        {botao('Deixar sem giro', 'Reto', () => girar(0))}
      </div>
      {cor('letra', 'Cor da letra', 'Automática', CORES_DA_LETRA)}
      {leitura && <p className="dica">{leitura}</p>}
      {cor('fundo', 'Fundo', 'Sem fundo', CORES_DO_FUNDO)}
      <div className="estilos">
        {marca('negrito', 'Negrito')}
        {marca('italico', 'Itálico')}
        {marca('sublinhado', 'Sublinhado')}
        {marca('maiusculas', 'Maiúsculas')}
      </div>
      {lista('alinhar', 'Alinhamento', texto.alinhar, [['esquerda', 'À esquerda'], ['centro', 'No centro'], ['direita', 'À direita']], 'alinhar', (alinhar) => trocar({ alinhar }))}
      {lista('efeito', 'Efeito', texto.efeito, [['nenhum', 'Nenhum'], ['sombra', 'Sombra'], ['contorno', 'Contorno']], 'efeito', (efeito) => trocar({ efeito }))}
      {faixa('espaco', 'Espaço entre letras', 0.01, 'espacamento.letras')}
      {faixa('entrelinha', 'Espaço entre linhas', 0.05, 'espacamento.linhas')}
      {faixa('opacidade', 'Opacidade', 0.05, 'opacidade')}
      <button type="button" className="perigo" onClick={apagar}>Apagar texto</button>
    </fieldset>
  )
}
