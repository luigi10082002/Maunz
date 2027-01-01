import { useEffect, useState } from 'react'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { chamar, ErroDaApi, type Cobrancas, type FormaAceita, type Pedido, type Solicitacao, type Termos } from '../api/cliente'
import { Botao } from '../componentes/Botao'
import { Espera } from '../componentes/Consulta'
import { Conversa } from '../componentes/Conversa'
import { Pecas } from '../componentes/Pecas'
import { SeloSituacao } from '../componentes/SeloSituacao'
import { proximoPasso } from '../componentes/situacoes'
import { useConsulta } from '../componentes/useConsulta'
import { dia, emReais } from '../numeros'
import { useSessao } from '../sessao'
import { PedirMudanca, SolicitacaoAberta, UltimaResposta, type Digitado } from './Mudancas'
import { ResumoEnvio } from './ResumoEnvio'

const mensagem = (erro: unknown) => (erro instanceof ErroDaApi ? erro.message : 'Algo deu errado. Tente de novo.')

/** O pedido do cliente: o rascunho confere e envia; o enviado acompanha (CA237). Nada de custo nem dado interno. */
export function MeuPedido() {
  const { id = '' } = useParams()
  const navegar = useNavigate()
  const { dados, erro, repetir } = useConsulta(`meu pedido ${id}`, (t, sinal) => chamar<Pedido>(t, 'GET', `/api/v1/pedidos/${id}`, undefined, sinal))
  // Fica aqui para valer depois de reler o pedido (409): o recado e o que já foi digitado.
  const [aviso, setAviso] = useState<string>((useLocation().state as { aviso?: string } | null)?.aviso ?? '')
  const [digitado, setDigitado] = useState<Digitado>({ diferente: '', motivo: '' })
  const mudou = (recado: string) => {
    setAviso(recado)
    repetir()
  }
  const titulo = !dados ? 'Pedido' : dados.situacao === 'rascunho' ? 'Conferir e enviar' : `Pedido ${dados.numero}`
  useEffect(() => {
    document.title = `${titulo} - Maunz`
  }, [titulo])

  return (
    <>
      <Link className="voltar" to="/meus-pedidos">Voltar para meus pedidos</Link>
      <h1>{titulo}</h1>
      <div aria-live="polite" className={aviso ? 'aviso-ok' : undefined}>{aviso}</div>
      {!dados && (erro?.status === 404 ? <p>Não encontramos este pedido.</p> : <Espera erro={erro} repetir={repetir} />)}
      {dados?.situacao === 'rascunho' && (
        <>
          {dados.devolucao && (
            <div className="caixa-erro">
              <p>{proximoPasso(dados.situacao, dados.devolucao)}</p>
              <p className="texto-livre">Comentário da papelaria: {dados.devolucao}</p>
            </div>
          )}
          <ResumoEnvio id={id} aoEnviar={(numero) => void navegar('/meus-pedidos', { state: { aviso: `Pedido ${numero} enviado à papelaria.` } })} />
          {dados.devolucao && <Conversa id={id} />}
        </>
      )}
      {dados && dados.situacao !== 'rascunho' && <Acompanhamento pedido={dados} digitado={digitado} anotar={setDigitado} mudou={mudou} />}
    </>
  )
}

function Acompanhamento({ pedido, digitado, anotar, mudou }: { pedido: Pedido; digitado: Digitado; anotar: (d: Digitado) => void; mudou: (recado: string) => void }) {
  const { dados, erro, repetir } = useConsulta(`solicitações ${pedido.id}`, (t, sinal) => chamar<Solicitacao[]>(t, 'GET', `/api/v1/pedidos/${pedido.id}/solicitacoes`, undefined, sinal))
  const aberta = dados?.find((s) => s.situacao === 'pendente' || s.situacao === 'aguardando_cliente')
  // O aceite das regras sobe a versão do pedido: as mudanças seguintes usam a nova, sem recarregar a tela.
  const { token } = useSessao()
  const [versao, setVersao] = useState(pedido.versao)
  async function reler() {
    setVersao((await chamar<Pedido>(await token(), 'GET', `/api/v1/pedidos/${pedido.id}`)).versao)
  }
  return (
    <>
      <SeloSituacao situacao={pedido.situacao} />
      <p className="proximo-passo">{proximoPasso(pedido.situacao)}</p>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {aberta && <SolicitacaoAberta key={aberta.id} pedido={pedido} solicitacao={aberta} mudou={mudou} />}
      {dados && !aberta && <UltimaResposta solicitacao={dados[0]} />}
      <Pecas itens={pedido.itens} total={pedido.total} />
      <Pagamento id={pedido.id} cancelado={pedido.situacao === 'cancelado'} />
      <TermosDoPedido id={pedido.id} situacao={pedido.situacao} aoAceitar={reler} />
      {dados && !aberta && <PedirMudanca pedido={{ ...pedido, versao }} digitado={digitado} anotar={anotar} mudou={mudou} />}
      <Conversa id={pedido.id} />
    </>
  )
}

