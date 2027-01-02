import { Botao } from './Botao'

/** Anterior e próxima; some quando cabe em uma página. */
export function Paginacao({ pagina, paginas, ir }: { pagina: number; paginas: number; ir: (pagina: number) => void }) {
  if (paginas <= 1 && pagina <= 1) return null
  return (
    <div className="acoes">
      <Botao variante="secundario" disabled={pagina <= 1} onClick={() => ir(pagina - 1)}>Anterior</Botao>
      <span>Página {pagina} de {Math.max(1, paginas)}</span>
      <Botao variante="secundario" disabled={pagina >= paginas} onClick={() => ir(pagina + 1)}>Próxima</Botao>
    </div>
  )
}
