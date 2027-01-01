import { Link, NavLink } from 'react-router'
import { Logotipo } from '../tema/marca'
import type { ReactNode } from 'react'

type Props = { itens: readonly { para: string; texto: string }[]; acao: ReactNode }

/** Barra de cima: marca, menu e o botão de entrar ou sair. */
export function BarraNavegacao({ itens, acao }: Props) {
  return (
    <header className="topo">
      <Link to="/" className="marca">
        <Logotipo />
      </Link>
      {itens.length > 0 && (
        <nav aria-label="Principal">
          <ul>
            {itens.map((i) => (
              <li key={i.para}>
                <NavLink to={i.para}>{i.texto}</NavLink>
              </li>
            ))}
          </ul>
        </nav>
      )}
      {acao}
    </header>
  )
}
