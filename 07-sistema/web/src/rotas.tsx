// Arquivo de rotas, não de componentes: o recarregamento rápido não se aplica.
/* oxlint-disable react/only-export-components */
import { lazy, type ReactNode } from 'react'
import { Link, type RouteObject } from 'react-router'
import { Botao } from './componentes/Botao'
import { Aviso } from './componentes/Aviso'
import { Quadro, QuadroPublico } from './layout/Quadro'
import { ListaClientes, FormularioCliente } from './paginas/Clientes'
import { FormularioFornecedor, ListaFornecedores } from './paginas/Fornecedores'
import { podeAcessar, useSessao, type Area } from './sessao'

// Estas telas só são baixadas quando abertas.
const ListaInsumos = lazy(() => import('./paginas/Insumos').then((m) => ({ default: m.ListaInsumos })))
const FormularioInsumo = lazy(() => import('./paginas/Insumos').then((m) => ({ default: m.FormularioInsumo })))
const ListaModelos = lazy(() => import('./paginas/Modelos').then((m) => ({ default: m.ListaModelos })))
const TelaModelo = lazy(() => import('./paginas/Modelos').then((m) => ({ default: m.TelaModelo })))
const ListaPapeis = lazy(() => import('./paginas/Papeis').then((m) => ({ default: m.ListaPapeis })))
const FormularioPapel = lazy(() => import('./paginas/Papeis').then((m) => ({ default: m.FormularioPapel })))
const ListaPedidos = lazy(() => import('./paginas/Pedidos').then((m) => ({ default: m.ListaPedidos })))
const NovoPedido = lazy(() => import('./paginas/Pedidos').then((m) => ({ default: m.NovoPedido })))
const TelaPedido = lazy(() => import('./paginas/Pedidos').then((m) => ({ default: m.TelaPedido })))
const Producao = lazy(() => import('./paginas/Producao').then((m) => ({ default: m.Producao })))
const ListaCobrancas = lazy(() => import('./paginas/Cobrancas').then((m) => ({ default: m.ListaCobrancas })))
const PagamentosDoPedido = lazy(() => import('./paginas/Cobrancas').then((m) => ({ default: m.PagamentosDoPedido })))
const ContasPagar = lazy(() => import('./paginas/ContasPagar').then((m) => ({ default: m.ContasPagar })))
const CategoriasDeDespesa = lazy(() => import('./paginas/ContasPagar').then((m) => ({ default: m.CategoriasDeDespesa })))
const CaixaDoPeriodo = lazy(() => import('./paginas/Caixa').then((m) => ({ default: m.CaixaDoPeriodo })))
const FluxoPrevisto = lazy(() => import('./paginas/Caixa').then((m) => ({ default: m.FluxoPrevisto })))
const Compras = lazy(() => import('./paginas/Compras').then((m) => ({ default: m.Compras })))
const TelaCompra = lazy(() => import('./paginas/Compras').then((m) => ({ default: m.TelaCompra })))
const FormularioCompra = lazy(() => import('./paginas/FormularioCompra').then((m) => ({ default: m.FormularioCompra })))
const ListaEstoque = lazy(() => import('./paginas/Estoque').then((m) => ({ default: m.ListaEstoque })))
const ExtratoDoInsumo = lazy(() => import('./paginas/Estoque').then((m) => ({ default: m.ExtratoDoInsumo })))
const Contagem = lazy(() => import('./paginas/Contagem').then((m) => ({ default: m.Contagem })))
const Painel = lazy(() => import('./paginas/Painel').then((m) => ({ default: m.Painel })))
const Relatorios = lazy(() => import('./paginas/Relatorios').then((m) => ({ default: m.Relatorios })))
const Personalizador = lazy(() => import('./paginas/Personalizador').then((m) => ({ default: m.Personalizador })))

const Catalogo = lazy(() => import('./paginas/Catalogo').then((m) => ({ default: m.Catalogo })))
const Montagem = lazy(() => import('./paginas/Montagem').then((m) => ({ default: m.Montagem })))

const MeusPedidos = lazy(() => import('./paginas/MeusPedidos').then((m) => ({ default: m.MeusPedidos })))
const MeuPedido = lazy(() => import('./paginas/MeuPedido').then((m) => ({ default: m.MeuPedido })))

const AlterarItem = lazy(() => import('./paginas/AlterarItem').then((m) => ({ default: m.AlterarItem })))

const MinhaConta = lazy(() => import('./paginas/MinhaConta').then((m) => ({ default: m.MinhaConta })))

const Politica = lazy(() => import('./paginas/MinhaConta').then((m) => ({ default: m.Politica })))

const Aparencia = lazy(() => import('./paginas/Aparencia').then((m) => ({ default: m.Aparencia })))

const Configuracoes = lazy(() => import('./paginas/Configuracoes').then((m) => ({ default: m.Configuracoes })))

const PedidosDeDados = lazy(() => import('./paginas/PedidosDeDados').then((m) => ({ default: m.PedidosDeDados })))
const Usuarios = lazy(() => import('./paginas/Usuarios').then((m) => ({ default: m.Usuarios })))
const Auditoria = lazy(() => import('./paginas/Auditoria').then((m) => ({ default: m.Auditoria })))

const abertas: RouteObject[] = [
  { path: 'catalogo', element: <Catalogo /> },
  { path: 'catalogo/:id', element: <Montagem /> },
  { path: 'privacidade', element: <Politica Titulo="h1" /> },
]

