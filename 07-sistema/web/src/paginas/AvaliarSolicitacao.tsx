// A papelaria avalia a solicitação aberta do pedido fechado (UC10): antes e depois, alerta de compra e a resposta.
import { useState, type FormEvent } from 'react'
import { chamar, type ItemEntrada, type Modelo, type Pedido, type Solicitacao } from '../api/cliente'
import { Botao } from '../componentes/Botao'
import { Espera } from '../componentes/Consulta'
import { DialogoConfirmacao } from '../componentes/DialogoConfirmacao'
import { Pecas } from '../componentes/Pecas'
import { useAcaoNoPedido, type Recado } from '../componentes/useAcaoNoPedido'
import { useConsulta } from '../componentes/useConsulta'
import { avisoDeNumero, dia, emReais, lerNumero } from '../numeros'
import { EditorDaPeca } from '../personalizador/EditorDaPeca'
import type { Resposta } from './AvaliarPedido'
import { paraEntrada } from './itens'

type Props = { pedido: Pedido; digitado?: Resposta; anotar: (r: Resposta) => void; mudou: (recado: Recado) => void }

export function AvaliarSolicitacao({ pedido, ...resto }: Props) {
  const { dados, erro, repetir } = useConsulta(`solicitações ${pedido.id} ${pedido.versao}`, (t, sinal) =>
    chamar<Solicitacao[]>(t, 'GET', `/api/v1/pedidos/${pedido.id}/solicitacoes`, undefined, sinal),
  )
  if (!dados) return <Espera erro={erro} repetir={repetir} />
  const aberta = dados.find((s) => s.situacao === 'pendente' || s.situacao === 'aguardando_cliente')
  return aberta ? <Aberta key={aberta.id} pedido={pedido} solicitacao={aberta} {...resto} /> : null
}

