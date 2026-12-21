import { useEffect, useId, useRef, type ReactNode } from 'react'

type Props = { aberto: boolean; titulo: string; aoFechar: () => void; children: ReactNode }

/** Janela de confirmação nativa: o navegador prende o foco dentro e o Esc fecha; aqui só devolvemos o foco a quem abriu. */
export function Dialogo({ aberto, titulo, aoFechar, children }: Props) {
  const ref = useRef<HTMLDialogElement>(null)
  const origem = useRef<HTMLElement | null>(null)
  const idTitulo = useId()

  useEffect(() => {
    const dialogo = ref.current
    if (!dialogo) return
    if (aberto && !dialogo.open) {
      origem.current = document.activeElement instanceof HTMLElement ? document.activeElement : null
      dialogo.showModal()
    } else if (!aberto && dialogo.open) {
      dialogo.close()
    }
  }, [aberto])

  function aoFecharNativo() {
    origem.current?.focus()
    aoFechar()
  }

  return (
    <dialog ref={ref} aria-labelledby={idTitulo} onClose={aoFecharNativo} className="dialogo">
      {aberto && (
        <>
          <h2 id={idTitulo}>{titulo}</h2>
          {children}
        </>
      )}
    </dialog>
  )
}
