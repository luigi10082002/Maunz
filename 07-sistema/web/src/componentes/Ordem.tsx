import { useLayoutEffect, useRef } from 'react'

type Props = { rotulo: string; indice: number; total: number; mover: (de: number, para: number) => void; remover: (i: number) => void }

/** Botões para subir, descer e remover um item de lista, sem arrastar. */
export function Ordem({ rotulo, indice, total, mover, remover }: Props) {
  const subir = useRef<HTMLButtonElement>(null)
  const descer = useRef<HTMLButtonElement>(null)
  const pedido = useRef<'subir' | 'descer' | null>(null)

  // O foco segue o item movido; se o botão usado ficou desativado (topo ou fim), vai para o outro.
  useLayoutEffect(() => {
    if (!pedido.current) return
    const paraCima = pedido.current === 'subir' ? indice > 0 : indice === total - 1
    ;(paraCima ? subir : descer).current?.focus()
    pedido.current = null
  }, [indice, total])

  function ir(sentido: 'subir' | 'descer') {
    pedido.current = sentido
    mover(indice, sentido === 'subir' ? indice - 1 : indice + 1)
  }

  return (
    <div className="ordem">
      <button type="button" className="secundario" aria-label={`Subir ${rotulo}`} disabled={indice === 0} ref={subir} onClick={() => ir('subir')}>
        Subir
      </button>
      <button type="button" className="secundario" aria-label={`Descer ${rotulo}`} disabled={indice === total - 1} ref={descer} onClick={() => ir('descer')}>
        Descer
      </button>
      <button type="button" className="perigo" aria-label={`Remover ${rotulo}`} onClick={() => remover(indice)}>
        Remover
      </button>
    </div>
  )
}
