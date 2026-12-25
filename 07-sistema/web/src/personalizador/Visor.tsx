import { useEffect, useRef, useState } from 'react'
import { desenharCapa } from './arte'
import type { Cena, Vista } from './cena'
import type { Peca } from './peca'

const vistas: [Vista, string][] = [['frente', 'Frente'], ['lateral', 'Wire-o'], ['verso', 'Verso'], ['aberto', 'Aberto']]

/** A prévia da peça. Sem WebGL (ou se o 3D não baixar), mostra a capa plana e a tela continua útil (CA13). */
export function Visor({ peca, descricao }: { peca: Peca; descricao: string }) {
  const caixa = useRef<HTMLDivElement>(null)
  const [cena, setCena] = useState<Cena | null>(null)
  const [situacao, setSituacao] = useState<'carregando' | 'pronto' | 'sem3d'>('carregando')
  const [vista, setVista] = useState<Vista>('frente')
  const chave = JSON.stringify(peca)

  useEffect(() => {
    let ativo = true
    let criada: Cena | undefined
    import('./cena')
      .then(({ criarCena }) => {
        if (!ativo) return
        criada = criarCena(caixa.current!, () => setSituacao('pronto'))
        setCena(criada)
      })
      .catch(() => ativo && setSituacao('sem3d'))
    return () => {
      ativo = false
      criada?.destruir()
      setCena(null)
    }
  }, [])

  useEffect(() => {
    cena?.atualizar(JSON.parse(chave) as Peca)
  }, [cena, chave])

  if (situacao === 'sem3d')
    return (
      <div className="visor">
        <p role="status">O 3D não abriu neste aparelho. Esta é a capa plana; dá para salvar o item normalmente.</p>
        <CapaPlana peca={peca} descricao={descricao} />
      </div>
    )
  return (
    <div className="visor">
      {situacao === 'carregando' && <p role="status">Carregando o 3D...</p>}
      <div ref={caixa} className="cena3d" role="img" aria-label={descricao} data-pronto={situacao === 'pronto' || undefined} />
      <div className="vistas" role="group" aria-label="Girar o caderno">
        {vistas.map(([id, nome]) => (
          <button
            key={id}
            type="button"
            className="secundario"
            aria-pressed={vista === id}
            onClick={() => {
              setVista(id)
              cena?.irPara(id)
            }}
          >
            {nome}
          </button>
        ))}
      </div>
    </div>
  )
}

function CapaPlana({ peca, descricao }: { peca: Peca; descricao: string }) {
  const tela = useRef<HTMLCanvasElement>(null)
  useEffect(() => desenharCapa(tela.current!, peca, 2), [peca])
  return <canvas ref={tela} className="capa-plana" role="img" aria-label={descricao} />
}
