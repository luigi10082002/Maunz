import { useEffect, useRef, useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { baixar, buscarTodos, chamar, ErroDaApi, type Pedido, type PedidoNaFila } from '../api/cliente'
import { Aviso } from '../componentes/Aviso'
import { Botao } from '../componentes/Botao'
import { Espera } from '../componentes/Consulta'
import { DialogoConfirmacao } from '../componentes/DialogoConfirmacao'
import { RemarcarEntrega } from '../componentes/RemarcarEntrega'
import { SeloSituacao } from '../componentes/SeloSituacao'
import { useAcaoNoPedido, type Recado } from '../componentes/useAcaoNoPedido'
import { useConsulta } from '../componentes/useConsulta'
import { dia } from '../numeros'
import { useSessao } from '../sessao'

/** O próximo passo de cada situação da fila, com a consequência que a confirmação explica. */
const PASSOS: Record<string, { para: string; botao: string; titulo: (n: number | string) => string; consequencia: string; feito: string }> = {
  sinal_pago: {
    para: 'em_producao',
    botao: 'Iniciar produção',
    titulo: (n) => `Iniciar a produção do pedido ${n}?`,
    consequencia: 'Os insumos do pedido saem do estoque (baixa), e o cliente com conta é avisado. Não dá para desfazer.',
    feito: 'em produção',
  },
  em_producao: {
    para: 'pronto',
    botao: 'Marcar como pronto',
    titulo: (n) => `O pedido ${n} está pronto?`,
    consequencia: 'O cliente com conta é avisado de que pode retirar. Não dá para desfazer.',
    feito: 'pronto',
  },
  pronto: {
    para: 'entregue',
    botao: 'Registrar entrega',
    titulo: (n) => `Registrar a entrega do pedido ${n}?`,
    consequencia: 'Só com o saldo pago. O pedido sai da fila, e começa o prazo para apagar as fotos. Não dá para desfazer.',
    feito: 'entregue',
  },
}

const PRIORIDADES = Array.from({ length: 10 }, (_, i) => i)

type Avisar = (recado: Recado, alertas?: string[]) => void

export function Producao() {
  useEffect(() => {
    document.title = 'Produção - Maunz'
  }, [])
  // A ordem é a do servidor: a tela não reordena.
  const { dados, erro, repetir } = useConsulta('produção', (t, sinal) => buscarTodos<PedidoNaFila>(t, '/api/v1/producao', sinal))
  const [recado, setRecado] = useState<Recado | null>(null)
  const [alertas, setAlertas] = useState<string[]>([])
  // Recorte que vem do painel, sobre a fila já carregada.
  const [params] = useSearchParams()
  const atrasadas = params.get('atrasadas') === 'true'
  const de = params.get('de')
  const ate = params.get('ate')
  const recorte = atrasadas ? 'entregas atrasadas' : de && ate ? `entregas de ${dia(de)} a ${dia(ate)}` : ''
  const fila = dados?.filter((p) =>
    atrasadas ? p.atrasado : !recorte || (!!p.entregaPrevista && p.entregaPrevista >= de! && p.entregaPrevista <= ate!))
  const mudou: Avisar = (novo, novos = []) => {
    setRecado(novo)
    setAlertas(novos)
    repetir()
  }
  return (
    <>
      <h1>Produção</h1>
      <p className="proximo-passo">Faça os pedidos na ordem da fila: prioridade maior primeiro, depois a entrega mais próxima.</p>
      {recado && <Aviso tipo={recado.tipo}>{recado.texto}</Aviso>}
      {alertas.length > 0 && (
        <div role="alert" className="aviso-escolha">
          {alertas.map((a) => (
            <p key={a}>{a}</p>
          ))}
        </div>
      )}
      {recorte && (
        <p>
          Mostrando só {recorte}. <Link className="link-alvo" to="/producao">Ver a fila toda</Link>
        </p>
      )}
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {fila?.length === 0 && <p>{recorte ? 'Nenhum pedido com este filtro.' : 'Nenhum pedido na fila.'}</p>}
      {fila && fila.length > 0 && (
        <ol className="cartoes" aria-label="Fila de produção">
          {fila.map((p) => (
            <li key={p.id}>
              <NaFila pedido={p} mudou={mudou} />
            </li>
          ))}
        </ol>
      )}
    </>
  )
}

function NaFila({ pedido, mudou }: { pedido: PedidoNaFila; mudou: Avisar }) {
  const [confirmando, setConfirmando] = useState(false)
  const [gerando, setGerando] = useState(false)
  const { token } = useSessao()
  const alertas = useRef<string[]>([])
  const { ocupado, falhas, setFalhas, agir } = useAcaoNoPedido((recado) => mudou(recado, alertas.current))
  const passo = PASSOS[pedido.situacao]

  function avancar() {
    setConfirmando(false)
    void agir(async (t) => {
      const novo = await chamar<Pedido>(t, 'POST', `/api/v1/pedidos/${pedido.id}/situacao`, { situacao: passo.para, versao: pedido.versao })
      alertas.current = [...(novo.alertas ?? [])]
      return `Pedido ${pedido.numero} ${passo.feito}.`
    })
  }

  const priorizar = (prioridade: number) =>
    agir(async (t) => {
      await chamar(t, 'PATCH', `/api/v1/pedidos/${pedido.id}/prioridade`, { prioridade, versao: pedido.versao })
      return `Prioridade do pedido ${pedido.numero} mudada.`
    })

  const ficha = async (t: string) => URL.createObjectURL(await baixar(t, `/api/v1/pedidos/${pedido.id}/ficha`, 'POST'))

  const baixarFicha = () =>
    gerar(async (t) => {
      const link = document.createElement('a')
      link.href = await ficha(t)
      link.download = `ficha-pedido-${pedido.numero}.pdf`
      link.click()
      soltar(link.href)
    })

  /** A aba abre ainda no toque, senão o navegador a bloqueia; o PDF é impresso no visualizador dela. */
  function imprimirFicha() {
    const aba = window.open('', '_blank')
    if (!aba) return setFalhas(['O navegador bloqueou a aba. Permita janelas deste site ou baixe a ficha.'])
    aba.opener = null
    void gerar(async (t) => {
      const url = await ficha(t)
      aba.location.href = url
      soltar(url)
    }, () => aba.close())
  }

  // A ficha não muda o pedido: nada a reler nem a avisar.
  async function gerar(acao: (token: string) => Promise<void>, falhou?: () => void) {
    setGerando(true)
    setFalhas([])
    try {
      await acao(await token())
    } catch (erro) {
      falhou?.()
      setFalhas([erro instanceof ErroDaApi ? erro.message : 'Algo deu errado. Tente de novo.'])
    } finally {
      setGerando(false)
    }
  }

  return (
    <article className="cartao" aria-label={`Pedido ${pedido.numero}`}>
      <h2><Link className="link-alvo" to={`/pedidos/${pedido.id}`}>Pedido {pedido.numero}</Link></h2>
      <SeloSituacao situacao={pedido.situacao} />
      <p>Cliente: {pedido.cliente}</p>
      <p>Entrega prevista: {pedido.entregaPrevista ? dia(pedido.entregaPrevista) : 'sem data'}</p>
      {pedido.atrasado && <p className="erro">Entrega atrasada.</p>}
      <div className="campo">
        <label htmlFor={`prioridade-${pedido.id}`}>Prioridade (9 é a mais urgente)</label>
        <select id={`prioridade-${pedido.id}`} value={Number(pedido.prioridade)} disabled={ocupado} onChange={(e) => void priorizar(Number(e.target.value))}>
          {PRIORIDADES.map((n) => (
            <option key={n} value={n}>{n === 0 ? '0 (normal)' : n}</option>
          ))}
        </select>
      </div>
      {falhas.length > 0 && (
        <div role="alert" className="caixa-erro">
          {falhas.map((f) => (
            <p key={f}>{f}</p>
          ))}
        </div>
      )}
      <div className="acoes">
        {passo && <Botao disabled={ocupado} onClick={() => setConfirmando(true)}>{passo.botao}</Botao>}
        <Botao variante="secundario" disabled={gerando} onClick={() => void baixarFicha()}>Baixar ficha</Botao>
        <Botao variante="secundario" disabled={gerando} onClick={imprimirFicha}>Imprimir ficha</Botao>
        <RemarcarEntrega pedido={pedido} mudou={mudou} />
      </div>
      {passo && (
        <DialogoConfirmacao aberto={confirmando} titulo={passo.titulo(pedido.numero)} confirmar={passo.botao} cancelar="Voltar" aoConfirmar={avancar} aoFechar={() => setConfirmando(false)}>
          <p>{passo.consequencia}</p>
        </DialogoConfirmacao>
      )}
    </article>
  )
}

// Tempo para o download começar ou a aba ler o PDF antes de liberar a memória.
const soltar = (url: string) => setTimeout(() => URL.revokeObjectURL(url), 60_000)
