import { Link } from 'react-router'

type Props = { rotulo: string; abas: { chave: string; texto: string }[]; atual: string; aoEscolher?: () => void }

/** Abas que são endereços (?secao=): navegação comum, com a atual em aria-current. */
export function Abas({ rotulo, abas, atual, aoEscolher }: Props) {
  return (
    <nav aria-label={rotulo} className="secoes">
      <ul>
        {abas.map((a) => (
          <li key={a.chave}>
            <Link to={`?secao=${a.chave}`} replace aria-current={a.chave === atual ? 'page' : undefined} onClick={aoEscolher}>
              {a.texto}
            </Link>
          </li>
        ))}
      </ul>
    </nav>
  )
}
