import { useState } from 'react'
import { chamar, type Pedido } from '../api/cliente'
import { Botao } from './Botao'
import { DialogoConfirmacao } from './DialogoConfirmacao'

type Props = { pedido: Pedido; ocupado: boolean; agir: (acao: (token: string) => Promise<string>) => void }

/** Cancelamento pela papelaria: direto, mesmo no pedido fechado, e sempre com motivo. */
export function CancelarPedido({ pedido, ocupado, agir }: Props) {
  const [aberto, setAberto] = useState(false)
  const [motivo, setMotivo] = useState('')
  const [falta, setFalta] = useState(false)

  function confirmar() {
    if (!motivo.trim()) return setFalta(true)
    setAberto(false)
    agir(async (t) => {
      await chamar(t, 'POST', `/api/v1/pedidos/${pedido.id}/cancelamento`, { motivo, versao: pedido.versao, direto: true })
      return `Pedido ${pedido.numero} cancelado.`
    })
  }

  return (
    <>
      <div className="acoes">
        <Botao variante="perigo" disabled={ocupado} onClick={() => setAberto(true)}>Cancelar o pedido</Botao>
      </div>
      <DialogoConfirmacao aberto={aberto} titulo={`Cancelar o pedido ${pedido.numero}?`} confirmar="Confirmar cancelamento" cancelar="Voltar" aoConfirmar={confirmar} aoFechar={() => setAberto(false)}>
        <p>As cobranças em aberto são canceladas e o pedido não volta. O que já foi pago precisa ser devolvido.</p>
        <div className="campo">
          <label htmlFor="motivo">Motivo do cancelamento</label>
          <textarea id="motivo" rows={3} maxLength={1000} aria-invalid={falta} value={motivo} onChange={(e) => { setMotivo(e.target.value); setFalta(false) }} />
        </div>
        {falta && <p role="alert" className="caixa-erro">Informe o motivo.</p>}
      </DialogoConfirmacao>
    </>
  )
}
