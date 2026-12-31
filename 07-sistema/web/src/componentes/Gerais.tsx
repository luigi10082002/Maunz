import { Aviso } from './Aviso'

/** Mensagens que não pertencem a um campo. */
export function Gerais({ mensagens }: { mensagens: string[] }) {
  if (mensagens.length === 0) return null
  return (
    <Aviso tipo="erro">
      {mensagens.map((m, i) => (
        <p key={i}>{m}</p>
      ))}
    </Aviso>
  )
}
