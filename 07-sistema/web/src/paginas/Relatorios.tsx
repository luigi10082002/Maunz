import { useEffect, useState, type ReactNode } from 'react'
import { useSearchParams } from 'react-router'
import { baixar, chamar, ErroDaApi, type Consumo, type PedidosDoPeriodo, type Vendas } from '../api/cliente'
import { Abas } from '../componentes/Abas'
import { Aviso } from '../componentes/Aviso'
import { Botao } from '../componentes/Botao'
import { Carregando, Falha } from '../componentes/Estados'
import { nomeDaSituacao, situacoes } from '../componentes/situacoes'
import { useConsulta } from '../componentes/useConsulta'
import { dia, emReais, hoje, quantidade } from '../numeros'
import { mesDe } from '../semanas'
import { useSessao } from '../sessao'

// Os mesmos papéis de cada rota do servidor (RN161 a RN166).
const RELATORIOS = [
  { chave: 'vendas', texto: 'Vendas', papeis: ['papeleiro', 'financeiro'] },
  { chave: 'pedidos', texto: 'Pedidos', papeis: ['papeleiro'] },
  { chave: 'consumo', texto: 'Consumo', papeis: ['papeleiro', 'estoque'] },
] as const

type Qual = (typeof RELATORIOS)[number]['chave']

const AGRUPAMENTOS: Record<string, string> = { dia: 'Dia', semana: 'Semana', mes: 'Mês', modelo: 'Modelo' }
const MAXIMO_DE_DIAS = 366

type Erros = { de?: string; ate?: string }

/** As mesmas recusas do servidor, para marcar o campo sem consultar. */
function errosDoPeriodo(de: string, ate: string): Erros | null {
  if (!de || !ate) return { de: de ? undefined : 'Informe a data.', ate: ate ? undefined : 'Informe a data.' }
  if (ate < de) return { ate: 'O fim é antes do começo.' }
  if ((Date.parse(ate) - Date.parse(de)) / 86_400_000 >= MAXIMO_DE_DIAS) return { ate: `O período passa de ${MAXIMO_DE_DIAS} dias.` }
  return null
}

export function Relatorios() {
  useEffect(() => {
    document.title = 'Relatórios - Maunz'
  }, [])
  const { eu } = useSessao()
  const [params, setParams] = useSearchParams()
  const abertos = RELATORIOS.filter((r) => r.papeis.some((p) => eu.papeis.includes(p)))
  const atual = abertos.find((r) => r.chave === params.get('relatorio')) ?? abertos[0]
  const mes = mesDe(hoje())
  // Campo apagado fica vazio e marcado; só sem nada no endereço vale o mês atual.
  const de = params.get('de') ?? mes.de
  const ate = params.get('ate') ?? mes.ate
  const filtro = atual.chave === 'vendas' ? 'agrupar' : atual.chave === 'pedidos' ? 'situacao' : null
  const escolha = (filtro && params.get(filtro)) || ''
  const consulta = new URLSearchParams({ de, ate })
  if (filtro && escolha) consulta.set(filtro, escolha)

  function trocar(nome: string, valor: string) {
    const novos = new URLSearchParams(params)
    novos.set(nome, valor)
    setParams(novos, { replace: true })
  }

  function aba(chave: string) {
    return `?${new URLSearchParams({ relatorio: chave, de, ate })}`
  }

  const invalido = errosDoPeriodo(de, ate)
  const filtros = (erros: Erros) => (
    <div className="filtros">
      <Data nome="de" rotulo="De" valor={de} erro={erros.de} mudar={trocar} />
      <Data nome="ate" rotulo="Até" valor={ate} erro={erros.ate} mudar={trocar} />
      {filtro && (
        <div className="campo">
          <label htmlFor={`filtro-${filtro}`}>{filtro === 'agrupar' ? 'Agrupar por' : 'Situação'}</label>
          <select id={`filtro-${filtro}`} value={escolha} onChange={(e) => trocar(filtro, e.target.value)}>
            {filtro === 'situacao' && <option value="">Todas</option>}
            {Object.entries(filtro === 'agrupar' ? AGRUPAMENTOS : situacoes).map(([valor, texto]) => (
              <option key={valor} value={filtro === 'agrupar' && valor === 'dia' ? '' : valor}>{texto}</option>
            ))}
          </select>
        </div>
      )}
    </div>
  )

  return (
    <>
      <h1>Relatórios</h1>
      {abertos.length > 1 && <Abas rotulo="Relatório" abas={[...abertos]} atual={atual.chave} endereco={aba} />}
      <h2>{atual.texto}</h2>
      {invalido ? filtros(invalido) : <Resultado qual={atual.chave} consulta={consulta.toString()} nome={`${atual.chave}_${de}_${ate}.csv`} filtros={filtros} />}
    </>
  )
}

