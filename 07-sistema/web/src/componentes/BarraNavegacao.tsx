import { Link, NavLink } from 'react-router'
import { Logotipo } from '../tema/marca'
import { Botao } from './Botao'

type Props = { itens: readonly { para: string; texto: string }[]; aoSair: () => void }

/** Barra de cima: marca, menu do papel e sair. */
export function BarraNavegacao({ itens, aoSair }: Props) {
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
      <Botao variante="secundario" onClick={aoSair}>Sair</Botao>
    </header>
  )
}
