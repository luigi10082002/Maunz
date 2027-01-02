import { Link } from 'react-router'

type Props = { rotulo: string; abas: { chave: string; texto: string }[]; atual: string; aoEscolher?: () => void; endereco?: (chave: string) => string }

/** Abas que são endereços (?secao=, ou o que "endereco" disser): navegação comum, com a atual em aria-current. */
export function Abas({ rotulo, abas, atual, aoEscolher, endereco = (chave) => `?secao=${chave}` }: Props) {
  return (
    <nav aria-label={rotulo} className="secoes">
      <ul>
        {abas.map((a) => (
          <li key={a.chave}>
            <Link to={endereco(a.chave)} replace aria-current={a.chave === atual ? 'page' : undefined} onClick={aoEscolher}>
              {a.texto}
            </Link>
          </li>
        ))}
      </ul>
    </nav>
  )
}
