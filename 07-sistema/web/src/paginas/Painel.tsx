import { useEffect } from 'react'
import { Link } from 'react-router'
import { chamar, type Painel as DadosDoPainel } from '../api/cliente'
import { Espera } from '../componentes/Consulta'
import { situacoes } from '../componentes/situacoes'
import { useConsulta } from '../componentes/useConsulta'
import { dia, emReais } from '../numeros'
import { mesDe, somarDias } from '../semanas'
import { podeAcessar, useSessao } from '../sessao'

/** Um número do painel; sem "para", quem vê não tem lista para abrir. */
type Numero = { texto: string; para?: string }
type Bloco = { titulo: string; numeros: Numero[] }

const contar = (n: number | string, um: string, varios: string) => `${n} ${Number(n) === 1 ? um : varios}`

/** Os blocos na ordem da tela; o que o servidor manda nulo não entra. */
function blocosDe(p: DadosDoPainel, abrePedidos: boolean): Bloco[] {
  const blocos: Bloco[] = []
  if (p.pedidos)
    blocos.push({
      titulo: 'Pedidos',
      numeros: [
        { texto: contar(p.pedidos.aAvaliar, 'pedido a avaliar', 'pedidos a avaliar'), para: '/pedidos?situacao=enviado' },
        { texto: contar(p.pedidos.solicitacoesAbertas, 'solicitação de alteração aberta', 'solicitações de alteração abertas'), para: '/pedidos?recorte=com_solicitacao' },
        ...p.pedidos.porSituacao
          .filter((s) => Number(s.quantidade) > 0)
          .map((s) => ({ texto: `${situacoes[s.situacao] ?? s.situacao}: ${s.quantidade}`, para: `/pedidos?situacao=${s.situacao}` })),
      ],
    })
  if (p.entregas) {
    const { atrasadas, proximas, dias } = p.entregas
    blocos.push({
      titulo: 'Entregas',
      numeros: [
        { texto: contar(atrasadas, 'entrega atrasada', 'entregas atrasadas'), para: '/producao?atrasadas=true' },
        { texto: `${contar(proximas, 'entrega', 'entregas')} nos próximos ${dias} dias`, para: `/producao?de=${p.hoje}&ate=${somarDias(p.hoje, Number(dias))}` },
      ],
    })
  }
  if (p.aReceber) {
    const r = p.aReceber
    blocos.push({
      titulo: 'A receber',
      numeros: [
        { texto: `${contar(r.quantidade, 'cobrança em aberto', 'cobranças em aberto')}: ${emReais(r.valor)}`, para: '/cobrancas' },
        { texto: `${contar(r.vencidas, 'cobrança vencida', 'cobranças vencidas')}: ${emReais(r.valorVencido)}`, para: '/cobrancas?situacao=vencida' },
      ],
    })
  }
  if (p.aPagar) {
    const a = p.aPagar
    blocos.push({
      titulo: 'A pagar',
      numeros: [
        { texto: `${contar(a.quantidade, 'conta em aberto', 'contas em aberto')}: ${emReais(a.valor)}`, para: '/contas-pagar' },
        { texto: `${contar(a.vencidas, 'conta vencida', 'contas vencidas')}: ${emReais(a.valorVencido)}`, para: '/contas-pagar?situacao=vencida' },
      ],
    })
  }
  if (p.estoqueBaixo != null)
    blocos.push({
      titulo: 'Estoque',
      numeros: [{ texto: contar(p.estoqueBaixo, 'insumo abaixo do mínimo', 'insumos abaixo do mínimo'), para: '/estoque?baixo=true' }],
    })
  if (p.vendas) {
    const v = p.vendas
    const { de, ate } = mesDe(v.mes)
    blocos.push({
      titulo: `Vendas de ${dia(v.mes.slice(0, 7))}`,
      numeros: [
        { texto: `${contar(v.quantidade, 'venda', 'vendas')}: ${emReais(v.total)}`, para: abrePedidos ? '/pedidos?recorte=vendidos_no_mes' : undefined },
        { texto: `${contar(v.entregues, 'pedido entregue', 'pedidos entregues')}: ${emReais(v.totalEntregue)}`, para: abrePedidos ? '/pedidos?recorte=entregues_no_mes' : undefined },
        { texto: 'Relatório de vendas do mês', para: `/relatorios?relatorio=vendas&de=${de}&ate=${ate}` },
      ],
    })
  }
  return blocos
}

const semPendencia = (p: DadosDoPainel) =>
  [p.pedidos?.aAvaliar, p.pedidos?.solicitacoesAbertas, p.entregas?.atrasadas, p.entregas?.proximas, p.aReceber?.quantidade, p.aPagar?.quantidade, p.estoqueBaixo]
    .every((n) => !Number(n ?? 0))

export function Painel() {
  useEffect(() => {
    document.title = 'Painel - Maunz'
  }, [])
  const { eu } = useSessao()
  const { dados, erro, repetir } = useConsulta('painel', (t, sinal) => chamar<DadosDoPainel>(t, 'GET', '/api/v1/painel', undefined, sinal))

  return (
    <>
      <h1>Painel</h1>
      <p>
        Olá, <strong>{eu.nome}</strong>
      </p>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {dados && (
        <>
          {semPendencia(dados) && <p className="vazio">Nenhuma pendência agora.</p>}
          <div className="painel">
            {blocosDe(dados, podeAcessar(eu.papeis, 'pedidos')).map((b) => (
              <article key={b.titulo} className="cartao" aria-label={b.titulo}>
                <h2>{b.titulo}</h2>
                <ul>
                  {b.numeros.map((n) => (
                    <li key={n.texto}>{n.para ? <Link className="link-alvo" to={n.para}>{n.texto}</Link> : n.texto}</li>
                  ))}
                </ul>
              </article>
            ))}
          </div>
        </>
      )}
      <p><Link className="link-alvo" to="/privacidade">Privacidade</Link></p>
    </>
  )
}
