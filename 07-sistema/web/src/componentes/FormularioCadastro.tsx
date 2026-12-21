import { useEffect, useRef, useState, type SyntheticEvent } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useBlocker, useNavigate, useParams } from 'react-router'
import { chamar, ErroDaApi } from '../api/cliente'
import { useSessao } from '../sessao'
import { Campo, type CampoConfig } from './Campo'
import { Dialogo } from './Dialogo'

export type Valores = Record<string, string>

type Props<R extends { versao: number | string }> = {
  /** Rota da API, como /api/v1/clientes. */
  recurso: string
  rotaLista: string
  /** Como a pessoa chama o cadastro: "cliente", "fornecedor". */
  singular: string
  artigo: 'o' | 'a'
  campos: CampoConfig[]
  vazio: Valores
  deResposta: (r: R) => Valores
  paraCorpo: (v: Valores) => Record<string, unknown>
  /** Aviso extra na confirmação de excluir. */
  avisoAoExcluir?: string
}

type Carga<R> = { chave: string; tipo: 'erro'; mensagem: string; naoExiste: boolean } | { chave: string; tipo: 'pronto'; registro: R }

/** Criar e editar um cadastro: erros do servidor junto aos campos, conflito de versão, saída com alterações e exclusão. */
export function FormularioCadastro<R extends { versao: number | string }>({ recurso, rotaLista, singular, artigo, campos, vazio, deResposta, paraCorpo, avisoAoExcluir }: Props<R>) {
  const { id } = useParams()
  const { token } = useSessao()
  const navegar = useNavigate()
  const [resultado, setResultado] = useState<Carga<R> | null>(null)
  const [tentativa, setTentativa] = useState(0)
  const chave = `${id}-${tentativa}`
  const carga = id ? (resultado?.chave === chave ? resultado : null) : { chave, tipo: 'pronto' as const, registro: null }

  useEffect(() => {
    if (!id) return
    const controle = new AbortController()
    token()
      .then((t) => chamar<R>(t, 'GET', `${recurso}/${id}`, undefined, controle.signal))
      .then((registro) => !controle.signal.aborted && setResultado({ chave, tipo: 'pronto', registro }))
      .catch((erro) => {
        if (controle.signal.aborted) return
        const e = erro instanceof ErroDaApi ? erro : null
        setResultado({ chave, tipo: 'erro', mensagem: e?.message ?? 'Algo deu errado. Tente de novo.', naoExiste: e?.status === 404 })
      })
    return () => controle.abort()
  }, [id, recurso, token, chave])

  if (carga === null) return <p role="status">Carregando...</p>
  if (carga.tipo === 'erro')
    return (
      <div role="alert" className="caixa-erro">
        <p>{carga.mensagem}</p>
        {carga.naoExiste ? (
          <Link className="botao" to={rotaLista}>
            Voltar para a lista
          </Link>
        ) : (
          <button type="button" onClick={() => setTentativa((n) => n + 1)}>
            Tentar de novo
          </button>
        )}
      </div>
    )

  const inicial = carga.registro
  return (
    <Formulario
      key={inicial ? `${id}-${inicial.versao}` : 'novo'}
      {...{ recurso, rotaLista, singular, artigo, campos, vazio, deResposta, paraCorpo, avisoAoExcluir, navegar, token }}
      id={id}
      inicial={inicial}
      aoRecarregar={() => setTentativa((n) => n + 1)}
    />
  )
}

type PropsInternas<R extends { versao: number | string }> = Props<R> & {
  id?: string
  inicial: R | null
  navegar: ReturnType<typeof useNavigate>
  token: () => Promise<string>
  aoRecarregar: () => void
}

