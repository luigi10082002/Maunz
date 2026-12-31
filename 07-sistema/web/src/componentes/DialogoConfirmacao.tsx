import type { ReactNode } from 'react'
import { Botao } from './Botao'
import { Dialogo } from './Dialogo'

type Props = { aberto: boolean; titulo: string; confirmar: string; cancelar?: string; aoConfirmar: () => void; aoFechar: () => void; children: ReactNode }

/** Ação sem volta: explica a consequência e começa com o foco em desistir. */
export function DialogoConfirmacao({ aberto, titulo, confirmar, cancelar = 'Cancelar', aoConfirmar, aoFechar, children }: Props) {
  return (
    <Dialogo aberto={aberto} titulo={titulo} aoFechar={aoFechar}>
      {children}
      <div className="acoes">
        <Botao variante="secundario" autoFocus onClick={aoFechar}>
          {cancelar}
        </Botao>
        <Botao variante="perigo" onClick={aoConfirmar}>
          {confirmar}
        </Botao>
      </div>
    </Dialogo>
  )
}