/** Valores, vencimentos e formas aceitas. O pagamento é fora do sistema: nada aqui cobra. */
function Pagamento({ id, cancelado }: { id: string; cancelado: boolean }) {
  const { dados, erro, repetir } = useConsulta(`cobranças ${id}`, async (t, sinal) => ({
    conta: await chamar<Cobrancas>(t, 'GET', `/api/v1/pedidos/${id}/cobrancas`, undefined, sinal),
    formas: await chamar<FormaAceita[]>(t, 'GET', '/api/v1/formas-pagamento/aceitas', undefined, sinal),
  }))
  if (!dados) return <Espera erro={erro} repetir={repetir} />
  const { conta, formas } = dados
  const ativas = conta.cobrancas.filter((c) => !c.cancelada)
  return (
    <section aria-labelledby="titulo-pagamento">
      <h2 id="titulo-pagamento">Pagamento e entrega</h2>
      {!cancelado && (
        <p>
          Entrega prevista: <strong>{conta.entregaPrevista ? dia(conta.entregaPrevista) : 'ainda sem data'}</strong>
          {conta.entregaPrevista && '. Pode ser remarcada.'}
        </p>
      )}
      {ativas.length === 0 && <p>{cancelado ? 'Não há cobranças em aberto.' : 'Sinal e saldo aparecem quando a papelaria aceitar o pedido.'}</p>}
      {ativas.length > 0 && (
        <>
          <dl className="valores">
            {ativas.map((c) => (
              <div key={c.id} className="cobranca">
                <dt>
                  {c.tipo === 'sinal' ? 'Sinal' : 'Saldo'}
                  <span className="dica">{c.vencimento ? `vence em ${dia(c.vencimento)}` : c.tipo === 'sinal' ? 'antes da produção' : 'na entrega'}</span>
                </dt>
                <dd>{emReais(c.valor)}</dd>
              </div>
            ))}
            <dt>Já pago</dt>
            <dd>{emReais(conta.recebido)}</dd>
            <dt className="total">Falta pagar</dt>
            <dd className="total">{emReais(conta.aPagar)}</dd>
          </dl>
          {!cancelado && (
            <p>
              Pague direto à papelaria; o site não cobra.{' '}
              {formas.length > 0 && `Formas aceitas: ${formas.map((f) => (Number(f.maximoParcelas) > 1 ? `${f.nome} (até ${f.maximoParcelas}x)` : f.nome)).join(', ')}.`}
            </p>
          )}
        </>
      )}
    </section>
  )
}

function TermosDoPedido({ id, situacao, aoAceitar }: { id: string; situacao: string; aoAceitar: () => Promise<void> }) {
  const { token } = useSessao()
  const { dados, erro, repetir } = useConsulta(`termos ${id}`, (t, sinal) => chamar<Termos>(t, 'GET', `/api/v1/pedidos/${id}/termos`, undefined, sinal))
  const [falha, setFalha] = useState('')
  const [enviando, setEnviando] = useState(false)
  if (!dados) return <Espera erro={erro} repetir={repetir} />
  // Depois do sinal o aceite que valeu fica; antes dele, regra nova pede novo aceite.
  const antesDoSinal = situacao === 'enviado' || situacao === 'aguardando_sinal'
  const pede = situacao !== 'cancelado' && (!dados.aceitoEm || (antesDoSinal && Number(dados.versaoAceita) !== Number(dados.versao)))

  async function aceitar(versao: number) {
    setEnviando(true)
    setFalha('')
    try {
      await chamar<Termos>(await token(), 'POST', `/api/v1/pedidos/${id}/termos/aceite`, { versao })
      await aoAceitar()
      repetir()
    } catch (e) {
      // As regras mudaram enquanto eram lidas: busca o texto novo.
      if (e instanceof ErroDaApi && e.status === 409) repetir()
      setFalha(mensagem(e))
    } finally {
      setEnviando(false)
    }
  }

  return (
    <section aria-labelledby="titulo-termos">
      <h2 id="titulo-termos">Regras de cancelamento</h2>
      <p className="texto-livre">{dados.texto || 'A papelaria ainda não cadastrou o texto das regras.'}</p>
      {dados.aceitoEm && !pede && <p className="aviso-ok">Você aceitou em {new Date(dados.aceitoEm).toLocaleDateString('pt-BR')}.</p>}
      {falha && <p role="alert" className="caixa-erro">{falha}</p>}
      {pede && <Botao disabled={enviando} onClick={() => void aceitar(Number(dados.versao))}>Aceitar as regras</Botao>}
    </section>
  )
}
