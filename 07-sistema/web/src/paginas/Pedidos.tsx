import { useEffect, useRef, useState } from 'react'
import { useForm, useWatch, type UseFormReturn } from 'react-hook-form'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { buscarTodos, chamar, ErroDaApi, type Cliente, type ItemEntrada, type Modelo, type ModeloResumo, type Pedido, type PedidoResumo } from '../api/cliente'
import { Campo } from '../componentes/Campo'
import { Espera } from '../componentes/Consulta'
import { Dialogo } from '../componentes/Dialogo'
import { Gerais } from '../componentes/Gerais'
import { ListaCadastro, type Coluna } from '../componentes/ListaCadastro'
import { useConsulta } from '../componentes/useConsulta'
import { useEnvio } from '../componentes/useEnvio'
import { emReais, lerNumero } from '../numeros'
import { useSessao } from '../sessao'

const situacoes: Record<string, string> = {
  rascunho: 'Rascunho',
  enviado: 'Enviado',
  aguardando_sinal: 'Aguardando sinal',
  sinal_pago: 'Sinal pago',
  em_producao: 'Em produção',
  pronto: 'Pronto',
  entregue: 'Entregue',
  cancelado: 'Cancelado',
}

const colunas: Coluna<PedidoResumo>[] = [
  { titulo: 'Número', valor: (p) => `Pedido ${p.numero}` },
  { titulo: 'Cliente', valor: (p) => p.cliente },
  { titulo: 'Situação', valor: (p) => situacoes[p.situacao] ?? p.situacao },
  { titulo: 'Total', valor: (p) => emReais(p.total) },
  { titulo: 'Data', valor: (p) => new Date(p.criadoEm).toLocaleDateString('pt-BR') },
]

function useTitulo(titulo: string) {
  useEffect(() => {
    document.title = `${titulo} - Maunz`
  }, [titulo])
}

export function ListaPedidos() {
  useTitulo('Pedidos')
  return (
    <ListaCadastro<PedidoResumo>
      titulo="Pedidos"
      recurso="/api/v1/pedidos"
      rotaBase="/pedidos"
      colunas={colunas}
      textoNovo="Novo pedido"
      textoVazio="Nenhum pedido lançado"
      rotuloBusca="Buscar por número ou cliente"
    />
  )
}

export function NovoPedido() {
  useTitulo('Novo pedido')
  const { dados, erro, repetir } = useConsulta('clientes', (t, sinal) => buscarTodos<Cliente>(t, '/api/v1/clientes', sinal))
  return (
    <>
      <Link className="voltar" to="/pedidos">Voltar para os pedidos</Link>
      <h1>Novo pedido</h1>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {dados?.length === 0 && (
        <p>
          Nenhum cliente cadastrado. <Link to="/clientes/novo">Cadastrar cliente</Link>
        </p>
      )}
      {dados && dados.length > 0 && <FormularioNovo clientes={dados} />}
    </>
  )
}

function FormularioNovo({ clientes }: { clientes: Cliente[] }) {
  const navegar = useNavigate()
  const form = useForm({ defaultValues: { clienteId: '', canal: 'balcao' } })
  const { enviando, gerais, salvar } = useEnvio(form)
  const enviar = salvar(
    (v, falha) => {
      if (!v.clienteId) falha('clienteId', 'Escolha o cliente.')
      return v
    },
    async (token, corpo) => {
      const pedido = await chamar<Pedido>(token, 'POST', '/api/v1/pedidos', corpo)
      void navegar(`/pedidos/${pedido.id}`, { state: { aviso: 'Rascunho criado.' } })
    },
  )
  const erros = form.formState.errors
  return (
    <form onSubmit={(e) => void enviar(e)} noValidate>
      <Gerais mensagens={gerais} />
      <Campo
        campo={{ nome: 'clienteId', rotulo: 'Cliente', tipo: 'lista', obrigatorio: true, opcoes: [{ valor: '', texto: 'Escolha o cliente' }, ...clientes.map((c) => ({ valor: c.id, texto: [c.nome, c.telefone ?? c.email].filter(Boolean).join(' - ') }))] }}
        registro={form.register('clienteId')}
        erro={erros.clienteId}
      />
      <Campo
        campo={{ nome: 'canal', rotulo: 'Por onde o pedido chegou', tipo: 'lista', opcoes: [{ valor: 'balcao', texto: 'Balcão' }, { valor: 'whatsapp', texto: 'WhatsApp' }] }}
        registro={form.register('canal')}
      />
      <div className="acoes">
        <button type="submit" disabled={enviando}>Criar rascunho</button>
      </div>
    </form>
  )
}

