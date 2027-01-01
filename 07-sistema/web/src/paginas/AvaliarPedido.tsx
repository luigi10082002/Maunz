import type { FormEvent } from 'react'
import { Link } from 'react-router'
import { chamar, type Cobrancas, type ItemEntrada, type Pedido } from '../api/cliente'
import { CancelarPedido } from '../componentes/CancelarPedido'
import { Espera } from '../componentes/Consulta'
import { Conversa } from '../componentes/Conversa'
import { Pecas } from '../componentes/Pecas'
import { QualidadeDasFotos } from '../componentes/QualidadeDasFotos'
import { RemarcarEntrega } from '../componentes/RemarcarEntrega'
import { SeloSituacao } from '../componentes/SeloSituacao'
import { proximoPassoDaEquipe } from '../componentes/situacoes'
import { useAcaoNoPedido, type Recado } from '../componentes/useAcaoNoPedido'
import { useConsulta } from '../componentes/useConsulta'
import { avisoDeNumero, dia, emReais, lerNumero } from '../numeros'
import { AvaliarSolicitacao } from './AvaliarSolicitacao'

/** O que foi digitado na avaliação; fica fora para valer depois de reler o pedido (409). */
export type Digitado = { prazo: string; comentario: string; ajuste: string; resposta?: Resposta }

/** A resposta a uma solicitação; "itens" só quando a papelaria refez alguma peça. */
export type Resposta = { solicitacaoId: string; texto: string; total: string; entrega: string; itens?: ItemEntrada[] }

type Props = { pedido: Pedido; digitado: Digitado; anotar: (d: Digitado) => void; mudou: (recado: Recado) => void }

const CANAIS: Record<string, string> = { site: 'Site', balcao: 'Balcão', whatsapp: 'WhatsApp' }
const CANCELAVEIS = ['enviado', 'aguardando_sinal', 'sinal_pago']
const NA_FILA = ['sinal_pago', 'em_producao', 'pronto']

/** O pedido enviado em diante: conferir a peça e as fotos e decidir (UC07). */
export function AvaliarPedido({ pedido, digitado, anotar, mudou }: Props) {
  const { ocupado, falhas, setFalhas, agir } = useAcaoNoPedido(mudou)
  const avaliando = pedido.situacao === 'enviado'
  return (
    <>
      <h1>Pedido {pedido.numero}</h1>
      <SeloSituacao situacao={pedido.situacao} />
      <p>
        Cliente: <strong>{pedido.cliente}</strong>. Canal: {CANAIS[pedido.canal] ?? pedido.canal}. Criado em {new Date(pedido.criadoEm).toLocaleDateString('pt-BR')}.
      </p>
      <p className="proximo-passo">{proximoPassoDaEquipe(pedido.situacao)}</p>
      <Pecas itens={pedido.itens} total={pedido.total} titulo="O que foi pedido" extra={(item) => <QualidadeDasFotos item={item} />} />
      {(pedido.situacao === 'aguardando_sinal' || pedido.situacao === 'sinal_pago') && (
        <AvaliarSolicitacao pedido={pedido} digitado={digitado.resposta} anotar={(resposta) => anotar({ ...digitado, resposta })} mudou={mudou} />
      )}
      {!avaliando && pedido.situacao !== 'cancelado' && <Entrega pedido={pedido} mudou={mudou} />}
      {falhas.length > 0 && (
        <div role="alert" className="caixa-erro">
          {falhas.map((f) => (
            <p key={f}>{f}</p>
          ))}
        </div>
      )}
      {avaliando && (
        <>
          <Aceite pedido={pedido} digitado={digitado} anotar={anotar} ocupado={ocupado} agir={agir} recusar={setFalhas} />
          <Devolucao pedido={pedido} digitado={digitado} anotar={anotar} ocupado={ocupado} agir={agir} recusar={setFalhas} />
        </>
      )}
      {CANCELAVEIS.includes(pedido.situacao) && <CancelarPedido pedido={pedido} ocupado={ocupado} agir={(a) => void agir(a)} />}
      <Conversa id={pedido.id} rotulo="Escrever para o cliente" />
    </>
  )
}

type PropsDaDecisao = Omit<Props, 'mudou'> & {
  ocupado: boolean
  agir: (acao: (token: string) => Promise<string>) => Promise<void>
  recusar: (falhas: string[]) => void
}

/** A data de daqui a tantos dias, só para a dica: quem calcula a entrega é o servidor. */
function daquiA(dias: number) {
  const data = new Date()
  data.setDate(data.getDate() + dias)
  return data.toLocaleDateString('pt-BR')
}

