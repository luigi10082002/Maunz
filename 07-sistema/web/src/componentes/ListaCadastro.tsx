import { lazy, Suspense, useEffect, useState, useSyncExternalStore } from 'react'
import { Link, useLocation, useSearchParams } from 'react-router'
import { chamar, ErroDaApi, type Pagina } from '../api/cliente'
import { useSessao } from '../sessao'
import { Aviso } from './Aviso'
import { Cartao } from './Cartao'
import { Carregando, Falha, Vazio } from './Estados'

export type Coluna<T> = { titulo: string; valor: (item: T) => string; classe?: (item: T) => string | undefined }

/** Filtro além da busca, guardado no endereço: lista de opções ou, sem elas, uma data. `desde` é a data que não pode vir depois. */
export type Filtro = { nome: string; rotulo: string; desde?: string; opcoes?: { valor: string; texto: string }[] }

type Props<T extends { id: string }> = {
  titulo: string
  recurso: string
  rotaBase: string
  colunas: Coluna<T>[]
  textoNovo: string
  textoVazio: string
  rotuloBusca: string
  filtros?: Filtro[]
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

type Estado<T> = { chave: string; tipo: 'erro'; mensagem: string; campos: Record<string, string[]> } | { chave: string; tipo: 'ok'; dados: Pagina<T> }

/** Troca um parâmetro do endereço e volta para a primeira página. */
function trocar(atuais: URLSearchParams, nome: string, valor: string) {
  const novos = new URLSearchParams(atuais)
  if (valor) novos.set(nome, valor)
  else novos.delete(nome)
  novos.delete('pagina')
  return novos
}

/** Lista com busca, páginas de 20, cartões no celular e grade no computador; a primeira coluna leva à edição. */
export function ListaCadastro<T extends { id: string }>({ titulo, recurso, rotaBase, colunas, textoNovo, textoVazio, rotuloBusca, filtros = [] }: Props<T>) {
  const { token } = useSessao()
  const [params, setParams] = useSearchParams()
  const location = useLocation()
  const larga = useTelaLarga()
  const q = params.get('q') ?? ''
  const pagina = Math.max(1, Number(params.get('pagina')) || 1)
  const [texto, setTexto] = useState(q)
  const [resultado, setResultado] = useState<Estado<T> | null>(null)
  const [tentativa, setTentativa] = useState(0)
  const escolhidos = new URLSearchParams(filtros.flatMap((f) => (params.get(f.nome) ? [[f.nome, params.get(f.nome)!]] : []))).toString()
  const chave = `${q}|${pagina}|${escolhidos}|${tentativa}`
  // Resultado de outra busca conta como "carregando": nada velho aparece no lugar do novo.
  const estado = resultado?.chave === chave ? resultado : null
  // Período invertido nem chega à API.
  const invertido = filtros.find((f) => f.desde && params.get(f.nome) && params.get(f.desde) && params.get(f.nome)! < params.get(f.desde)!)?.nome
  const erroDoFiltro = (nome: string) => (nome === invertido ? 'O fim é antes do começo.' : estado?.tipo === 'erro' ? estado.campos[nome]?.join(' ') : undefined)
  const filtroRecusado = filtros.some((f) => erroDoFiltro(f.nome))
  const aviso = (location.state as { aviso?: string } | null)?.aviso

  // Espera uma pausa na digitação antes de buscar.
  useEffect(() => {
    if (texto.trim() === q) return
    const espera = setTimeout(() => setParams((atuais) => trocar(atuais, 'q', texto.trim()), { replace: true }), ESPERA_DA_BUSCA_MS)
    return () => clearTimeout(espera)
  }, [texto, q, setParams])

  // Cada busca cancela a anterior: uma resposta atrasada nunca troca o resultado mais novo.
  useEffect(() => {
    if (invertido) return
    const controle = new AbortController()
    const consulta = new URLSearchParams(escolhidos)
    consulta.set('pagina', String(pagina))
    consulta.set('tamanho', String(TAMANHO))
    if (q) consulta.set('q', q)
    token()
      .then((t) => chamar<Pagina<T>>(t, 'GET', `${recurso}?${consulta}`, undefined, controle.signal))
      .then((dados) => {
        if (!controle.signal.aborted) setResultado({ chave, tipo: 'ok', dados: { ...dados, total: Number(dados.total) } })
      })
      .catch((erro) => {
        if (controle.signal.aborted) return
        setResultado({ chave, tipo: 'erro', mensagem: erro instanceof ErroDaApi ? erro.message : 'Algo deu errado. Tente de novo.', campos: erro instanceof ErroDaApi ? erro.erros : {} })
      })
    return () => controle.abort()
  }, [q, pagina, escolhidos, invertido, chave, recurso, token])

  const irPara = (n: number) => setParams((atuais) => {
    const novos = new URLSearchParams(atuais)
    novos.set('pagina', String(n))
    return novos
  })
  const totalPaginas = estado?.tipo === 'ok' ? Math.max(1, Math.ceil(estado.dados.total / TAMANHO)) : 1

  return (
    <section aria-labelledby="titulo-lista">
      <div className="cabecalho-lista">
        <h1 id="titulo-lista">{titulo}</h1>
        <Link className="botao" to={`${rotaBase}/novo`}>
          {textoNovo}
        </Link>
      </div>
      {aviso && <Aviso tipo="ok">{aviso}</Aviso>}
      <div className="campo">
        <label htmlFor="busca">{rotuloBusca}</label>
        <input id="busca" type="search" value={texto} onChange={(e) => setTexto(e.target.value)} autoComplete="off" />
      </div>

      {filtros.length > 0 && (
        <div className="filtros">
          {filtros.map((f) => {
            const valor = params.get(f.nome) ?? ''
            const erro = erroDoFiltro(f.nome)
            const mudar = (novo: string) => setParams((atuais) => trocar(atuais, f.nome, novo), { replace: true })
            return (
              <div key={f.nome} className="campo">
                <label htmlFor={`filtro-${f.nome}`}>{f.rotulo}</label>
                {f.opcoes ? (
                  <select id={`filtro-${f.nome}`} value={valor} onChange={(e) => mudar(e.target.value)}>
                    {f.opcoes.map((o) => (
                      <option key={o.valor} value={o.valor}>{o.texto}</option>
                    ))}
                  </select>
                ) : (
                  <input id={`filtro-${f.nome}`} type="date" value={valor} aria-invalid={!!erro} aria-describedby={erro ? `erro-${f.nome}` : undefined} onChange={(e) => mudar(e.target.value)} />
                )}
                {erro && <p id={`erro-${f.nome}`} role="alert" className="caixa-erro">{erro}</p>}
              </div>
            )
          })}
        </div>
      )}

      <div aria-live="polite">
        {estado === null && !filtroRecusado && <Carregando />}
        {estado?.tipo === 'erro' && !filtroRecusado && <Falha mensagem={estado.mensagem} repetir={() => setTentativa((n) => n + 1)} />}
        {estado?.tipo === 'ok' && estado.dados.itens.length === 0 && (
          <Vazio>
            {estado.dados.total > 0 ? (
              <>
                <p>Esta página não existe.</p>
                <button type="button" className="secundario" onClick={() => irPara(1)}>
                  Ir para a primeira página
                </button>
              </>
            ) : escolhidos ? (
              <>
                <p>Nada encontrado com esses filtros.</p>
                <button type="button" className="secundario" onClick={() => { setTexto(''); setParams({}) }}>
                  Limpar os filtros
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
          </Vazio>
        )}
      </div>

      {estado?.tipo === 'ok' && estado.dados.itens.length > 0 && (
        <>
          {larga ? (
            <Suspense fallback={<Carregando />}>
              <Grade itens={estado.dados.itens} colunas={colunas} rotaBase={rotaBase} />
            </Suspense>
          ) : (
            <ul className="cartoes" aria-label={titulo}>
              {estado.dados.itens.map((item) => (
                <li key={item.id}>
                  <Cartao para={`${rotaBase}/${item.id}`}>
                    <strong>{colunas[0].valor(item)}</strong>
                    {colunas.slice(1).map((c) => {
                      const v = c.valor(item)
                      return v ? (
                        <span key={c.titulo} className={c.classe?.(item)}>
                          {c.titulo}: {v}
                        </span>
                      ) : null
                    })}
                  </Cartao>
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