function Data({ nome, rotulo, valor, erro, mudar }: { nome: string; rotulo: string; valor: string; erro?: string; mudar: (nome: string, valor: string) => void }) {
  const id = `filtro-${nome}`
  return (
    <div className="campo">
      <label htmlFor={id}>{rotulo}</label>
      <input id={id} type="date" value={valor} aria-invalid={erro ? true : undefined} aria-describedby={erro ? `${id}-erro` : undefined} onChange={(e) => mudar(nome, e.target.value)} />
      {erro && <p id={`${id}-erro`} className="erro" role="alert">{erro}</p>}
    </div>
  )
}

type Lido = { qual: 'vendas'; r: Vendas } | { qual: 'pedidos'; r: PedidosDoPeriodo } | { qual: 'consumo'; r: Consumo }

type PropsResultado = { qual: Qual; consulta: string; nome: string; filtros: (erros: Erros) => ReactNode }

function Resultado({ qual, consulta, nome, filtros }: PropsResultado) {
  const caminho = `/api/v1/relatorios/${qual}?${consulta}`
  const { dados, erro, repetir } = useConsulta(caminho, async (t, sinal) => ({ qual, r: await chamar(t, 'GET', caminho, undefined, sinal) }) as Lido)
  const doCampo: Erros = { de: erro?.erros.de?.join(' '), ate: erro?.erros.ate?.join(' ') }
  return (
    <>
      {filtros(doCampo)}
      {!dados && !erro && <Carregando />}
      {erro && !doCampo.de && !doCampo.ate && <Falha mensagem={Object.values(erro.erros).flat().join(' ') || erro.message} repetir={repetir} />}
      {dados && (
        <>
          <BaixarCsv caminho={`${caminho}&formato=csv`} nome={nome} />
          {dados.qual === 'vendas' && <TabelaDeVendas r={dados.r} />}
          {dados.qual === 'pedidos' && <TabelaDePedidos r={dados.r} />}
          {dados.qual === 'consumo' && <TabelaDeConsumo r={dados.r} />}
        </>
      )}
    </>
  )
}

/** O CSV é o do servidor: a mesma consulta da tela, com o token. */
function BaixarCsv({ caminho, nome }: { caminho: string; nome: string }) {
  const { token } = useSessao()
  const [baixando, setBaixando] = useState(false)
  const [falha, setFalha] = useState('')

  async function clicar() {
    setBaixando(true)
    setFalha('')
    try {
      const endereco = URL.createObjectURL(await baixar(await token(), caminho))
      const link = document.createElement('a')
      link.href = endereco
      link.download = nome
      link.click()
      // Revogar na hora cancela o download em alguns navegadores.
      setTimeout(() => URL.revokeObjectURL(endereco), 60_000)
    } catch (erro) {
      setFalha(erro instanceof ErroDaApi ? erro.message : 'Não foi possível baixar. Tente de novo.')
    } finally {
      setBaixando(false)
    }
  }

  return (
    <>
      {falha && <Aviso tipo="erro">{falha}</Aviso>}
      <div className="acoes">
        <Botao variante="secundario" disabled={baixando} onClick={() => void clicar()}>Baixar CSV</Botao>
      </div>
    </>
  )
}

function Totais({ itens }: { itens: [string, string | number][] }) {
  return (
    <dl className="valores" aria-label="Totais">
      {itens.map(([rotulo, valor]) => (
        <div key={rotulo} style={{ display: 'contents' }}>
          <dt>{rotulo}</dt><dd>{valor}</dd>
        </div>
      ))}
    </dl>
  )
}