function Aceite({ pedido, digitado, anotar, ocupado, agir, recusar }: PropsDaDecisao) {
  const prazo = lerNumero(digitado.prazo, 0)
  const valido = !!prazo && prazo >= 1 && prazo <= 3650
  function aceitar(e: FormEvent) {
    e.preventDefault()
    if (!valido) return recusar(['O prazo de produção vai de 1 a 3650 dias.'])
    void agir(async (t) => {
      await chamar(t, 'POST', `/api/v1/pedidos/${pedido.id}/aceite`, { prazoProducaoDias: prazo, versao: pedido.versao })
      return `Pedido ${pedido.numero} aceito.`
    })
  }
  return (
    <form onSubmit={aceitar} noValidate aria-labelledby="titulo-aceite">
      <h2 id="titulo-aceite">Aceitar</h2>
      <div className="campo">
        <label htmlFor="prazo">Prazo de produção (dias)</label>
        <input id="prazo" inputMode="numeric" maxLength={4} value={digitado.prazo} onChange={(e) => anotar({ ...digitado, prazo: e.target.value })} />
        <span className="dica">
          Dias corridos contados do pagamento do sinal; sem sinal, do aceite. A data prevista é calculada pelo sistema.
          {valido && ` Contando de hoje: ${daquiA(prazo)}.`}
        </span>
      </div>
      <div className="acoes">
        <button type="submit" disabled={ocupado}>Aceitar o pedido</button>
      </div>
    </form>
  )
}

function Devolucao({ pedido, digitado, anotar, ocupado, agir, recusar }: PropsDaDecisao) {
  function devolver(e: FormEvent) {
    e.preventDefault()
    const ajuste = lerNumero(digitado.ajuste, 2)
    if (!digitado.comentario.trim()) return recusar(['Escreva o comentário para devolver o pedido.'])
    if (ajuste === undefined) return recusar([avisoDeNumero(digitado.ajuste, '-5,00', true)])
    void agir(async (t) => {
      await chamar(t, 'POST', `/api/v1/pedidos/${pedido.id}/devolucao`, { comentario: digitado.comentario, ajuste, versao: pedido.versao })
      return `Pedido ${pedido.numero} devolvido ao cliente.`
    })
  }
  return (
    <form onSubmit={devolver} noValidate aria-labelledby="titulo-devolucao">
      <h2 id="titulo-devolucao">Devolver</h2>
      <div className="campo">
        <label htmlFor="devolucao">O que precisa mudar</label>
        <textarea id="devolucao" rows={3} maxLength={1000} value={digitado.comentario} onChange={(e) => anotar({ ...digitado, comentario: e.target.value })} />
      </div>
      <div className="campo">
        <label htmlFor="ajuste">Ajuste no preço (R$)</label>
        <input id="ajuste" value={digitado.ajuste} onChange={(e) => anotar({ ...digitado, ajuste: e.target.value })} />
        <span className="dica">Opcional; negativo é desconto. Substitui o ajuste atual, e o cliente confirma ao reenviar.</span>
      </div>
      <div className="acoes">
        <button type="submit" className="secundario" disabled={ocupado}>Devolver ao cliente</button>
      </div>
    </form>
  )
}

/** Entrega prevista, sinal e saldo, como o servidor os gravou no aceite. */
function Entrega({ pedido, mudou }: Pick<Props, 'pedido' | 'mudou'>) {
  const { id } = pedido
  const naFila = NA_FILA.includes(pedido.situacao)
  const { dados, erro, repetir } = useConsulta(`cobranças ${id}`, (t, sinal) => chamar<Cobrancas>(t, 'GET', `/api/v1/pedidos/${id}/cobrancas`, undefined, sinal))
  if (!dados) return <Espera erro={erro} repetir={repetir} />
  return (
    <section aria-labelledby="titulo-entrega">
      <h2 id="titulo-entrega">Entrega e cobranças</h2>
      <p>
        Entrega prevista: <strong>{dados.entregaPrevista ? dia(dados.entregaPrevista) : 'sem data até o sinal ser pago'}</strong>
        {dados.entregaPrevista && !naFila && '. A data prevista é recalculada pelo sistema.'}
      </p>
      {naFila && (
        <div className="acoes">
          <RemarcarEntrega pedido={pedido} mudou={mudou} />
          <Link className="botao secundario" to="/producao">Ir para a produção</Link>
        </div>
      )}
      <dl className="valores">
        {dados.cobrancas.filter((c) => !c.cancelada).map((c) => (
          <div key={c.id} className="cobranca">
            <dt>{c.tipo === 'sinal' ? 'Sinal' : 'Saldo'}</dt>
            <dd>{emReais(c.valor)}</dd>
          </div>
        ))}
        <dt>Já pago</dt>
        <dd>{emReais(dados.recebido)}</dd>
        <dt>Falta pagar</dt>
        <dd>{emReais(dados.aPagar)}</dd>
      </dl>
    </section>
  )
}