function Formulario<R extends { versao: number | string }>({ recurso, rotaLista, singular, artigo, campos, vazio, deResposta, paraCorpo, avisoAoExcluir, id, inicial, navegar, token, aoRecarregar }: PropsInternas<R>) {
  const { register, handleSubmit, setError, setFocus, formState } = useForm<Valores>({ defaultValues: inicial ? deResposta(inicial) : vazio })
  const [versao, setVersao] = useState(inicial ? Number(inicial.versao) : 0)
  const [enviando, setEnviando] = useState(false)
  const emEnvio = useRef(false) // vale na hora; o botão só trava no desenho seguinte
  const [geral, setGeral] = useState<string | null>(null)
  const [conflito, setConflito] = useState(false)
  const [excluindo, setExcluindo] = useState(false)
  const [concluido, setConcluido] = useState<string | null>(null)
  const nomeNovo = artigo === 'o' ? 'novo' : 'nova'

  // Aviso ao sair com alterações: troca de tela pelo app e fechar a aba.
  const bloqueio = useBlocker(({ currentLocation, nextLocation }) => concluido === null && formState.isDirty && currentLocation.pathname !== nextLocation.pathname)
  useEffect(() => {
    if (!formState.isDirty || concluido !== null) return
    const aoSair = (e: BeforeUnloadEvent) => e.preventDefault()
    window.addEventListener('beforeunload', aoSair)
    return () => window.removeEventListener('beforeunload', aoSair)
  }, [formState.isDirty, concluido])

  // Só navega depois de a tela saber que terminou, para o aviso de "sair sem salvar" não aparecer.
  useEffect(() => {
    if (concluido !== null) navegar(rotaLista, { state: { aviso: concluido } })
  }, [concluido, navegar, rotaLista])

  const terminar = setConcluido

  async function enviar(valores: Valores) {
    if (emEnvio.current) return
    const invalidos = campos.flatMap((c) => {
      const mensagem = c.validar?.(valores[c.nome].trim())
      return mensagem ? [{ nome: c.nome, mensagem }] : []
    })
    if (invalidos.length > 0) return invalidos.forEach(({ nome, mensagem }, i) => setError(nome, { type: 'local', message: mensagem }, { shouldFocus: i === 0 }))
    emEnvio.current = true
    setEnviando(true)
    setGeral(null)
    try {
      const corpo = id ? { ...paraCorpo(valores), versao } : paraCorpo(valores)
      await chamar(await token(), id ? 'PATCH' : 'POST', id ? `${recurso}/${id}` : recurso, corpo)
      terminar(`${singular[0].toUpperCase()}${singular.slice(1)} ${id ? 'salv' : 'cadastrad'}${artigo === 'o' ? 'o' : 'a'}.`)
    } catch (erro) {
      emEnvio.current = false // só nas falhas: depois de salvar, a tela vai para a lista
      if (!(erro instanceof ErroDaApi)) return setGeral('Algo deu errado. Tente de novo.')
      const entradas = Object.entries(erro.erros).filter(([campo]) => campos.some((c) => c.nome === campo))
      if (erro.status === 409 && entradas.length === 0) return setConflito(true)
      if (entradas.length > 0) {
        entradas.forEach(([campo, mensagens], i) => setError(campo, { type: 'servidor', message: mensagens[0] }, { shouldFocus: i === 0 }))
        const outros = Object.entries(erro.erros).filter(([campo]) => !campos.some((c) => c.nome === campo))
        if (outros.length > 0) setGeral(outros.map(([, m]) => m[0]).join(' '))
      } else setGeral(erro.message)
    } finally {
      setEnviando(false)
    }
  }
  const salvar = (e: SyntheticEvent) => handleSubmit(enviar)(e)

  async function manterDigitado() {
    try {
      const atual = await chamar<R>(await token(), 'GET', `${recurso}/${id}`)
      setVersao(Number(atual.versao))
      setConflito(false)
      setFocus(campos[0].nome)
    } catch {
      setGeral('Não conseguimos buscar a versão nova. Tente de novo.')
    }
  }

  async function excluir() {
    try {
      await chamar(await token(), 'DELETE', `${recurso}/${id}`)
      terminar(`${singular[0].toUpperCase()}${singular.slice(1)} exclu${artigo === 'o' ? 'ído' : 'ída'}.`)
    } catch (erro) {
      setExcluindo(false)
      setGeral(erro instanceof ErroDaApi ? erro.message : 'Algo deu errado. Tente de novo.')
    }
  }

  return (
    <section aria-labelledby="titulo-form">
      <p>
        <Link className="voltar" to={rotaLista}>← Voltar para a lista</Link>
      </p>
      <h1 id="titulo-form">{id ? `Editar ${singular}` : `${singular[0].toUpperCase()}${singular.slice(1)} ${nomeNovo}`}</h1>

      {conflito && (
        <div role="alert" className="caixa-erro">
          <p>Alguém alterou {artigo === 'o' ? 'este' : 'esta'} {singular} antes de você. Se mantiver o que digitou e salvar, a alteração da outra pessoa será substituída.</p>
          <div className="acoes">
            <button type="button" onClick={aoRecarregar}>
              Recarregar e perder o que digitei
            </button>
            <button type="button" className="secundario" onClick={() => void manterDigitado()}>
              Manter o que digitei
            </button>
          </div>
        </div>
      )}
      {geral && (
        <p role="alert" className="caixa-erro">
          {geral}
        </p>
      )}

      <form onSubmit={(e) => void salvar(e)} noValidate>
        {campos.map((c) => (
          <Campo key={c.nome} campo={c} registro={register(c.nome, c.obrigatorio ? { required: `Informe ${c.rotulo.toLowerCase()}.` } : undefined)} erro={formState.errors[c.nome]} />
        ))}
        <div className="acoes">
          <button type="submit" disabled={enviando || conflito}>
            {enviando ? 'Salvando...' : 'Salvar'}
          </button>
          <Link className="botao secundario" to={rotaLista}>
            Cancelar
          </Link>
          {id && (
            <button type="button" className="perigo" onClick={() => setExcluindo(true)}>
              Excluir
            </button>
          )}
        </div>
      </form>

      <Dialogo aberto={excluindo} titulo={`Excluir ${artigo === 'o' ? 'este' : 'esta'} ${singular}?`} aoFechar={() => setExcluindo(false)}>
        <p>{avisoAoExcluir ?? `${artigo === 'o' ? 'Ele' : 'Ela'} deixa de aparecer na lista.`}</p>
        <div className="acoes">
          <button type="button" className="perigo" onClick={() => void excluir()}>
            Excluir
          </button>
          <button type="button" className="secundario" autoFocus onClick={() => setExcluindo(false)}>
            Cancelar
          </button>
        </div>
      </Dialogo>

      <Dialogo aberto={bloqueio.state === 'blocked'} titulo="Sair sem salvar?" aoFechar={() => bloqueio.state === 'blocked' && bloqueio.reset()}>
        <p>O que você digitou será perdido.</p>
        <div className="acoes">
          <button type="button" className="secundario" autoFocus onClick={() => bloqueio.state === 'blocked' && bloqueio.reset()}>
            Continuar editando
          </button>
          <button type="button" className="perigo" onClick={() => bloqueio.state === 'blocked' && bloqueio.proceed()}>
            Sair sem salvar
          </button>
        </div>
      </Dialogo>
    </section>
  )
}
