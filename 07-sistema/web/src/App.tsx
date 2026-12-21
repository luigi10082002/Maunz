import type { User } from 'oidc-client-ts'
import { useEffect, useMemo, useState, type ReactNode } from 'react'
import { createBrowserRouter, Link, NavLink, Outlet, RouterProvider } from 'react-router'
import { ErroDaApi, obterEu, type Eu } from './api/cliente'
import { concluirLoginSeHouver, entrar, gerenteDeLogin } from './auth'
import { ListaClientes, FormularioCliente } from './paginas/Clientes'
import { FormularioFornecedor, ListaFornecedores } from './paginas/Fornecedores'
import { podeAcessar, SessaoContexto, useSessao, type Area, type Sessao } from './sessao'

type Estado =
  | { tipo: 'carregando' }
  | { tipo: 'anonimo' }
  | { tipo: 'logado'; eu: Eu }
  | { tipo: 'erro'; mensagem: string; sessaoAcabou: boolean }

async function tokenAtual(): Promise<string> {
  const pessoa = await gerenteDeLogin.getUser()
  if (!pessoa || pessoa.expired) throw new ErroDaApi(401, 'Sua sessão acabou. Entre de novo.')
  return pessoa.access_token
}

export default function App() {
  const [estado, setEstado] = useState<Estado>({ tipo: 'carregando' })

  useEffect(() => {
    let ativo = true
    async function iniciar() {
      try {
        await concluirLoginSeHouver()
        const pessoa: User | null = await gerenteDeLogin.getUser()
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

  return (
    <main>
      <h1>Maunz</h1>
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
  const sessao = useMemo<Sessao>(() => ({ eu, token: tokenAtual }), [eu])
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
    { area: 'clientes', para: '/clientes', texto: 'Clientes' },
    { area: 'fornecedores', para: '/fornecedores', texto: 'Fornecedores' },
  ]
  const visiveis = itens.filter((i) => podeAcessar(eu.papeis, i.area))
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
        <Outlet />
      </main>
    </>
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
