import type { ReactNode } from 'react'
import { Aviso } from './Aviso'
import { Botao } from './Botao'

export const Carregando = () => <p role="status">Carregando...</p>

export const Vazio = ({ children }: { children: ReactNode }) => <div className="vazio">{children}</div>

export function Falha({ mensagem, repetir }: { mensagem: string; repetir: () => void }) {
  return (
    <Aviso tipo="erro">
      <p>{mensagem}</p>
      <Botao onClick={repetir}>Tentar de novo</Botao>
    </Aviso>
  )
}