export function TelaPedido() {
  const { id } = useParams()
  const { dados, erro, repetir } = useConsulta(`pedido ${id}`, (t, sinal) => chamar<Pedido>(t, 'GET', `/api/v1/pedidos/${id}`, undefined, sinal))
  return (
    <>
      <Link className="voltar" to="/pedidos">Voltar para os pedidos</Link>
      {dados ? <Rascunho key={dados.id} inicial={dados} recarregar={repetir} /> : <Espera erro={erro} repetir={repetir} />}
    </>
  )
}

type Item = Pedido['itens'][number]

/** O item como o servidor o recebe de volta; o preço ele calcula de novo. */
const paraEntrada = (i: Item): ItemEntrada => ({
  id: i.id,
  modeloId: i.modeloId,
  quantidade: i.quantidade,
  opcoes: i.opcoes.filter((o) => !o.fixa).map((o) => o.opcaoId),
  personalizacao: i.personalizacao,
})

const gravarItens = (token: string, pedido: Pedido, itens: ItemEntrada[]) =>
  chamar<Pedido>(token, 'PUT', `/api/v1/pedidos/${pedido.id}/itens`, { versao: pedido.versao, itens })

const mensagens = (erro: unknown) => {
  if (!(erro instanceof ErroDaApi)) return ['Algo deu errado. Tente de novo.']
  const porCampo = Object.entries(erro.erros).flatMap(([campo, lista]) => {
    const item = /^itens\[(\d+)\]/.exec(campo)
    return lista.map((m) => (item ? `Item ${Number(item[1]) + 1}: ${m}` : m))
  })
  return porCampo.length > 0 ? porCampo : [erro.message]
}

