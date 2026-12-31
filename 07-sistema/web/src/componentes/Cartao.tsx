import type { ReactNode } from 'react'
import { Link } from 'react-router'

/** Cartão de conteúdo; com "para", o cartão inteiro é o link. */
export function Cartao({ para, children }: { para?: string; children: ReactNode }) {
  return para ? (
    <Link to={para} className="cartao">
      {children}
    </Link>
  ) : (
    <div className="cartao">{children}</div>
  )
}
