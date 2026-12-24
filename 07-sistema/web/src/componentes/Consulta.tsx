import type { ErroDaApi } from '../api/cliente'

/** Estado de carregando ou de erro, com "Tentar de novo". */
export function Espera({ erro, repetir }: { erro?: ErroDaApi; repetir: () => void }) {
  if (!erro) return <p role="status">Carregando...</p>
  return (
    <div role="alert" className="caixa-erro">
      <p>{erro.message}</p>
      <button type="button" onClick={repetir}>
        Tentar de novo
      </button>
    </div>
  )
}