/** Cada célula leva o nome da coluna, que aparece na tela estreita. */
function Tabela({ rotulo, colunas, linhas }: { rotulo: string; colunas: string[]; linhas: { chave: string; celulas: (string | number)[] }[] }) {
  return (
    <table className="relatorio" aria-label={rotulo}>
      <thead>
        <tr>{colunas.map((c) => <th key={c} scope="col">{c}</th>)}</tr>
      </thead>
      <tbody>
        {linhas.map((l) => (
          <tr key={l.chave}>
            {l.celulas.map((valor, i) => <td key={colunas[i]} data-rotulo={colunas[i]}>{valor}</td>)}
          </tr>
        ))}
      </tbody>
    </table>
  )
}

const opcional = <T,>(valor: T | null, formatar: (v: T) => string) => (valor === null ? '—' : formatar(valor))

function TabelaDeVendas({ r }: { r: Vendas }) {
  const periodo = (data: string) => (r.agrupar === 'mes' ? dia(data.slice(0, 7)) : dia(data))
  return (
    <>
      <Totais itens={[['Pedidos', r.pedidos], ['Peças', r.pecas], ['Total', emReais(r.total)], ['Custo', emReais(r.custo)], ['Margem', emReais(r.margem)]]} />
      {r.linhas.length === 0 ? (
        <p>Nenhuma venda neste período.</p>
      ) : (
        <Tabela
          rotulo="Vendas"
          colunas={[r.agrupar === 'semana' ? 'Semana de' : (AGRUPAMENTOS[r.agrupar] ?? 'Dia'), 'Pedidos', 'Peças', 'Total', 'Custo', 'Margem']}
          linhas={r.linhas.map((l) => ({
            chave: l.periodo ?? l.modeloId ?? 'ajuste',
            celulas: [l.modelo ?? periodo(l.periodo!), l.pedidos, l.pecas, emReais(l.total), emReais(l.custo), emReais(l.margem)],
          }))}
        />
      )}
    </>
  )
}

function TabelaDePedidos({ r }: { r: PedidosDoPeriodo }) {
  return (
    <>
      <Totais
        itens={[
          ['Pedidos', r.quantidade],
          ['Alterações por pedido aceito', opcional(r.mediaDeAlteracoes, quantidade)],
          ['Entregues no prazo', opcional(r.percentualNoPrazo, (p) => `${quantidade(p)}%`)],
        ]}
      />
      {r.linhas.length === 0 ? (
        <p>Nenhum pedido neste período.</p>
      ) : (
        <Tabela
          rotulo="Pedidos"
          colunas={['Pedido', 'Criado em', 'Situação', 'Total', 'Alterações', 'Data prometida', 'Entregue em', 'No prazo']}
          linhas={r.linhas.map((l) => ({
            chave: l.pedidoId,
            celulas: [l.numero, dia(l.criadoEm), nomeDaSituacao(l.situacao), opcional(l.total, emReais), l.alteracoes,
              opcional(l.dataPrometida, dia), opcional(l.entregueEm, dia), opcional(l.noPrazo, (sim) => (sim ? 'Sim' : 'Não'))],
          }))}
        />
      )}
    </>
  )
}

function TabelaDeConsumo({ r }: { r: Consumo }) {
  return (
    <>
      <Totais itens={[['Custo da produção', emReais(r.custoProducao)], ['Custo das perdas', emReais(r.custoPerda)], ['Custo total', emReais(r.custo)]]} />
      {r.linhas.length === 0 ? (
        <p>Nenhum consumo neste período.</p>
      ) : (
        <Tabela
          rotulo="Consumo"
          colunas={['Insumo', 'Unidade', 'Produção', 'Perda', 'Custo da produção', 'Custo da perda', 'Custo']}
          linhas={r.linhas.map((l) => ({
            chave: l.insumoId,
            celulas: [l.insumo, l.unidade, quantidade(l.producao), quantidade(l.perda), emReais(l.custoProducao), emReais(l.custoPerda), emReais(l.custo)],
          }))}
        />
      )}
    </>
  )
}