const protegida = (area: Area, path: string, tela: ReactNode): RouteObject => ({ path, element: <Protegida area={area}>{tela}</Protegida> })

export const rotas: RouteObject[] = [
  {
    element: <Quadro />,
    children: [
      { index: true, element: <Inicio /> },
      ...abertas,
      protegida('meusPedidos', 'meus-pedidos', <MeusPedidos />),
      protegida('meusPedidos', 'meus-pedidos/:id', <MeuPedido />),
      protegida('meusPedidos', 'meus-pedidos/:id/alterar/:itemId', <AlterarItem />),
      protegida('minhaConta', 'minha-conta', <MinhaConta />),
      protegida('clientes', 'clientes', <ListaClientes />),
      protegida('clientes', 'clientes/novo', <FormularioCliente />),
      protegida('clientes', 'clientes/:id', <FormularioCliente />),
      protegida('fornecedores', 'fornecedores', <ListaFornecedores />),
      protegida('fornecedores', 'fornecedores/novo', <FormularioFornecedor />),
      protegida('fornecedores', 'fornecedores/:id', <FormularioFornecedor />),
      protegida('insumos', 'insumos', <ListaInsumos />),
      protegida('insumos', 'insumos/novo', <FormularioInsumo />),
      protegida('insumos', 'insumos/:id', <FormularioInsumo />),
      protegida('modelos', 'modelos', <ListaModelos />),
      protegida('modelos', 'modelos/novo', <TelaModelo />),
      protegida('modelos', 'modelos/:id', <TelaModelo />),
      protegida('papeis', 'papeis', <ListaPapeis />),
      protegida('papeis', 'papeis/novo', <FormularioPapel />),
      protegida('papeis', 'papeis/:id', <FormularioPapel />),
      protegida('pedidos', 'pedidos', <ListaPedidos />),
      protegida('pedidos', 'pedidos/novo', <NovoPedido />),
      protegida('pedidos', 'pedidos/:id', <TelaPedido />),
      protegida('pedidos', 'pedidos/:id/itens/novo', <Personalizador />),
      protegida('pedidos', 'pedidos/:id/itens/:itemId', <Personalizador />),
      protegida('producao', 'producao', <Producao />),
      protegida('cobrancas', 'cobrancas', <ListaCobrancas />),
      protegida('cobrancas', 'cobrancas/:id', <PagamentosDoPedido />),
      protegida('contasPagar', 'contas-pagar', <ContasPagar />),
      protegida('contasPagar', 'contas-pagar/categorias', <CategoriasDeDespesa />),
      protegida('caixa', 'caixa', <CaixaDoPeriodo />),
      protegida('caixa', 'caixa/fluxo', <FluxoPrevisto />),
      protegida('relatorios', 'relatorios', <Relatorios />),
      protegida('compras', 'compras', <Compras />),
      protegida('compras', 'compras/nova', <FormularioCompra key="nova" modo="nova" />),
      protegida('compras', 'compras/recebida', <FormularioCompra key="recebida" modo="recebida" />),
      protegida('compras', 'compras/:id', <TelaCompra />),
      protegida('compras', 'compras/:id/editar', <FormularioCompra key="editar" modo="editar" />),
      protegida('estoque', 'estoque', <ListaEstoque />),
      protegida('estoque', 'estoque/contagem', <Contagem />),
      protegida('estoque', 'estoque/:id', <ExtratoDoInsumo />),
      protegida('aparencia', 'aparencia', <Aparencia />),
      protegida('configuracoes', 'configuracoes', <Configuracoes />),
      protegida('titulares', 'lgpd', <PedidosDeDados />),
      protegida('usuarios', 'usuarios', <Usuarios />),
      protegida('auditoria', 'auditoria', <Auditoria />),
      { path: '*', element: <p>Esta página não existe. <Link to="/">Ir para o início</Link></p> },
    ],
  },
]

/** Sem login: o catálogo e a montagem; qualquer outro endereço é a tela de entrada. */
export const rotasPublicas = (entrada: ReactNode): RouteObject[] => [
  { element: <QuadroPublico />, children: abertas },
  { path: '*', element: entrada },
]

/** Sem permissão, nem monta a tela: assim nenhuma chamada à API é feita. */
function Protegida({ area, children }: { area: Area; children: ReactNode }) {
  const { eu } = useSessao()
  if (podeAcessar(eu.papeis, area)) return <>{children}</>
  return (
    <Aviso tipo="erro">
      <p>Você não tem acesso a esta tela.</p>
      <Botao para="/">Ir para o início</Botao>
    </Aviso>
  )
}

function Inicio() {
  const { eu } = useSessao()
  // A equipe começa pelo painel; cliente e admin, pela própria conta.
  if (podeAcessar(eu.papeis, 'painel')) return <Painel />
  return (
    <>
      <h1>Maunz</h1>
      <p>
        Olá, <strong>{eu.nome}</strong>
      </p>
      <p>{eu.email}</p>
      <p><Link className="link-alvo" to="/privacidade">Privacidade</Link></p>
      <h2>Papéis</h2>
      <ul aria-label="Papéis">
        {eu.papeis.map((papel) => (
          <li key={papel}>{papel}</li>
        ))}
      </ul>
    </>
  )
}
