/** Mensagens que não pertencem a um campo. */
export function Gerais({ mensagens }: { mensagens: string[] }) {
  if (mensagens.length === 0) return null
  return (
    <div role="alert" className="caixa-erro">
      {mensagens.map((m, i) => (
        <p key={i}>{m}</p>
      ))}
    </div>
  )
}