function Aberta({ pedido, solicitacao: s, digitado, anotar, mudou }: Props & { solicitacao: Solicitacao }) {
  const { ocupado, falhas, setFalhas, agir } = useAcaoNoPedido(mudou)
  const [decisao, setDecisao] = useState<'aceitar' | 'negar' | null>(null)
  const [editando, setEditando] = useState<number | null>(null)
  const r: Resposta = digitado?.solicitacaoId === s.id ? digitado : { solicitacaoId: s.id, texto: '', total: '', entrega: '' }
  const cancelamento = s.tipo === 'cancelamento'
  const pendente = s.situacao === 'pendente'
  const pecas = r.itens ?? s.itensPedidos ?? pedido.itens.map(paraEntrada)
  // Itens refeitos e ainda não enviados: a prévia do servidor é a do pedido do cliente, não a deles.
  const refeito = pendente && !!r.itens
  // Com preço, prazo ou itens novos, é o cliente quem fecha.
  const propoe = !cancelamento && !!(r.total.trim() || r.entrega || r.itens || s.itensPedidos)

  function conferir(qual: 'aceitar' | 'negar') {
    if (qual === 'negar' && !r.texto.trim()) return setFalhas(['Informe o motivo da negativa.'])
    if (qual === 'aceitar' && lerNumero(r.total, 2) === undefined) return setFalhas([avisoDeNumero(r.total, '95,00', true)])
    setFalhas([])
    setDecisao(qual)
  }

  function responder() {
    const aceita = decisao === 'aceitar'
    setDecisao(null)
    void agir(async (t) => {
      await chamar<Solicitacao>(t, 'POST', `/api/v1/solicitacoes/${s.id}/resposta`, {
        decisao: aceita ? 'aceitar' : 'negar',
        resposta: r.texto,
        versao: s.versaoPedido,
        ...(aceita && { novoTotal: lerNumero(r.total, 2), novaEntrega: r.entrega || null, itens: r.itens }),
      })
      if (!aceita) return 'Solicitação negada.'
      if (propoe) return 'Proposta enviada ao cliente.'
      return cancelamento ? 'Pedido cancelado.' : 'Alteração aceita.'
    })
  }

  return (
    <section aria-labelledby="titulo-solicitacao">
      <h2 id="titulo-solicitacao">{cancelamento ? 'O cliente pediu o cancelamento' : 'O cliente pediu uma alteração'}</h2>
      <p className="texto-livre">{s.descricao}</p>
      {s.alertaCompra && (
        <p role="alert" className="aviso-escolha">
          Já houve compra de insumos para este pedido. Confira o que foi comprado antes de responder.
        </p>
      )}
      {s.itensPedidos && !s.itensPropostos && (
        <p className="caixa-erro">O que o cliente pediu não dá mais para montar com o catálogo de hoje. Proponha outros itens ou negue.</p>
      )}
      {s.itensPropostos && !refeito && <Pecas itens={s.itensPropostos} total={s.novoTotal ?? s.totalAtual} titulo="Como fica" />}
      {s.novoTotal != null && !refeito && (
        <p>
          Total hoje: {emReais(s.totalAtual)}. Novo total: <strong>{emReais(s.novoTotal)}</strong>. Diferença: {diferenca(Number(s.novoTotal) - Number(s.totalAtual))}.
        </p>
      )}
      {!pendente && (
        <>
          <p>Proposta enviada. Esperando o cliente confirmar.</p>
          {s.novaEntrega && <p>Nova entrega prevista: {dia(s.novaEntrega)}</p>}
          {s.resposta && <p className="texto-livre">Você respondeu: {s.resposta}</p>}
        </>
      )}
      {pendente && !cancelamento && (
        <>
          {r.itens && (
            <p className="dica">
              Você refez os itens: o total é calculado ao enviar a proposta.{' '}
              <Botao variante="secundario" onClick={() => anotar({ ...r, itens: undefined })}>Desfazer</Botao>
            </p>
          )}
          <div className="acoes">
            {pecas.map((_, n) => (
              <Botao key={n} variante="secundario" aria-expanded={editando === n} onClick={() => setEditando(editando === n ? null : n)}>
                {pecas.length > 1 ? `Propor outro item ${n + 1}` : 'Propor outros itens'}
              </Botao>
            ))}
          </div>
          {editando !== null && (
            <Peca
              key={editando}
              item={pecas[editando]}
              removidas={pedido.itens.find((i) => i.id === pecas[editando].id)?.fotosRemovidas ?? []}
              aoUsar={(novo) => {
                anotar({ ...r, itens: pecas.map((p, i) => (i === editando ? novo : p)) })
                setEditando(null)
              }}
            />
          )}
        </>
      )}
      {pendente && (
        <form noValidate aria-label="Resposta" onSubmit={(e: FormEvent) => (e.preventDefault(), conferir('aceitar'))}>
          {!cancelamento && (
            <>
              <div className="campo">
                <label htmlFor="novoTotal">Novo total (R$)</label>
                <input id="novoTotal" inputMode="decimal" value={r.total} onChange={(e) => anotar({ ...r, total: e.target.value })} />
                <span className="dica">Opcional. Sem ele, vale a soma dos itens mais o ajuste já combinado.</span>
              </div>
              <div className="campo">
                <label htmlFor="novaEntrega">Nova entrega</label>
                <input id="novaEntrega" type="date" value={r.entrega} onChange={(e) => anotar({ ...r, entrega: e.target.value })} />
                <span className="dica">Opcional.</span>
              </div>
            </>
          )}
          <div className="campo">
            <label htmlFor="resposta">Resposta ao cliente</label>
            <textarea id="resposta" rows={3} maxLength={1000} value={r.texto} onChange={(e) => anotar({ ...r, texto: e.target.value })} />
            <span className="dica">Obrigatória para negar.</span>
          </div>
          {falhas.length > 0 && (
            <div role="alert" className="caixa-erro">
              {falhas.map((f) => (
                <p key={f}>{f}</p>
              ))}
            </div>
          )}
          <div className="acoes">
            <Botao variante="secundario" disabled={ocupado} onClick={() => conferir('negar')}>Negar</Botao>
            <Botao type="submit" disabled={ocupado}>{propoe ? 'Enviar proposta ao cliente' : cancelamento ? 'Aceitar o cancelamento' : 'Aceitar a alteração'}</Botao>
          </div>
        </form>
      )}
      <DialogoConfirmacao
        aberto={decisao !== null}
        titulo={decisao === 'negar' ? 'Negar a solicitação?' : propoe ? 'Enviar a proposta?' : 'Aceitar a solicitação?'}
        confirmar={decisao === 'negar' ? 'Sim, negar' : propoe ? 'Sim, enviar' : 'Sim, aceitar'}
        cancelar="Voltar"
        aoConfirmar={responder}
        aoFechar={() => setDecisao(null)}
      >
        <p>
          {decisao === 'negar'
            ? 'A solicitação é encerrada e o pedido continua como está.'
            : propoe
              ? 'O pedido só muda se o cliente confirmar a proposta.'
              : cancelamento
                ? 'O pedido e as cobranças em aberto são cancelados. Não dá para desfazer.'
                : 'A solicitação é encerrada como aceita, sem mudar itens, preço nem prazo do pedido.'}
        </p>
      </DialogoConfirmacao>
    </section>
  )
}

const diferenca = (valor: number) => (valor > 0 ? `+ ${emReais(valor)}` : valor < 0 ? `- ${emReais(-valor)}` : 'nenhuma')

/** O personalizador aberto numa das peças da proposta. */
function Peca({ item, removidas, aoUsar }: { item: ItemEntrada; removidas: string[]; aoUsar: (novo: ItemEntrada) => void }) {
  const { dados, erro, repetir } = useConsulta(`modelo ${item.modeloId}`, (t, sinal) => chamar<Modelo>(t, 'GET', `/api/v1/modelos/${item.modeloId}`, undefined, sinal))
  if (erro?.status === 404) return <p>Este modelo saiu do catálogo; não dá para mudar a peça.</p>
  if (!dados) return <Espera erro={erro} repetir={repetir} />
  return <EditorDaPeca modelo={dados} inicial={item} removidas={removidas} intro={<p>Mude a peça e use na proposta.</p>} botao="Usar na proposta" aoEnviar={aoUsar} />
}
