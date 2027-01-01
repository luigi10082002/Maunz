import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router'
import { chamar, ErroDaApi, type Pedido, type Resumo } from '../api/cliente'
import { Botao } from '../componentes/Botao'
import { Espera } from '../componentes/Consulta'
import { useConsulta } from '../componentes/useConsulta'
import { emReais } from '../numeros'
import { useSessao } from '../sessao'

const CONFERENCIA = 'Conferi nomes, datas, cores e fotos.'

/** O resumo calculado pelo servidor, a conferência e o envio (UC06). Serve ao personalizador e a Meus pedidos. */
export function ResumoEnvio({ id, aoEnviar, aoTotal }: { id: string; aoEnviar: (numero: number) => void; aoTotal?: (total: number) => void }) {
  const { token } = useSessao()
  const { dados, erro, repetir } = useConsulta(`resumo ${id}`, (t, sinal) => chamar<Resumo>(t, 'GET', `/api/v1/pedidos/${id}/resumo`, undefined, sinal))
  const [conferido, setConferido] = useState(false)
  const [falhas, setFalhas] = useState<string[]>([])
  const [enviando, setEnviando] = useState(false)
  /** O total que a pessoa tinha conferido quando o envio foi recusado. */
  const [totalAntes, setTotalAntes] = useState<number | null>(null)
  const emEnvio = useRef(false)
  const total = dados && Number(dados.total)
  // Quem mostra o total fora daqui acompanha o do servidor.
  useEffect(() => {
    if (total !== undefined) aoTotal?.(total)
  }, [total, aoTotal])

  if (!dados) return <Espera erro={erro} repetir={repetir} />
  if (dados.situacao !== 'rascunho') return <p>Este pedido já foi enviado. Acompanhe em <Link to="/meus-pedidos">Meus pedidos</Link>.</p>

  async function enviar(resumo: Resumo) {
    if (!conferido) return setFalhas(['Marque a conferência para enviar.'])
    if (emEnvio.current) return
    emEnvio.current = true
    setEnviando(true)
    setFalhas([])
    try {
      const corpo = { conferencia: true, total: Number(resumo.total), versao: Number(resumo.versao) }
      await chamar<Pedido>(await token(), 'POST', `/api/v1/pedidos/${id}/envio`, corpo)
      aoEnviar(Number(resumo.numero))
    } catch (falha) {
      // 409: o preço ou o pedido mudou desde o resumo. Busca de novo e pede nova conferência.
      if (falha instanceof ErroDaApi && falha.status === 409) {
        setTotalAntes(Number(resumo.total))
        setConferido(false)
        repetir()
      } else if (falha instanceof ErroDaApi) {
        const porCampo = Object.entries(falha.erros).flatMap(([campo, lista]) => {
          const item = /^itens\[(\d+)\]/.exec(campo)
          return lista.map((m) => (item ? `Item ${Number(item[1]) + 1}: ${m}` : m))
        })
        setFalhas(porCampo.length > 0 ? porCampo : [falha.message])
      } else setFalhas(['Algo deu errado. Tente de novo.'])
    } finally {
      emEnvio.current = false
      setEnviando(false)
    }
  }

  return (
    <section aria-labelledby="titulo-resumo" className="resumo-envio">
      <h2 id="titulo-resumo">Resumo do pedido {dados.numero}</h2>
      {totalAntes !== null && (
        <p role="alert" className="caixa-erro">
          {totalAntes === Number(dados.total)
            ? 'O pedido mudou. Confira o resumo de novo.'
            : `O preço mudou de ${emReais(totalAntes)} para ${emReais(dados.total)}. Confira de novo antes de enviar.`}
        </p>
      )}
      <ul className="cartoes" aria-label="Itens do resumo">
        {dados.itens.map((item) => {
          const textos = item.personalizacao.itens?.map((t) => t.conteudo).join(' / ')
          const fundos = item.personalizacao.fundos
          return (
            <li key={item.id} className="cartao">
              <span>
                {item.quantidade} x {item.modelo}: {emReais(Number(item.quantidade) * Number(item.precoUnitario))}
              </span>
              {item.opcoes.length > 0 && <span>Opções: {item.opcoes.map((o) => o.nome).join(', ')}</span>}
              {textos && <span>Textos: {textos}</span>}
              {(fundos?.frente || fundos?.verso) && <span>Com foto de fundo</span>}
              {item.personalizacao.queroAlgoDiferente && <span>Quero algo diferente: {item.personalizacao.queroAlgoDiferente}</span>}
              {item.motivo && <span className="caixa-erro">Não vale mais: {item.motivo}</span>}
            </li>
          )
        })}
      </ul>
      {dados.itens.length === 0 ? (
        <p>Este rascunho não tem itens.</p>
      ) : (
        <>
          <dl className="valores">
            {Number(dados.ajuste) !== 0 && (
              <>
                <dt>Ajuste</dt>
                <dd>{emReais(dados.ajuste)}</dd>
              </>
            )}
            <dt className="total">Total</dt>
            <dd className="total">{emReais(dados.total)}</dd>
            <dt>Sinal ({Number(dados.percentualSinal).toLocaleString('pt-BR')}%)</dt>
            <dd>{emReais(dados.sinal)}</dd>
            <dt>Saldo</dt>
            <dd>{emReais(dados.saldo)}</dd>
          </dl>
          <label className="conferencia">
            <input type="checkbox" checked={conferido} onChange={(e) => { setConferido(e.target.checked); setFalhas([]) }} />
            <span>{dados.textoConfirmacao || CONFERENCIA}</span>
          </label>
          {falhas.length > 0 && (
            <div role="alert" className="caixa-erro">
              {falhas.map((f) => (
                <p key={f}>{f}</p>
              ))}
            </div>
          )}
          <div className="acoes">
            <Botao disabled={enviando} onClick={() => void enviar(dados)}>Enviar pedido</Botao>
          </div>
        </>
      )}
    </section>
  )
}