function Rascunho({ inicial, recarregar }: { inicial: Pedido; recarregar: () => void }) {
  const { token } = useSessao()
  const navegar = useNavigate()
  const [pedido, setPedido] = useState(inicial)
  const location = useLocation()
  const chegada = (location.state as { aviso?: string } | null)?.aviso
  const [aviso, setAviso] = useState(chegada)
  const [falhas, setFalhas] = useState<string[]>([])
  const [ocupado, setOcupado] = useState(false)
  const [confirmando, setConfirmando] = useState(false)
  const editavel = pedido.situacao === 'rascunho'
  const [trocando, setTrocando] = useState<string | null>(null)
  // Para onde o foco vai depois de mexer nos itens: a posição do item, ou o título da lista.
  const foco = useRef<number | 'titulo' | null>(null)
  const titulo = useRef<HTMLHeadingElement>(null)
  const lista = useRef<HTMLUListElement>(null)
  useTitulo(`Pedido ${pedido.numero}`)

  useEffect(() => {
    if (foco.current === null) return
    const alvo = foco.current === 'titulo' ? titulo.current : (lista.current?.children[foco.current] as HTMLElement | undefined)
    alvo?.focus()
    foco.current = null
  }, [pedido])

  // O aviso de chegada fica no histórico do navegador: sai dele para não voltar ao recarregar.
  useEffect(() => {
    if (chegada) void navegar(location.pathname, { replace: true, state: null })
  }, [chegada, location.pathname, navegar])

  async function agir(acao: (token: string) => Promise<void>) {
    setOcupado(true)
    setFalhas([])
    setAviso(undefined)
    try {
      await acao(await token())
    } catch (erro) {
      setFalhas(mensagens(erro))
    } finally {
      setOcupado(false)
    }
  }

  const remover = (indice: number) =>
    agir(async (t) => {
      const novo = await gravarItens(t, pedido, pedido.itens.filter((_, i) => i !== indice).map(paraEntrada))
      foco.current = 'titulo'
      setPedido(novo)
      setAviso('Item removido.')
    })

  const trocar = (indice: number, opcoes: string[]) =>
    agir(async (t) => {
      const novo = await gravarItens(t, pedido, pedido.itens.map((item, i) => (i === indice ? { ...paraEntrada(item), opcoes } : paraEntrada(item))))
      foco.current = indice
      setPedido(novo)
      setTrocando(null)
      setAviso('Opções trocadas.')
    })

  const apagar = () => {
    setConfirmando(false)
    void agir(async (t) => {
      await chamar(t, 'DELETE', `/api/v1/pedidos/${pedido.id}`)
      void navegar('/pedidos', { state: { aviso: `Pedido ${pedido.numero} apagado.` } })
    })
  }

  return (
    <>
      <h1>Pedido {pedido.numero}</h1>
      <p className="selo">{situacoes[pedido.situacao] ?? pedido.situacao}</p>
      <p>
        Cliente: <strong>{pedido.cliente}</strong>
      </p>
      {aviso && <p role="status" className="aviso-ok">{aviso}</p>}
      {falhas.length > 0 && (
        <div role="alert" className="caixa-erro">
          {falhas.map((m) => (
            <p key={m}>{m}</p>
          ))}
          <button type="button" className="secundario" onClick={recarregar}>Recarregar o pedido</button>
        </div>
      )}

      <h2 ref={titulo} tabIndex={-1}>Itens</h2>
      {pedido.itens.length === 0 ? (
        <p>Nenhum item ainda.</p>
      ) : (
        <ul ref={lista} className="itens-pedido" aria-label="Itens do pedido">
          {pedido.itens.map((item, i) => (
            <li key={item.id} className="bloco" tabIndex={-1}>
              <h3>
                {i + 1}. {item.modelo}
              </h3>
              {item.motivo ? (
                <div role="status" className="caixa-erro">
                  <p>
                    <strong>{item.modelo}</strong> não vale mais: {item.motivo} Não entra no total. {item.modeloDisponivel ? 'Troque as opções ou remova o item.' : 'Remova o item.'}
                  </p>
                  <p>Quantidade: {item.quantidade}</p>
                </div>
              ) : (
                <p>
                  {item.quantidade} x {emReais(item.precoUnitario)} = <strong>{emReais(Number(item.quantidade) * Number(item.precoUnitario))}</strong>
                </p>
              )}
              {item.opcoes.length > 0 && <p>Opções: {item.opcoes.map((o) => o.nome).join(', ')}</p>}
              {item.personalizacao.queroAlgoDiferente && <p>Quero algo diferente: {item.personalizacao.queroAlgoDiferente}</p>}
              {editavel && trocando === item.id && <TrocaDeOpcoes item={item} ocupado={ocupado} aoSalvar={(opcoes) => void trocar(i, opcoes)} />}
              {editavel && (
                <div className="acoes">
                  {item.motivo && item.modeloDisponivel && trocando !== item.id && (
                    <button type="button" aria-label={`Trocar opções do item ${i + 1}`} disabled={ocupado} onClick={() => setTrocando(item.id)}>
                      Trocar opções
                    </button>
                  )}
                  <button type="button" className="secundario" aria-label={`Remover item ${i + 1}`} disabled={ocupado} onClick={() => void remover(i)}>
                    Remover item
                  </button>
                </div>
              )}
            </li>
          ))}
        </ul>
      )}
      <p className="total">Total: {emReais(pedido.total)}</p>

      {editavel && (
        <>
          <NovoItem
            pedido={pedido}
            aoGravar={(novo) => {
              foco.current = novo.itens.length - 1
              setPedido(novo)
              setFalhas([])
              setAviso('Item adicionado.')
            }}
            recarregar={recarregar}
          />
          <div className="acoes">
            <button type="button" className="perigo" disabled={ocupado} onClick={() => setConfirmando(true)}>Apagar rascunho</button>
          </div>
        </>
      )}

      <Dialogo aberto={confirmando} titulo={`Apagar o pedido ${pedido.numero}?`} aoFechar={() => setConfirmando(false)}>
        <p>O rascunho e os itens dele serão apagados. Não dá para desfazer.</p>
        <div className="acoes">
          <button type="button" className="secundario" autoFocus onClick={() => setConfirmando(false)}>Cancelar</button>
          <button type="button" className="perigo" onClick={apagar}>Apagar</button>
        </div>
      </Dialogo>
    </>
  )
}

