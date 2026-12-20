import type { User } from 'oidc-client-ts'
import { useEffect, useState } from 'react'
import { obterEu, type Eu } from './api/cliente'
import { concluirLoginSeHouver, gerenteDeLogin } from './auth'

type Estado =
  | { tipo: 'carregando' }
  | { tipo: 'anonimo' }
  | { tipo: 'logado'; eu: Eu }
  | { tipo: 'erro'; mensagem: string }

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
        if (ativo) setEstado({ tipo: 'erro', mensagem: erro instanceof Error ? erro.message : 'Algo deu errado.' })
      }
    }
    void iniciar()
    return () => {
      ativo = false
    }
  }, [])

  return (
    <main>
      <h1>Maunz</h1>
      {estado.tipo === 'carregando' && <p role="status">Carregando...</p>}
      {estado.tipo === 'anonimo' && (
        <>
          <p>Entre para personalizar o seu caderno.</p>
          <button onClick={() => void gerenteDeLogin.signinRedirect()}>Entrar</button>
        </>
      )}
      {estado.tipo === 'erro' && (
        <>
          <p role="alert">{estado.mensagem}</p>
          <button onClick={() => void gerenteDeLogin.removeUser().then(() => window.location.reload())}>Tentar de novo</button>
        </>
      )}
      {estado.tipo === 'logado' && (
        <>
          <p>
            Olá, <strong>{estado.eu.nome}</strong>
          </p>
          <p>{estado.eu.email}</p>
          <h2>Papéis</h2>
          <ul aria-label="Papéis">
            {estado.eu.papeis.map((papel) => (
              <li key={papel}>{papel}</li>
            ))}
          </ul>
          <button onClick={() => void gerenteDeLogin.signoutRedirect()}>Sair</button>
        </>
      )}
    </main>
  )
}
