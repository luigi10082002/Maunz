import { useState, type FormEvent } from 'react'
import { chamar } from '../api/cliente'
import { dia } from '../numeros'
import { Botao } from './Botao'
import { Dialogo } from './Dialogo'
import { useAcaoNoPedido, type Recado } from './useAcaoNoPedido'

type Props = { pedido: { id: string; numero: number | string; versao: number | string }; mudou: (recado: Recado) => void }

/** Nova data de entrega combinada pela papelaria; o servidor move o vencimento do saldo e avisa o cliente. */
export function RemarcarEntrega({ pedido, mudou }: Props) {
  const [aberto, setAberto] = useState(false)
  const [data, setData] = useState('')
  const { ocupado, falhas, setFalhas, agir } = useAcaoNoPedido((recado) => {
    setAberto(false)
    mudou(recado)
  })

  function enviar(e: FormEvent) {
    e.preventDefault()
    if (!data) return setFalhas(['Informe a nova data.'])
    void agir(async (t) => {
      await chamar(t, 'PATCH', `/api/v1/pedidos/${pedido.id}/entrega-prevista`, { data, versao: pedido.versao })
      return `Entrega do pedido ${pedido.numero} remarcada para ${dia(data)}.`
    })
  }

  return (
    <>
      <Botao variante="secundario" onClick={() => setAberto(true)}>Remarcar entrega</Botao>
      <Dialogo aberto={aberto} titulo={`Remarcar a entrega do pedido ${pedido.numero}`} aoFechar={() => setAberto(false)}>
        <form onSubmit={enviar} noValidate>
          <p>O saldo passa a vencer na nova data. Cliente com conta recebe um e-mail; sem conta, avise pelo WhatsApp.</p>
          <div className="campo">
            <label htmlFor={`entrega-${pedido.id}`}>Nova data de entrega</label>
            <input id={`entrega-${pedido.id}`} type="date" autoFocus aria-invalid={falhas.length > 0} value={data} onChange={(e) => { setData(e.target.value); setFalhas([]) }} />
          </div>
          {falhas.map((f) => (
            <p key={f} role="alert" className="caixa-erro">{f}</p>
          ))}
          <div className="acoes">
            <Botao variante="secundario" onClick={() => setAberto(false)}>Voltar</Botao>
            <button type="submit" disabled={ocupado}>Remarcar</button>
          </div>
        </form>
      </Dialogo>
    </>
  )
}