type ValoresDasOpcoes = { opcoes: Record<string, string> }
type ValoresDoItem = ValoresDasOpcoes & { modeloId: string; quantidade: string; diferente: string }

const escolhidas = (v: ValoresDasOpcoes) => Object.values(v.opcoes ?? {}).filter(Boolean)

/** Novas opções para um item que deixou de valer, partindo do que ele já tinha. */
function TrocaDeOpcoes({ item, ocupado, aoSalvar }: { item: Item; ocupado: boolean; aoSalvar: (opcoes: string[]) => void }) {
  const modelo = useConsulta(`troca ${item.modeloId}`, (t, sinal) => chamar<Modelo>(t, 'GET', `/api/v1/modelos/${item.modeloId}`, undefined, sinal))
  const form = useForm<ValoresDasOpcoes>()
  if (!modelo.dados) return <Espera erro={modelo.erro} repetir={modelo.repetir} />
  return (
    <form onSubmit={(e) => void form.handleSubmit((v) => aoSalvar(escolhidas(v)))(e)} noValidate>
      <Escolhas modelo={modelo.dados} form={form} prefixo={item.id} antes={item.opcoes} />
      <button type="submit" disabled={ocupado}>Salvar opções</button>
    </form>
  )
}

function NovoItem({ pedido, aoGravar, recarregar }: { pedido: Pedido; aoGravar: (p: Pedido) => void; recarregar: () => void }) {
  const modelos = useConsulta('modelos publicados', async (t, sinal) => (await buscarTodos<ModeloResumo>(t, '/api/v1/modelos', sinal)).filter((m) => m.publicado))
  // shouldUnregister: trocar de modelo descarta as escolhas do anterior.
  const form = useForm<ValoresDoItem>({ defaultValues: { modeloId: '', quantidade: '1', diferente: '' }, shouldUnregister: true })
  const modeloId = useWatch({ control: form.control, name: 'modeloId' })
  const modelo = useConsulta(`modelo ${modeloId}`, (t, sinal) =>
    modeloId ? chamar<Modelo>(t, 'GET', `/api/v1/modelos/${modeloId}`, undefined, sinal) : Promise.resolve(null),
  )
  const { enviando, gerais, conflito, setConflito, salvar } = useEnvio(form)

  const enviar = salvar(
    (v, falha) => {
      if (!v.modeloId) falha('modeloId', 'Escolha o modelo.')
      const quantidade = lerNumero(v.quantidade, 0)
      if (!quantidade || quantidade < 1 || quantidade > 9999) falha('quantidade', 'Use um número de 1 a 9999.')
      const item: ItemEntrada = {
        modeloId: v.modeloId,
        quantidade: quantidade ?? 0,
        opcoes: escolhidas(v),
        personalizacao: { queroAlgoDiferente: v.diferente.trim() || null },
      }
      return item
    },
    async (token, item) => {
      aoGravar(await gravarItens(token, pedido, [...pedido.itens.map(paraEntrada), item]))
      form.reset()
    },
  )
  const erros = form.formState.errors

  return (
    <form onSubmit={(e) => void enviar(e)} noValidate className="secao" aria-labelledby="titulo-item">
      <h2 id="titulo-item">Adicionar item</h2>
      {conflito && (
        <div role="alert" className="caixa-erro">
          <p>Este pedido mudou desde que você o abriu.</p>
          <button type="button" onClick={() => { setConflito(false); recarregar() }}>Recarregar o pedido</button>
        </div>
      )}
      <Gerais mensagens={gerais} />
      {!modelos.dados && <Espera erro={modelos.erro} repetir={modelos.repetir} />}
      {modelos.dados?.length === 0 && <p>Nenhum modelo publicado. Publique um em <Link to="/modelos">Modelos</Link>.</p>}
      {modelos.dados && modelos.dados.length > 0 && (
        <Campo
          campo={{ nome: 'modeloId', rotulo: 'Modelo', tipo: 'lista', obrigatorio: true, opcoes: [{ valor: '', texto: 'Escolha o modelo' }, ...modelos.dados.map((m) => ({ valor: m.id, texto: `${m.nome} - ${emReais(m.precoBase)}` }))] }}
          registro={form.register('modeloId')}
          erro={erros.modeloId}
        />
      )}
      <Campo campo={{ nome: 'quantidade', rotulo: 'Quantidade', obrigatorio: true, inputMode: 'numeric', maxLength: 4 }} registro={form.register('quantidade')} erro={erros.quantidade} />
      {modeloId && !modelo.dados && <Espera erro={modelo.erro} repetir={modelo.repetir} />}
      {modelo.dados && <Escolhas key={modelo.dados.id} modelo={modelo.dados} form={form} prefixo="novo" />}
      <Campo campo={{ nome: 'diferente', rotulo: 'Quero algo diferente', tipo: 'area', maxLength: 1000, dica: 'O que a pessoa pediu e não está nas opções.' }} registro={form.register('diferente')} />
      {/* Lugar do personalizador 3D (P3, #19). */}
      <div className="reservado">O personalizador 3D chega na próxima etapa.</div>
      <div className="acoes">
        <button type="submit" disabled={enviando || (modeloId !== '' && !modelo.dados)}>Adicionar item</button>
      </div>
    </form>
  )
}

