// Alteração e cancelamento pelo cliente, na tela do pedido (CA238).
import { useState } from 'react'
import { chamar, ErroDaApi, type Cancelamento, type Cobrancas, type Pedido, type Solicitacao } from '../api/cliente'
import { Botao } from '../componentes/Botao'
import { Espera } from '../componentes/Consulta'
import { DadosDoItem } from '../componentes/DadosDoItem'
import { DialogoConfirmacao } from '../componentes/DialogoConfirmacao'
import { useConsulta } from '../componentes/useConsulta'
import { emReais } from '../numeros'
import { useSessao } from '../sessao'

export type Digitado = { diferente: string; motivo: string }

const MAXIMO = 1000

const dia = (data?: string | null) => (data ? data.split('-').reverse().join('/') : 'sem data')

const fechado = (situacao: string) => situacao === 'aguardando_sinal' || situacao === 'sinal_pago'

/** Manda uma mudança; no 409 avisa e relê o pedido, nos demais erros mostra a mensagem e mantém o digitado. */
function useMandar(mudou: (recado: string) => void) {
  const { token } = useSessao()
  const [enviando, setEnviando] = useState(false)
  const [falha, setFalha] = useState('')
  async function mandar(chamada: (token: string) => Promise<string>) {
    setEnviando(true)
    setFalha('')
    try {
      mudou(await chamada(await token()))
    } catch (erro) {
      if (erro instanceof ErroDaApi && erro.status === 409) mudou(`${erro.message} Confira o pedido de novo.`)
      else if (erro instanceof ErroDaApi) setFalha(Object.values(erro.erros).flat().join(' ') || erro.message)
      else setFalha('Algo deu errado. Tente de novo.')
    } finally {
      setEnviando(false)
    }
  }
  return { mandar, enviando, falha, setFalha }
}

const Falha = ({ texto }: { texto: string }) => (texto ? <p role="alert" className="caixa-erro">{texto}</p> : null)

/** A solicitação sem desfecho: esperando a papelaria (pode retirar) ou com a proposta esperando o cliente. */
export function SolicitacaoAberta({ pedido, solicitacao: s, mudou }: { pedido: Pedido; solicitacao: Solicitacao; mudou: (recado: string) => void }) {
  const { mandar, enviando, falha } = useMandar(mudou)
  const [retirando, setRetirando] = useState(false)
  const nome = s.tipo === 'cancelamento' ? 'cancelamento' : 'alteração'

  function retirar() {
    setRetirando(false)
    void mandar(async (t) => {
      await chamar(t, 'DELETE', `/api/v1/solicitacoes/${s.id}?versao=${s.versaoPedido}`)
      return 'Solicitação retirada.'
    })
  }

  return (
    <section aria-labelledby="titulo-solicitacao">
      <h2 id="titulo-solicitacao">{s.situacao === 'pendente' ? `Seu pedido de ${nome} está com a papelaria` : 'A papelaria fez uma proposta'}</h2>
      <p className="texto-livre">Você escreveu: {s.descricao}</p>
      {s.situacao === 'aguardando_cliente' ? (
        <Proposta pedido={pedido} solicitacao={s} mudou={mudou} />
      ) : (
        <>
          <p>Enquanto não houver resposta, vale o pedido como está. Para pedir outra coisa, retire esta.</p>
          <Falha texto={falha} />
          <Botao variante="secundario" disabled={enviando} onClick={() => setRetirando(true)}>Retirar a solicitação</Botao>
          <DialogoConfirmacao aberto={retirando} titulo="Retirar a solicitação?" confirmar="Retirar" cancelar="Voltar" aoConfirmar={retirar} aoFechar={() => setRetirando(false)}>
            <p>A papelaria não vai responder a ela. O pedido continua como está.</p>
          </DialogoConfirmacao>
        </>
      )}
    </section>
  )
}

