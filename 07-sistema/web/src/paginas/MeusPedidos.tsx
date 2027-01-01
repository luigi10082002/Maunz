import { useEffect, useState } from 'react'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { buscarTodos, chamar, ErroDaApi, type PedidoResumo } from '../api/cliente'
import { Aviso } from '../componentes/Aviso'
import { Botao } from '../componentes/Botao'
import { Espera } from '../componentes/Consulta'
import { DialogoConfirmacao } from '../componentes/DialogoConfirmacao'
import { Vazio } from '../componentes/Estados'
import { SeloSituacao } from '../componentes/SeloSituacao'
import { situacoes } from '../componentes/situacoes'
import { useConsulta } from '../componentes/useConsulta'
import { emReais } from '../numeros'
import { useSessao } from '../sessao'
import { ResumoEnvio } from './ResumoEnvio'

const PROXIMO_PASSO: Record<string, string> = {
  rascunho: 'Confira o resumo e envie à papelaria.',
  enviado: 'Aguarde: a papelaria está avaliando.',
  aguardando_sinal: 'Pague o sinal à papelaria para a produção começar.',
  sinal_pago: 'Aguarde o início da produção.',
  em_producao: 'Aguarde: seu pedido está sendo feito.',
  pronto: 'Retire na papelaria e acerte o saldo.',
  entregue: 'Nada a fazer: pedido entregue.',
  cancelado: 'Nada a fazer: pedido cancelado.',
}

export function MeusPedidos() {
  useEffect(() => {
    document.title = 'Meus pedidos - Maunz'
  }, [])
  const { token } = useSessao()
  const navegar = useNavigate()
  const location = useLocation()
  const chegada = (location.state as { aviso?: string } | null)?.aviso
  const [aviso, setAviso] = useState(chegada)
  const [falha, setFalha] = useState('')
  const [situacao, setSituacao] = useState('')
  const [apagando, setApagando] = useState<PedidoResumo | null>(null)
  const { dados, erro, repetir } = useConsulta(`meus pedidos ${situacao}`, (t, sinal) =>
    buscarTodos<PedidoResumo>(t, `/api/v1/pedidos${situacao ? `?situacao=${situacao}` : ''}`, sinal),
  )

  // O aviso de chegada sai do histórico do navegador, para não voltar ao recarregar.
  useEffect(() => {
    if (chegada) void navegar(location.pathname, { replace: true, state: null })
  }, [chegada, location.pathname, navegar])

  async function apagar(pedido: PedidoResumo) {
    setApagando(null)
    setAviso(undefined)
    setFalha('')
    try {
      await chamar(await token(), 'DELETE', `/api/v1/pedidos/${pedido.id}`)
      setAviso(`Pedido ${pedido.numero} apagado.`)
      repetir()
    } catch (e) {
      setFalha(e instanceof ErroDaApi ? e.message : 'Algo deu errado. Tente de novo.')
    }
  }

  return (
    <>
      <h1>Meus pedidos</h1>
      {aviso && <Aviso tipo="ok">{aviso}</Aviso>}
      {falha && <Aviso tipo="erro">{falha}</Aviso>}
      <div className="campo">
        <label htmlFor="situacao">Situação</label>
        <select id="situacao" value={situacao} onChange={(e) => setSituacao(e.target.value)}>
          <option value="">Todas</option>
          {Object.entries(situacoes).map(([valor, nome]) => (
            <option key={valor} value={valor}>{nome}</option>
          ))}
        </select>
      </div>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {dados?.length === 0 && (
        <Vazio>
          {situacao ? <p>Nenhum pedido nesta situação.</p> : <p>Você ainda não tem pedidos. <Link to="/catalogo">Ver os modelos</Link></p>}
        </Vazio>
      )}
      {dados && dados.length > 0 && (
        <ul className="cartoes" aria-label="Meus pedidos">
          {dados.map((p) => (
            <li key={p.id} className="cartao">
              <h2>Pedido {p.numero}</h2>
              <SeloSituacao situacao={p.situacao} />
              <span>
                {emReais(p.total)}, criado em {new Date(p.criadoEm).toLocaleDateString('pt-BR')}
              </span>
              <p className="proximo-passo">{PROXIMO_PASSO[p.situacao]}</p>
              {p.situacao === 'rascunho' && (
                <div className="acoes">
                  <Link className="botao" to={`/meus-pedidos/${p.id}`} aria-label={`Conferir e enviar o pedido ${p.numero}`}>Conferir e enviar</Link>
                  <Botao variante="secundario" aria-label={`Apagar rascunho ${p.numero}`} onClick={() => setApagando(p)}>Apagar rascunho</Botao>
                </div>
              )}
            </li>
          ))}
        </ul>
      )}
      <DialogoConfirmacao aberto={apagando !== null} titulo={`Apagar o pedido ${apagando?.numero}?`} confirmar="Apagar" aoConfirmar={() => apagando && void apagar(apagando)} aoFechar={() => setApagando(null)}>
        <p>O rascunho e os itens dele serão apagados. Não dá para desfazer.</p>
      </DialogoConfirmacao>
    </>
  )
}

/** Resumo e envio de um rascunho aberto pela lista. */
export function MeuResumo() {
  const { id = '' } = useParams()
  const navegar = useNavigate()
  useEffect(() => {
    document.title = 'Resumo do pedido - Maunz'
  }, [])
  return (
    <>
      <Link className="voltar" to="/meus-pedidos">Voltar para meus pedidos</Link>
      <h1>Conferir e enviar</h1>
      <ResumoEnvio id={id} aoEnviar={(numero) => void navegar('/meus-pedidos', { state: { aviso: `Pedido ${numero} enviado à papelaria.` } })} />
    </>
  )
}