type PropsDasEscolhas<V extends ValoresDasOpcoes> = { modelo: Modelo; form: UseFormReturn<V>; prefixo: string; antes?: Item['opcoes'] }

/** Uma lista por parte que o cliente pode escolher; a parte fixa o servidor preenche sozinho. */
function Escolhas<V extends ValoresDasOpcoes>({ modelo, form, prefixo, antes }: PropsDasEscolhas<V>) {
  const registrar = (form as unknown as UseFormReturn<ValoresDasOpcoes>).register
  return modelo.partes
    .filter((p) => p.permissao !== 'fixa' && p.opcoes.some((o) => o.ativo))
    .map((parte) => {
      const ativas = parte.opcoes.filter((o) => o.ativo)
      const padrao = ativas.find((o) => o.padrao)?.id ?? ''
      const anterior = antes?.find((o) => o.parteCodigo === parte.codigo)
      // Na troca, parte que ia sem escolha continua sem, a menos que seja obrigatória.
      const inicial = !antes ? padrao : anterior ? (ativas.find((o) => o.id === anterior.opcaoId)?.id ?? padrao) : parte.obrigatoria ? padrao : ''
      const id = `${prefixo}-${parte.id}`
      return (
        <div key={parte.id} className="campo">
          <label htmlFor={id}>{parte.nome}</label>
          <select id={id} defaultValue={inicial} {...registrar(`opcoes.${parte.id}`)}>
            {(!parte.obrigatoria || !padrao) && <option value="">{parte.obrigatoria ? 'Escolha' : 'Nenhuma'}</option>}
            {ativas.map((o) => (
              <option key={o.id} value={o.id}>
                {o.nome}
                {Number(o.acrescimo) !== 0 && ` (${Number(o.acrescimo) > 0 ? '+' : ''}${emReais(o.acrescimo)})`}
              </option>
            ))}
          </select>
        </div>
      )
    })
}