/** Antes e depois; os botões só aparecem com os dois lados na tela. */
function Proposta({ pedido, solicitacao: s, mudou }: { pedido: Pedido; solicitacao: Solicitacao; mudou: (recado: string) => void }) {
  const { dados, erro, repetir } = useConsulta(`proposta ${s.id}`, (t, sinal) => chamar<Cobrancas>(t, 'GET', `/api/v1/pedidos/${pedido.id}/cobrancas`, undefined, sinal))
  const { mandar, enviando, falha } = useMandar(mudou)
  const [decisao, setDecisao] = useState<boolean | null>(null)
  if (!dados) return <Espera erro={erro} repetir={repetir} />
  const lados = [
    { nome: 'Como está', itens: pedido.itens, total: s.totalAtual, entrega: dados.entregaPrevista },
    { nome: 'Como fica', itens: s.itensPropostos ?? [], total: s.novoTotal ?? s.totalAtual, entrega: s.novaEntrega ?? dados.entregaPrevista },
  ]

  function responder(confirma: boolean) {
    setDecisao(null)
    void mandar(async (t) => {
      await chamar<Solicitacao>(t, 'POST', `/api/v1/solicitacoes/${s.id}/confirmacao`, { confirma, versao: Number(s.versaoPedido) })
      return confirma ? 'Proposta confirmada. O pedido foi atualizado.' : 'Proposta recusada. O pedido continua como estava.'
    })
  }

  return (
    <>
      {s.resposta && <p className="texto-livre">A papelaria respondeu: {s.resposta}</p>}
      {lados.map((lado) => (
        <div key={lado.nome} className="cartao" role="group" aria-label={lado.nome}>
          <strong>{lado.nome}</strong>
          {lado.itens.map((i) => (
            <DadosDoItem key={i.id} item={i} />
          ))}
          <span>Total: {emReais(lado.total)}</span>
          <span>Entrega prevista: {dia(lado.entrega)}</span>
        </div>
      ))}
      <p>O sinal já combinado não muda; a diferença vai para o saldo.</p>
      <Falha texto={falha} />
      <div className="acoes">
        <Botao variante="secundario" disabled={enviando} onClick={() => setDecisao(false)}>Recusar</Botao>
        <Botao disabled={enviando} onClick={() => setDecisao(true)}>Confirmar a proposta</Botao>
      </div>
      <DialogoConfirmacao
        aberto={decisao !== null}
        titulo={decisao ? 'Confirmar a proposta?' : 'Recusar a proposta?'}
        confirmar={decisao ? 'Sim, confirmar' : 'Sim, recusar'}
        cancelar="Voltar"
        aoConfirmar={() => responder(decisao!)}
        aoFechar={() => setDecisao(null)}
      >
        <p>{decisao ? `O pedido passa a ser o da proposta, com total de ${emReais(lados[1].total)}. Não dá para desfazer.` : 'O pedido continua como estava e esta solicitação é encerrada.'}</p>
      </DialogoConfirmacao>
    </>
  )
}

const DESFECHOS: Record<string, string> = { aceita: 'foi aceito', negada: 'foi negado', recusada_cliente: 'teve a proposta recusada por você', retirada: 'foi retirado' }

/** Como terminou a última solicitação, com o que a papelaria escreveu. */
export function UltimaResposta({ solicitacao: s }: { solicitacao?: Solicitacao }) {
  if (!s || s.situacao === 'retirada' || !DESFECHOS[s.situacao]) return null
  return (
    <p className="texto-livre">
      Seu último pedido de {s.tipo === 'cancelamento' ? 'cancelamento' : 'alteração'} {DESFECHOS[s.situacao]}.{s.resposta && ` A papelaria respondeu: ${s.resposta}`}
    </p>
  )
}

