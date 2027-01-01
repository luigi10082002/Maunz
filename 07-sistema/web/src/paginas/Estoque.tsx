import { useEffect, useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { Link, useParams, useSearchParams } from 'react-router'
import { buscarTodos, chamar, ErroDaApi, type Movimento, type Pagina, type Saldo } from '../api/cliente'
import { Aviso } from '../componentes/Aviso'
import { Botao } from '../componentes/Botao'
import { Campo } from '../componentes/Campo'
import { Espera } from '../componentes/Consulta'
import { Dialogo } from '../componentes/Dialogo'
import { Gerais } from '../componentes/Gerais'
import type { Recado } from '../componentes/useAcaoNoPedido'
import { useConsulta } from '../componentes/useConsulta'
import { useEnvio } from '../componentes/useEnvio'
import { avisoDeNumero, emReais, lerNumero, quantidade } from '../numeros'
import { useSessao } from '../sessao'

const TAMANHO = 50
const TIPOS: Record<string, string> = {
  entrada_compra: 'Entrada de compra', saida_manual: 'Saída', perda: 'Perda', sobra: 'Sobra', ajuste: 'Ajuste de contagem',
  estorno: 'Estorno', saida_producao: 'Saída para produção',
}
const ESTORNAVEIS = ['saida_manual', 'perda', 'sobra', 'ajuste']

/** "perda de 5": o sinal já está dito no tipo. */
const nomeDoLancamento = (m: Movimento) => `${TIPOS[m.tipo].toLowerCase()} de ${quantidade(Math.abs(Number(m.quantidade)))}`

function useTitulo(titulo: string) {
  useEffect(() => {
    document.title = `${titulo} - Maunz`
  }, [titulo])
}

export function ListaEstoque() {
  useTitulo('Estoque')
  const [params, setParams] = useSearchParams()
  // A caixa tem estado próprio: o endereço muda em transição e, sem isso, o clique voltava atrás.
  const [baixo, setBaixo] = useState(params.get('baixo') === 'true')
  const [busca, setBusca] = useState('')
  // Os filtros valem sobre a lista já carregada: marcar não busca de novo nem esvazia a tela.
  const { dados, erro, repetir } = useConsulta('estoque', (t, sinal) => buscarTodos<Saldo>(t, '/api/v1/estoque', sinal))
  const linhas = dados?.filter((s) => (!baixo || s.baixo) && s.nome.toLocaleLowerCase('pt-BR').includes(busca.trim().toLocaleLowerCase('pt-BR')))

  return (
    <>
      <h1>Estoque</h1>
      <div className="acoes">
        <Botao para="/estoque/contagem">Contar o estoque</Botao>
      </div>
      <div className="filtros">
        <div className="campo">
          <label htmlFor="filtro-busca">Buscar insumo</label>
          <input id="filtro-busca" type="search" value={busca} onChange={(e) => setBusca(e.target.value)} />
        </div>
      </div>
      <label className="link-alvo">
        <input type="checkbox" checked={baixo} onChange={(e) => {
          setBaixo(e.target.checked)
          setParams(e.target.checked ? { baixo: 'true' } : {}, { replace: true })
        }} /> Só abaixo do mínimo
      </label>
      {!linhas && <Espera erro={erro} repetir={repetir} />}
      {linhas?.length === 0 && <p>Nenhum insumo com este filtro.</p>}
      {linhas && linhas.length > 0 && (
        <ul className="cartoes" aria-label="Saldos">
          {linhas.map((s) => (
            <li key={s.insumoId}>
              <article className="cartao" aria-label={s.nome}>
                <h2>
                  <Link className="link-alvo" to={`/estoque/${s.insumoId}`}>{s.nome}</Link>
                </h2>
                {s.baixo && <p className="selo">Abaixo do mínimo</p>}
                {s.excluido && <p className="dica">Insumo excluído, ainda com saldo.</p>}
                <p><strong>Saldo: {quantidade(s.saldo)} {s.unidade}</strong></p>
                <p>Mínimo: {quantidade(s.estoqueMinimo)} {s.unidade}</p>
              </article>
            </li>
          ))}
        </ul>
      )}
    </>
  )
}

export function ExtratoDoInsumo() {
  const { id = '' } = useParams()
  const caminho = (pagina: number) => `/api/v1/estoque/${id}/movimentos?pagina=${pagina}&tamanho=${TAMANHO}`
  const { dados, erro, repetir } = useConsulta(`extrato ${id}`, async (t, sinal) => ({
    // Não há rota de um saldo só; o excluído que zerou some da lista.
    saldo: (await buscarTodos<Saldo>(t, '/api/v1/estoque', sinal)).find((s) => s.insumoId === id),
    primeira: await chamar<Pagina<Movimento>>(t, 'GET', caminho(1), undefined, sinal),
  }))
  const [mais, setMais] = useState<Movimento[]>([])
  const [recado, setRecado] = useState<Recado | null>(null)
  const [lancando, setLancando] = useState(false)
  const [estornando, setEstornando] = useState<Movimento | null>(null)
  const { token } = useSessao()
  const titulo = dados?.saldo?.nome ?? 'Insumo'
  useTitulo(titulo)
  const movimentos = dados ? [...dados.primeira.itens, ...mais] : []
  const estornados = new Set(movimentos.map((m) => m.estornaId))

  /** Depois de gravar, ou de um 409, vale o que o servidor tem agora. */
  function reler(novo: Recado) {
    setLancando(false)
    setEstornando(null)
    setRecado(novo)
    setMais([])
    repetir()
  }
  const conflito = (motivo: string) => reler({ tipo: 'erro', texto: `${motivo} Confira como está agora antes de tentar de novo.` })

  async function carregarMais() {
    try {
      const pagina = await chamar<Pagina<Movimento>>(await token(), 'GET', caminho(Math.floor(movimentos.length / TAMANHO) + 1))
      setMais((antes) => [...antes, ...pagina.itens.filter((m) => !antes.some((a) => a.id === m.id))])
    } catch (e) {
      setRecado({ tipo: 'erro', texto: e instanceof ErroDaApi ? e.message : 'Algo deu errado. Tente de novo.' })
    }
  }

  return (
    <>
      <Link className="voltar" to="/estoque">Voltar para o estoque</Link>
      <h1>{titulo}</h1>
      {recado && <Aviso tipo={recado.tipo}>{recado.texto}</Aviso>}
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {dados && (
        <>
          {dados.saldo && (
            <>
              <p><strong>Saldo: {quantidade(dados.saldo.saldo)} {dados.saldo.unidade}</strong></p>
              <p>Mínimo: {quantidade(dados.saldo.estoqueMinimo)} {dados.saldo.unidade}</p>
              {dados.saldo.baixo && <p className="selo">Abaixo do mínimo</p>}
            </>
          )}
          {lancando ? (
            <Lancamento insumoId={id} unidade={dados.saldo?.unidade} feito={(texto) => reler({ tipo: 'ok', texto })} conflito={conflito} fechar={() => setLancando(false)} />
          ) : (
            <div className="acoes">
              <Botao onClick={() => { setRecado(null); setLancando(true) }}>Lançar saída, perda ou sobra</Botao>
            </div>
          )}
          <h2>Extrato</h2>
          {movimentos.length === 0 && <p>Nenhum movimento.</p>}
          <ul className="cartoes" aria-label="Movimentos">
            {movimentos.map((m) => (
              <li key={m.id} className="cartao">
                <p>
                  <strong>{TIPOS[m.tipo] ?? m.tipo}: {Number(m.quantidade) > 0 && '+'}{quantidade(m.quantidade)} {dados.saldo?.unidade}</strong>
                </p>
                <p>{new Date(m.criadoEm).toLocaleString('pt-BR')}{m.criadoPor && `, ${m.criadoPor}`}</p>
                {m.compraId && <p><Link className="link-alvo" to={`/compras/${m.compraId}`}>Compra {m.compraNumero}</Link></p>}
                {m.observacao && <p>Motivo: {m.observacao}</p>}
                <p className="dica">Custo por unidade: {emReais(m.custoUnitario)}</p>
                {estornados.has(m.id) && <p className="erro">Estornado.</p>}
                {ESTORNAVEIS.includes(m.tipo) && !estornados.has(m.id) && (
                  <Botao
                    variante="secundario" aria-label={`Estornar ${nomeDoLancamento(m)}`}
                    onClick={() => { setRecado(null); setEstornando(m) }}
                  >
                    Estornar
                  </Botao>
                )}
              </li>
            ))}
          </ul>
          {movimentos.length < Number(dados.primeira.total) && <Botao variante="secundario" onClick={carregarMais}>Mostrar mais</Botao>}
        </>
      )}
      {estornando && <Estorno movimento={estornando} feito={() => reler({ tipo: 'ok', texto: 'Lançamento estornado.' })} conflito={conflito} fechar={() => setEstornando(null)} />}
    </>
  )
}

type Retorno = { conflito: (motivo: string) => void; fechar: () => void }

function Lancamento({ insumoId, unidade, feito, conflito, fechar }: Retorno & { insumoId: string; unidade?: string; feito: (texto: string) => void }) {
  const form = useForm({ defaultValues: { tipo: 'saida_manual', quantidade: '', observacao: '' } })
  const { enviando, gerais, salvar } = useEnvio(form)
  // A mesma chave em toda nova tentativa deste formulário: a resposta perdida não grava duas vezes.
  const [chave] = useState(() => crypto.randomUUID())
  const { setFocus } = form
  useEffect(() => setFocus('quantidade'), [setFocus])
  const sobra = useWatch({ control: form.control, name: 'tipo' }) === 'sobra'

  const enviar = salvar(
    (v, falha) => {
      const n = lerNumero(v.quantidade, 3)
      if (n === null) falha('quantidade', 'Informe a quantidade.')
      else if (n === undefined) falha('quantidade', avisoDeNumero(v.quantidade, '2,5'))
      else if (n <= 0) falha('quantidade', 'A quantidade tem de ser maior que zero.')
      if (v.tipo !== 'sobra' && !v.observacao.trim()) falha('observacao', 'Informe o motivo.')
      return { tipo: v.tipo, quantidade: n, observacao: v.observacao.trim() || null }
    },
    async (token, corpo) => {
      try {
        await chamar<Movimento>(token, 'POST', `/api/v1/estoque/${insumoId}/movimentos`, corpo, undefined, chave)
        feito('Lançamento registrado.')
      } catch (erro) {
        if (!(erro instanceof ErroDaApi) || erro.status !== 409) throw erro
        conflito(erro.message)
      }
    },
  )
  const { errors } = form.formState
  return (
    <form onSubmit={enviar} noValidate aria-label="Novo lançamento">
      <Gerais mensagens={gerais} />
      <Campo campo={{ nome: 'tipo', rotulo: 'Tipo', tipo: 'lista', opcoes: ['saida_manual', 'perda', 'sobra'].map((valor) => ({ valor, texto: TIPOS[valor] })) }} registro={form.register('tipo')} erro={errors.tipo} />
      <Campo campo={{ nome: 'quantidade', rotulo: `Quantidade${unidade ? ` (${unidade})` : ''}`, inputMode: 'decimal' }} registro={form.register('quantidade')} erro={errors.quantidade} />
      <Campo campo={{ nome: 'observacao', rotulo: sobra ? 'Motivo (opcional)' : 'Motivo', tipo: 'area', maxLength: 1000 }} registro={form.register('observacao')} erro={errors.observacao} />
      <div className="acoes">
        <Botao variante="secundario" onClick={fechar}>Voltar</Botao>
        <button type="submit" disabled={enviando}>Registrar</button>
      </div>
    </form>
  )
}

function Estorno({ movimento, feito, conflito, fechar }: Retorno & { movimento: Movimento; feito: () => void }) {
  const form = useForm({ defaultValues: { motivo: '' } })
  const { enviando, gerais, salvar } = useEnvio(form)
  const enviar = salvar(
    (v, falha) => {
      if (!v.motivo.trim()) falha('motivo', 'Informe o motivo do estorno.')
      return { motivo: v.motivo.trim() }
    },
    // A rota não aceita chave: estornar de novo dá 409 e a tela relê.
    async (token, corpo) => {
      try {
        await chamar<Movimento>(token, 'POST', `/api/v1/estoque/movimentos/${movimento.id}/estorno`, corpo)
        feito()
      } catch (erro) {
        if (!(erro instanceof ErroDaApi) || erro.status !== 409) throw erro
        conflito(erro.message)
      }
    },
  )
  return (
    <Dialogo aberto titulo={`Estornar ${nomeDoLancamento(movimento)}?`} aoFechar={fechar}>
      <form onSubmit={enviar} noValidate>
        <p>Entra um lançamento contrário, e os dois ficam no extrato. Não dá para desfazer o estorno.</p>
        <Gerais mensagens={gerais} />
        <Campo campo={{ nome: 'motivo', rotulo: 'Motivo do estorno', tipo: 'area', maxLength: 1000 }} registro={form.register('motivo')} erro={form.formState.errors.motivo} />
        <div className="acoes">
          <Botao variante="secundario" onClick={fechar}>Voltar</Botao>
          <button type="submit" className="perigo" disabled={enviando}>Estornar</button>
        </div>
      </form>
    </Dialogo>
  )
}
