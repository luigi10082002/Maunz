import type { User } from 'oidc-client-ts'
import { useEffect, useMemo, useState } from 'react'
import { createBrowserRouter, RouterProvider } from 'react-router'
import { ErroDaApi, obterEu, type Eu } from './api/cliente'
import { concluirLoginSeHouver, entrar, gerenteDeLogin, tokenValido } from './auth'
import { Botao } from './componentes/Botao'
import { rotas, rotasPublicas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'
import { Logotipo } from './tema/marca'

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
  if (estado.tipo === 'anonimo') return <AreaPublica />

  // Carregando, a marca não é título: o único h1 é o da página que vem em seguida.
  const Marca = estado.tipo === 'carregando' ? 'p' : 'h1'

  return (
    <main>
      <Marca className="marca-inicial">
        <Logotipo />
      </Marca>
      {estado.tipo === 'carregando' && <p role="status">Carregando...</p>}
      {estado.tipo === 'erro' && (
        <>
          <p role="alert">{estado.mensagem}</p>
          {/* Só descarta o login se ele acabou: com a API fora do ar, a pessoa continua dentro. */}
          <Botao onClick={() => void (estado.sessaoAcabou ? gerenteDeLogin.removeUser() : Promise.resolve()).then(() => window.location.reload())}>
            {estado.sessaoAcabou ? 'Entrar de novo' : 'Tentar de novo'}
          </Botao>
        </>
      )}
    </main>
  )
}

function Entrada() {
  return (
    <main>
      <h1 className="marca-inicial">
        <Logotipo />
      </h1>
      <p>Monte o seu caderno agora; a conta só é pedida para salvar.</p>
      <div className="acoes">
        <Botao para="/catalogo">Ver os modelos</Botao>
        <Botao variante="secundario" onClick={() => void entrar()}>Entrar</Botao>
      </div>
    </main>
  )
}

function AreaPublica() {
  const [roteador] = useState(() => createBrowserRouter(rotasPublicas(<Entrada />)))
  return <RouterProvider router={roteador} />
}

function AreaLogada({ eu }: { eu: Eu }) {
  const sessao = useMemo<Sessao>(() => ({ eu, token: tokenValido }), [eu])
  const [roteador] = useState(() => createBrowserRouter(rotas))
  return (
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={roteador} />
    </SessaoContexto.Provider>
  )
}
