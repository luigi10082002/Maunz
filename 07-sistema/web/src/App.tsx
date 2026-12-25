import type { User } from 'oidc-client-ts'
import { lazy, Suspense, useEffect, useMemo, useState, type ReactNode } from 'react'
import { createBrowserRouter, Link, NavLink, Outlet, RouterProvider, useLocation } from 'react-router'
import { ErroDaApi, obterEu, SESSAO_ACABOU, type Eu } from './api/cliente'
import { concluirLoginSeHouver, entrar, entrarNaJanela, gerenteDeLogin, tokenValido } from './auth'
import { Dialogo } from './componentes/Dialogo'
import { ListaClientes, FormularioCliente } from './paginas/Clientes'
import { FormularioFornecedor, ListaFornecedores } from './paginas/Fornecedores'
import { podeAcessar, SessaoContexto, useSessao, type Area, type Sessao } from './sessao'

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
const Personalizador = lazy(() => import('./paginas/Personalizador').then((m) => ({ default: m.Personalizador })))

type Estado =
  | { tipo: 'carregando' }
  | { tipo: 'anonimo' }
  | { tipo: 'logado'; eu: Eu }
  | { tipo: 'erro'; mensagem: string; sessaoAcabou: boolean }

export default function App() {
  const [estado, setEstado] = useState<Estado>({ tipo: 'carregando' })

  useEffect(() => {
    let ativo = true
    async function iniciar() {
      try {
        await concluirLoginSeHouver()
        let pessoa: User | null = await gerenteDeLogin.getUser()
        // Aba que ficou parada: tenta renovar antes de pedir o login.
        if (pessoa?.expired && pessoa.refresh_token) pessoa = await gerenteDeLogin.signinSilent().catch(() => null)
        if (!ativo) return
        if (!pessoa || pessoa.expired) return setEstado({ tipo: 'anonimo' })
        const eu = await obterEu(pessoa.access_token)
        if (ativo) setEstado({ tipo: 'logado', eu })
      } catch (erro) {
        if (ativo) setEstado({ tipo: 'erro', mensagem: erro instanceof Error ? erro.message : 'Algo deu errado.', sessaoAcabou: erro instanceof ErroDaApi && erro.status === 401 })
      }
    }
    void iniciar()
    return () => {
      ativo = false
    }
  }, [])

  if (estado.tipo === 'logado') return <AreaLogada eu={estado.eu} />

  // Carregando, a marca não é título: o único h1 é o da página que vem em seguida.
  const Marca = estado.tipo === 'carregando' ? 'p' : 'h1'

  return (
    <main>
      <Marca className="marca-inicial">Maunz</Marca>
      {estado.tipo === 'carregando' && <p role="status">Carregando...</p>}
      {estado.tipo === 'anonimo' && (
        <>
          <p>Entre para personalizar o seu caderno.</p>
          <button onClick={() => void entrar()}>Entrar</button>
        </>
      )}
      {estado.tipo === 'erro' && (
        <>
          <p role="alert">{estado.mensagem}</p>
          {/* Só descarta o login se ele acabou: com a API fora do ar, a pessoa continua dentro. */}
          <button onClick={() => void (estado.sessaoAcabou ? gerenteDeLogin.removeUser() : Promise.resolve()).then(() => window.location.reload())}>
            {estado.sessaoAcabou ? 'Entrar de novo' : 'Tentar de novo'}
          </button>
        </>
      )}
    </main>
  )
}

function AreaLogada({ eu }: { eu: Eu }) {
  const sessao = useMemo<Sessao>(() => ({ eu, token: tokenValido }), [eu])
  const [roteador] = useState(() =>
      createBrowserRouter([
        {
          element: <Quadro />,
          children: [
            { index: true, element: <Inicio /> },
            { path: 'clientes', element: <Protegida area="clientes"><ListaClientes /></Protegida> },
            { path: 'clientes/novo', element: <Protegida area="clientes"><FormularioCliente /></Protegida> },
            { path: 'clientes/:id', element: <Protegida area="clientes"><FormularioCliente /></Protegida> },
            { path: 'fornecedores', element: <Protegida area="fornecedores"><ListaFornecedores /></Protegida> },
            { path: 'fornecedores/novo', element: <Protegida area="fornecedores"><FormularioFornecedor /></Protegida> },
            { path: 'fornecedores/:id', element: <Protegida area="fornecedores"><FormularioFornecedor /></Protegida> },
            { path: 'insumos', element: <Protegida area="insumos"><ListaInsumos /></Protegida> },
            { path: 'insumos/novo', element: <Protegida area="insumos"><FormularioInsumo /></Protegida> },
            { path: 'insumos/:id', element: <Protegida area="insumos"><FormularioInsumo /></Protegida> },
            { path: 'modelos', element: <Protegida area="modelos"><ListaModelos /></Protegida> },
            { path: 'modelos/novo', element: <Protegida area="modelos"><TelaModelo /></Protegida> },
            { path: 'modelos/:id', element: <Protegida area="modelos"><TelaModelo /></Protegida> },
            { path: 'papeis', element: <Protegida area="papeis"><ListaPapeis /></Protegida> },
            { path: 'papeis/novo', element: <Protegida area="papeis"><FormularioPapel /></Protegida> },
            { path: 'papeis/:id', element: <Protegida area="papeis"><FormularioPapel /></Protegida> },
            { path: 'pedidos', element: <Protegida area="pedidos"><ListaPedidos /></Protegida> },
            { path: 'pedidos/novo', element: <Protegida area="pedidos"><NovoPedido /></Protegida> },
            { path: 'pedidos/:id', element: <Protegida area="pedidos"><TelaPedido /></Protegida> },
            { path: 'pedidos/:id/itens/novo', element: <Protegida area="pedidos"><Personalizador /></Protegida> },
            { path: 'pedidos/:id/itens/:itemId', element: <Protegida area="pedidos"><Personalizador /></Protegida> },
            { path: '*', element: <p>Esta página não existe. <Link to="/">Ir para o início</Link></p> },
          ],
        },
      ]),
  )
  return (
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={roteador} />
    </SessaoContexto.Provider>
  )
}

