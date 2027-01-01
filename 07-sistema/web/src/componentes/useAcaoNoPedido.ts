import { useRef, useState } from 'react'
import { ErroDaApi } from '../api/cliente'
import { useSessao } from '../sessao'

export type Recado = { tipo: 'ok' | 'erro'; texto: string }

/**
 * Ação da equipe num pedido. No 409 nada é repetido sozinho: avisa e relê o pedido, para a pessoa decidir sobre a versão nova.
 */
export function useAcaoNoPedido(mudou: (recado: Recado) => void) {
  const { token } = useSessao()
  const emAndamento = useRef(false)
  const [ocupado, setOcupado] = useState(false)
  const [falhas, setFalhas] = useState<string[]>([])

  async function agir(acao: (token: string) => Promise<string>) {
    if (emAndamento.current) return
    emAndamento.current = true
    setOcupado(true)
    setFalhas([])
    try {
      mudou({ tipo: 'ok', texto: await acao(await token()) })
    } catch (erro) {
      if (!(erro instanceof ErroDaApi)) setFalhas(['Algo deu errado. Tente de novo.'])
      else if (erro.status === 409) mudou({ tipo: 'erro', texto: `${erro.message} Nada foi feito. Confira o pedido como está agora antes de decidir.` })
      else {
        const porCampo = Object.values(erro.erros).flat()
        setFalhas(porCampo.length > 0 ? porCampo : [erro.message])
      }
    } finally {
      emAndamento.current = false
      setOcupado(false)
    }
  }

  return { ocupado, falhas, setFalhas, agir }
}