/** "Pedir alteração" (só pedido fechado) e o cancelamento, enquanto não entrou em produção. */
export function PedirMudanca({ pedido, digitado, anotar, mudou }: { pedido: Pedido; digitado: Digitado; anotar: (d: Digitado) => void; mudou: (recado: string) => void }) {
  const [aberto, setAberto] = useState(digitado.diferente !== '')
  const { diferente, motivo } = digitado
  const [cancelando, setCancelando] = useState(false)
  const alteracao = useMandar(mudou)
  const cancelamento = useMandar(mudou)
  if (pedido.situacao === 'em_producao' || pedido.situacao === 'pronto')
    return <p>O pedido já está em produção e não aceita mudança nem cancelamento pelo site. Fale com a papelaria.</p>
  const fechou = fechado(pedido.situacao)
  if (!fechou && pedido.situacao !== 'enviado') return null

  function enviar() {
    if (!diferente.trim()) return alteracao.setFalha('Descreva a alteração.')
    void alteracao.mandar(async (t) => {
      await chamar<Solicitacao>(t, 'POST', `/api/v1/pedidos/${pedido.id}/solicitacoes`, { descricao: diferente, versao: Number(pedido.versao) })
      anotar({ ...digitado, diferente: '' })
      return 'Pedido de alteração enviado à papelaria.'
    })
  }

  function cancelar() {
    setCancelando(false)
    if (!motivo.trim()) return cancelamento.setFalha('Informe o motivo do cancelamento.')
    void cancelamento.mandar(async (t) => {
      const r = await chamar<Cancelamento>(t, 'POST', `/api/v1/pedidos/${pedido.id}/cancelamento`, { motivo, versao: Number(pedido.versao) })
      anotar({ ...digitado, motivo: '' })
      return r.solicitacao ? 'Pedido de cancelamento enviado à papelaria.' : 'Pedido cancelado.'
    })
  }

  return (
    <section aria-labelledby="titulo-mudanca">
      <h2 id="titulo-mudanca">{fechou ? 'Mudar ou cancelar' : 'Cancelar'}</h2>
      {fechou && (
        <>
          <Botao variante="secundario" aria-expanded={aberto} onClick={() => setAberto(!aberto)}>Pedir alteração</Botao>
          {aberto && (
            <>
              {pedido.itens.map((i, n) => (
                <p key={i.id}>
                  <Botao variante="secundario" para={`/meus-pedidos/${pedido.id}/alterar/${i.id}`}>
                    {pedido.itens.length > 1 ? `Mudar o item ${n + 1} no personalizador` : 'Mudar no personalizador'}
                  </Botao>
                </p>
              ))}
              <div className="campo">
                <label htmlFor="diferente">Quero algo diferente</label>
                <textarea id="diferente" rows={4} maxLength={MAXIMO} value={diferente} onChange={(e) => anotar({ ...digitado, diferente: e.target.value })} />
              </div>
              <Falha texto={alteracao.falha} />
              <Botao disabled={alteracao.enviando} onClick={enviar}>Enviar à papelaria</Botao>
            </>
          )}
        </>
      )}
      <div className="campo">
        <label htmlFor="motivo">Motivo do cancelamento</label>
        <textarea id="motivo" rows={2} maxLength={MAXIMO} value={motivo} onChange={(e) => { anotar({ ...digitado, motivo: e.target.value }); cancelamento.setFalha('') }} />
      </div>
      <Falha texto={cancelamento.falha} />
      <Botao variante="perigo" disabled={cancelamento.enviando} onClick={() => (motivo.trim() ? setCancelando(true) : cancelamento.setFalha('Informe o motivo do cancelamento.'))}>
        Cancelar o pedido
      </Botao>
      <DialogoConfirmacao aberto={cancelando} titulo={`Cancelar o pedido ${pedido.numero}?`} confirmar="Sim, cancelar" cancelar="Voltar" aoConfirmar={cancelar} aoFechar={() => setCancelando(false)}>
        <p>
          {fechou
            ? 'A papelaria precisa responder; até lá o pedido continua valendo. Valem as regras de cancelamento desta página: o que já foi comprado ou feito pode ser descontado da devolução.'
            : 'O pedido é cancelado na hora. Não dá para desfazer.'}
        </p>
      </DialogoConfirmacao>
    </section>
  )
}
