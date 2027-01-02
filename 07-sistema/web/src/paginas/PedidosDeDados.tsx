import { useEffect, useState, type FormEvent } from 'react'
import { useSearchParams } from 'react-router'
import { chamar, ErroDaApi, type Pagina, type PedidoNaFilaDeDados } from '../api/cliente'
import { Aviso } from '../componentes/Aviso'
import { Botao } from '../componentes/Botao'
import { Espera } from '../componentes/Consulta'
import { DadosDoTitular } from '../componentes/DadosDoTitular'
import { Dialogo } from '../componentes/Dialogo'
import { Vazio } from '../componentes/Estados'
import { Paginacao } from '../componentes/Paginacao'
import { useConsulta } from '../componentes/useConsulta'
import { useSessao } from '../sessao'

const TAMANHO = 20
const situacoes: Record<string, string> = { pendente: 'Pendente', concluido: 'Concluído', recusado: 'Recusado' }
const tipos: Record<string, string> = { copia: 'Cópia dos dados', exclusao: 'Exclusão dos dados' }
const quando = (instante: string) => new Date(instante).toLocaleDateString('pt-BR')

/** A fila dos pedidos dos titulares (UC19). */
export function PedidosDeDados() {
  useEffect(() => {
    document.title = 'Pedidos de dados - Maunz'
  }, [])
  const [params, setParams] = useSearchParams()
  const filtro = params.get('situacao') ?? 'pendente'
  const pagina = Math.max(1, Number(params.get('pagina')) || 1)
  const caminho = `/api/v1/pedidos-de-dados?${new URLSearchParams({ ...(filtro === 'todos' ? {} : { status: filtro }), pagina: String(pagina), tamanho: String(TAMANHO) })}`
  const { dados, erro, repetir } = useConsulta(caminho, (t, sinal) => chamar<Pagina<PedidoNaFilaDeDados>>(t, 'GET', caminho, undefined, sinal))
  const [aviso, setAviso] = useState('')

  /** O nome e a versão de hoje, pela própria fila: ela também mostra cadastro excluído. */
  async function reler(token: string, clienteId: string) {
    const fila = await chamar<Pagina<PedidoNaFilaDeDados>>(token, 'GET', caminho)
    const p = fila.itens.find((i) => i.clienteId === clienteId)
    if (!p) throw new ErroDaApi(409, 'O pedido saiu da fila. Feche e confira a lista.')
    return { nome: p.cliente, versao: Number(p.clienteVersao) }
  }

  return (
    <>
      <h1>Pedidos de dados (LGPD)</h1>
      <p>Pedidos de cópia e de exclusão feitos pelos clientes. Para quem não tem conta, use o cadastro do cliente.</p>
      {aviso && <Aviso tipo="ok">{aviso}</Aviso>}
      <div className="filtros">
        <div className="campo">
          <label htmlFor="filtro-situacao">Situação</label>
          <select id="filtro-situacao" value={filtro} onChange={(e) => setParams({ situacao: e.target.value }, { replace: true })}>
            {Object.entries(situacoes).map(([valor, texto]) => <option key={valor} value={valor}>{texto}</option>)}
            <option value="todos">Todos</option>
          </select>
        </div>
      </div>
      {!dados ? (
        <Espera erro={erro} repetir={repetir} />
      ) : dados.itens.length === 0 ? (
        <Vazio><p>Nenhum pedido com este filtro.</p></Vazio>
      ) : (
        <>
          {dados.itens.map((p) => (
            <article key={p.id} className="cartao" aria-label={`${tipos[p.tipo]} de ${p.cliente}`}>
              <h2>{p.cliente}</h2>
              <p>{tipos[p.tipo]}, pedida em {quando(p.pedidoEm)}. {situacoes[p.status]}.</p>
              {p.motivo && <p className="texto-livre">Motivo: {p.motivo}</p>}
              {p.tipo === 'exclusao' && p.status === 'pendente' && (
                <>
                  <DadosDoTitular
                    clienteId={p.clienteId}
                    nome={p.cliente}
                    versao={Number(p.clienteVersao)}
                    reler={(t) => reler(t, p.clienteId)}
                    aoMudar={() => {
                      setAviso('Dados anonimizados.')
                      repetir()
                    }}
                  />
                  <Recusa
                    id={p.id}
                    cliente={p.cliente}
                    aoResolver={(texto) => {
                      setAviso(texto)
                      repetir()
                    }}
                  />
                </>
              )}
            </article>
          ))}
          <Paginacao pagina={pagina} paginas={Math.ceil(Number(dados.total) / TAMANHO)} ir={(n) => setParams({ situacao: filtro, pagina: String(n) }, { replace: true })} />
        </>
      )}
    </>
  )
}

function Recusa({ id, cliente, aoResolver }: { id: string; cliente: string; aoResolver: (aviso: string) => void }) {
  const { token } = useSessao()
  const [aberto, setAberto] = useState(false)
  const [motivo, setMotivo] = useState('')
  const [erro, setErro] = useState('')
  const [falha, setFalha] = useState('')
  const [enviando, setEnviando] = useState(false)
  const campo = `motivo-${id}`

  async function enviar(e: FormEvent) {
    e.preventDefault()
    if (!motivo.trim()) return setErro('Informe o motivo.')
    setEnviando(true)
    setFalha('')
    try {
      await chamar(await token(), 'POST', `/api/v1/pedidos-de-dados/${id}/recusa`, { motivo })
      aoResolver('Pedido recusado.')
    } catch (recusa) {
      const api = recusa instanceof ErroDaApi ? recusa : null
      // 409: alguém já atendeu o pedido; a lista é relida.
      if (api?.status === 409) return aoResolver(api.message)
      if (api?.erros.motivo) setErro(api.erros.motivo.join(' '))
      else setFalha(api?.message ?? 'Algo deu errado. Tente de novo.')
    } finally {
      setEnviando(false)
    }
  }

  return (
    <>
      <div className="acoes">
        <Botao variante="secundario" onClick={() => setAberto(true)}>Recusar</Botao>
      </div>
      <Dialogo aberto={aberto} titulo={`Recusar o pedido de ${cliente}?`} aoFechar={() => setAberto(false)}>
        {falha && <Aviso tipo="erro">{falha}</Aviso>}
        <form onSubmit={(e) => void enviar(e)} noValidate>
          <div className="campo">
            <label htmlFor={campo}>Motivo (o cliente vê)</label>
            <textarea
              id={campo}
              rows={3}
              value={motivo}
              aria-invalid={erro ? true : undefined}
              aria-describedby={erro ? `${campo}-erro` : undefined}
              onChange={(e) => {
                setMotivo(e.target.value)
                setErro('')
              }}
            />
            {erro && <p id={`${campo}-erro`} className="erro">{erro}</p>}
          </div>
          <div className="acoes">
            <Botao variante="secundario" onClick={() => setAberto(false)}>Cancelar</Botao>
            <Botao type="submit" disabled={enviando}>Recusar pedido</Botao>
          </div>
        </form>
      </Dialogo>
    </>
  )
}
