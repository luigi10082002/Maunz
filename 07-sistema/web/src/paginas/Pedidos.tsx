import { useEffect, useRef, useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { buscarTodos, chamar, ErroDaApi, type Cliente, type ItemEntrada, type Pedido, type PedidoResumo } from '../api/cliente'
import { Campo } from '../componentes/Campo'
import { Espera } from '../componentes/Consulta'
import { Dialogo } from '../componentes/Dialogo'
import { Gerais } from '../componentes/Gerais'
import { ListaCadastro, type Coluna } from '../componentes/ListaCadastro'
import { useConsulta } from '../componentes/useConsulta'
import { useEnvio } from '../componentes/useEnvio'
import { emReais } from '../numeros'
import { useSessao } from '../sessao'
import { paraEntrada } from './itens'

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
  // O personalizador volta para cá com o aviso e o item em que o foco deve cair.
  const vinda = location.state as { aviso?: string; foco?: number } | null
  const chegada = vinda?.aviso
  const [aviso, setAviso] = useState(chegada)
  const [falhas, setFalhas] = useState<string[]>([])
  const [ocupado, setOcupado] = useState(false)
  const [confirmando, setConfirmando] = useState(false)
  const editavel = pedido.situacao === 'rascunho'
  // Para onde o foco vai depois de mexer nos itens: a posição do item, ou o título da lista.
  const foco = useRef<number | 'titulo' | null>(vinda?.foco ?? null)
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
              {editavel && (
                <div className="acoes">
                  {item.modeloDisponivel && (
                    <Link className={item.motivo ? 'botao' : 'botao secundario'} to={`/pedidos/${pedido.id}/itens/${item.id}`} aria-label={`${item.motivo ? 'Trocar opções do' : 'Personalizar'} item ${i + 1}`}>
                      {item.motivo ? 'Trocar opções' : 'Personalizar'}
                    </Link>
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
          <div className="acoes">
            <Link className="botao" to={`/pedidos/${pedido.id}/itens/novo`}>Adicionar item</Link>
          </div>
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
