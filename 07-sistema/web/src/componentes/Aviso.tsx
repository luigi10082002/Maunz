import type { ReactNode } from 'react'

/** Mensagem da tela: "ok" confirma sem interromper; "erro" interrompe o leitor de tela. */
export function Aviso({ tipo, children }: { tipo: 'ok' | 'erro'; children: ReactNode }) {
  return (
    <div role={tipo === 'ok' ? 'status' : 'alert'} className={tipo === 'ok' ? 'aviso-ok' : 'caixa-erro'}>
      {children}
    </div>
  )
}
