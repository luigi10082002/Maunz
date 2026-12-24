import { lazy, Suspense, useEffect, useState, useSyncExternalStore } from 'react'
import { Link, useLocation, useSearchParams } from 'react-router'
import { chamar, ErroDaApi, type Pagina } from '../api/cliente'
import { useSessao } from '../sessao'

export type Coluna<T> = { titulo: string; valor: (item: T) => string; classe?: (item: T) => string | undefined }

type Props<T extends { id: string }> = {
  titulo: string
  recurso: string
  rotaBase: string
  colunas: Coluna<T>[]
  textoNovo: string
  textoVazio: string
  rotuloBusca: string
}

const TAMANHO = 20
const ESPERA_DA_BUSCA_MS = 300
const Grade = lazy(() => import('./Grade'))

const consultaLarga = '(min-width: 768px)'
function useTelaLarga() {
  return useSyncExternalStore(
    (aviso) => {
      const lista = window.matchMedia(consultaLarga)
      lista.addEventListener('change', aviso)
      return () => lista.removeEventListener('change', aviso)
    },
    () => window.matchMedia(consultaLarga).matches,
  )
}

type Estado<T> = { chave: string; tipo: 'erro'; mensagem: string } | { chave: string; tipo: 'ok'; dados: Pagina<T> }

/** Lista com busca, páginas de 20, cartões no celular e grade no computador; a primeira coluna leva à edição. */
export function ListaCadastro<T extends { id: string }>({ titulo, recurso, rotaBase, colunas, textoNovo, textoVazio, rotuloBusca }: Props<T>) {
  const { token } = useSessao()
  const [params, setParams] = useSearchParams()
  const location = useLocation()
  const larga = useTelaLarga()
  const q = params.get('q') ?? ''
  const pagina = Math.max(1, Number(params.get('pagina')) || 1)
  const [texto, setTexto] = useState(q)
  const [resultado, setResultado] = useState<Estado<T> | null>(null)
  const [tentativa, setTentativa] = useState(0)
  const chave = `${q}|${pagina}|${tentativa}`
  // Resultado de outra busca conta como "carregando": nada velho aparece no lugar do novo.
  const estado = resultado?.chave === chave ? resultado : null
  const aviso = (location.state as { aviso?: string } | null)?.aviso

  // Espera uma pausa na digitação antes de buscar.
  useEffect(() => {
    if (texto.trim() === q) return
    const espera = setTimeout(() => setParams(texto.trim() ? { q: texto.trim() } : {}, { replace: true }), ESPERA_DA_BUSCA_MS)
    return () => clearTimeout(espera)
  }, [texto, q, setParams])

  // Cada busca cancela a anterior: uma resposta atrasada nunca troca o resultado mais novo.
  useEffect(() => {
    const controle = new AbortController()
    const consulta = new URLSearchParams({ pagina: String(pagina), tamanho: String(TAMANHO) })
    if (q) consulta.set('q', q)
    token()
      .then((t) => chamar<Pagina<T>>(t, 'GET', `${recurso}?${consulta}`, undefined, controle.signal))
      .then((dados) => {
        if (!controle.signal.aborted) setResultado({ chave, tipo: 'ok', dados: { ...dados, total: Number(dados.total) } })
      })
      .catch((erro) => {
        if (controle.signal.aborted) return
        setResultado({ chave, tipo: 'erro', mensagem: erro instanceof ErroDaApi ? erro.message : 'Algo deu errado. Tente de novo.' })
      })
    return () => controle.abort()
  }, [q, pagina, chave, recurso, token])

  const irPara = (n: number) => setParams(q ? { q, pagina: String(n) } : { pagina: String(n) })
  const totalPaginas = estado?.tipo === 'ok' ? Math.max(1, Math.ceil(estado.dados.total / TAMANHO)) : 1

  return (
    <section aria-labelledby="titulo-lista">
      <div className="cabecalho-lista">
        <h1 id="titulo-lista">{titulo}</h1>
        <Link className="botao" to={`${rotaBase}/novo`}>
          {textoNovo}
        </Link>
      </div>
      {aviso && <p role="status" className="aviso-ok">{aviso}</p>}
      <div className="campo">
        <label htmlFor="busca">{rotuloBusca}</label>
        <input id="busca" type="search" value={texto} onChange={(e) => setTexto(e.target.value)} autoComplete="off" />
      </div>

      <div aria-live="polite">
        {estado === null && <p role="status">Carregando...</p>}
        {estado?.tipo === 'erro' && (
          <div role="alert" className="caixa-erro">
            <p>{estado.mensagem}</p>
            <button type="button" onClick={() => setTentativa((n) => n + 1)}>
              Tentar de novo
            </button>
          </div>
        )}
        {estado?.tipo === 'ok' && estado.dados.itens.length === 0 && (
          <div className="vazio">
            {estado.dados.total > 0 ? (
              <>
                <p>Esta página não existe.</p>
                <button type="button" className="secundario" onClick={() => irPara(1)}>
                  Ir para a primeira página
                </button>
              </>
            ) : q ? (
              <>
                <p>Nada encontrado para “{q}”.</p>
                <button type="button" className="secundario" onClick={() => { setTexto(''); setParams({}) }}>
                  Limpar a busca
                </button>
              </>
            ) : (
              <>
                <p>{textoVazio}</p>
                <Link className="botao" to={`${rotaBase}/novo`}>
                  {textoNovo}
                </Link>
              </>
            )}
          </div>
        )}
      </div>

      {estado?.tipo === 'ok' && estado.dados.itens.length > 0 && (
        <>
          {larga ? (
            <Suspense fallback={<p role="status">Carregando...</p>}>
              <Grade itens={estado.dados.itens} colunas={colunas} rotaBase={rotaBase} />
            </Suspense>
          ) : (
            <ul className="cartoes" aria-label={titulo}>
              {estado.dados.itens.map((item) => (
                <li key={item.id}>
                  <Link to={`${rotaBase}/${item.id}`} className="cartao">
                    <strong>{colunas[0].valor(item)}</strong>
                    {colunas.slice(1).map((c) => {
                      const v = c.valor(item)
                      return v ? (
                        <span key={c.titulo} className={c.classe?.(item)}>
                          {c.titulo}: {v}
                        </span>
                      ) : null
                    })}
                  </Link>
                </li>
              ))}
            </ul>
          )}
          <nav className="paginas" aria-label="Páginas">
            <button type="button" className="secundario" disabled={pagina <= 1} onClick={() => irPara(pagina - 1)}>
              Anterior
            </button>
            <span>
              Página {pagina} de {totalPaginas} ({estado.dados.total})
            </span>
            <button type="button" className="secundario" disabled={pagina >= totalPaginas} onClick={() => irPara(pagina + 1)}>
              Próxima
            </button>
          </nav>
        </>
      )}
    </section>
  )
}