/** Barra de cima com o menu do papel; o conteúdo da tela vai em <main>. */
function Quadro() {
  const { eu } = useSessao()
  const itens: { area: Area; para: string; texto: string }[] = [
    { area: 'pedidos', para: '/pedidos', texto: 'Pedidos' },
    { area: 'clientes', para: '/clientes', texto: 'Clientes' },
    { area: 'fornecedores', para: '/fornecedores', texto: 'Fornecedores' },
    { area: 'insumos', para: '/insumos', texto: 'Insumos' },
    { area: 'papeis', para: '/papeis', texto: 'Papéis' },
    { area: 'modelos', para: '/modelos', texto: 'Modelos' },
  ]
  const visiveis = itens.filter((i) => podeAcessar(eu.papeis, i.area))
  const { pathname } = useLocation()
  // As telas de pedido põem o próprio título na aba; nas outras, volta o do site.
  useEffect(() => {
    if (!pathname.startsWith('/pedidos')) document.title = 'Maunz'
  }, [pathname])
  return (
    <>
      <header className="topo">
        <Link to="/" className="marca">Maunz</Link>
        {visiveis.length > 0 && (
          <nav aria-label="Principal">
            <ul>
              {visiveis.map((i) => (
                <li key={i.para}>
                  <NavLink to={i.para}>{i.texto}</NavLink>
                </li>
              ))}
            </ul>
          </nav>
        )}
        <button type="button" className="secundario" onClick={() => void gerenteDeLogin.signoutRedirect()}>Sair</button>
      </header>
      <main>
        <Suspense fallback={<p role="status">Carregando...</p>}>
          <Outlet />
        </Suspense>
      </main>
      <SessaoAcabou />
    </>
  )
}

/** O login não pôde ser renovado: avisa sem tirar a pessoa da tela, para nada digitado se perder. */
function SessaoAcabou() {
  const [aberto, setAberto] = useState(false)
  const [falha, setFalha] = useState(false)
  useEffect(() => {
    const abrir = () => setAberto(true)
    window.addEventListener(SESSAO_ACABOU, abrir)
    return () => window.removeEventListener(SESSAO_ACABOU, abrir)
  }, [])

  async function entrarDeNovo() {
    setFalha(false)
    try {
      await entrarNaJanela()
      setAberto(false)
    } catch {
      setFalha(true)
    }
  }

  return (
    <Dialogo aberto={aberto} titulo="Sua sessão acabou" aoFechar={() => setAberto(false)}>
      <p>Entre de novo para continuar. O que você digitou continua na tela.</p>
      {falha && <p role="alert" className="erro">Não deu para entrar. Se o navegador bloqueou a janela, permita e tente de novo.</p>}
      <div className="acoes">
        <button type="button" autoFocus onClick={() => void entrarDeNovo()}>
          Entrar de novo
        </button>
        <button type="button" className="secundario" onClick={() => setAberto(false)}>
          Agora não
        </button>
      </div>
    </Dialogo>
  )
}

/** Sem permissão, nem monta a tela: assim nenhuma chamada à API é feita. */
function Protegida({ area, children }: { area: Area; children: ReactNode }) {
  const { eu } = useSessao()
  if (podeAcessar(eu.papeis, area))
    return <>{children}</>
  return (
    <div role="alert" className="caixa-erro">
      <p>Você não tem acesso a esta tela.</p>
      <Link className="botao" to="/">Ir para o início</Link>
    </div>
  )
}

function Inicio() {
  const { eu } = useSessao()
  return (
    <>
      <h1>Maunz</h1>
      <p>
        Olá, <strong>{eu.nome}</strong>
      </p>
      <p>{eu.email}</p>
      <h2>Papéis</h2>
      <ul aria-label="Papéis">
        {eu.papeis.map((papel) => (
          <li key={papel}>{papel}</li>
        ))}
      </ul>
    </>
  )
}
