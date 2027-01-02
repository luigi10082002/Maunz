import { useEffect } from 'react'
import { useSearchParams } from 'react-router'
import { chamar, type Pagina, type UsuarioNaLista } from '../api/cliente'
import { Espera } from '../componentes/Consulta'
import { Paginacao } from '../componentes/Paginacao'
import { useConsulta } from '../componentes/useConsulta'
import { config } from '../config'

const TAMANHO = 20
// O console do mesmo Keycloak e realm do login.
const console_ = `${config.keycloakUrl.replace('/realms/', '/admin/')}/console/`

export function Usuarios() {
  useEffect(() => {
    document.title = 'Usuários - Maunz'
  }, [])
  const [params, setParams] = useSearchParams()
  const pagina = Math.max(1, Number(params.get('pagina')) || 1)
  const caminho = `/api/v1/usuarios?pagina=${pagina}&tamanho=${TAMANHO}`
  const { dados, erro, repetir } = useConsulta(caminho, (t, sinal) => chamar<Pagina<UsuarioNaLista>>(t, 'GET', caminho, undefined, sinal))
  return (
    <>
      <h1>Usuários</h1>
      <p>
        Papéis, senhas e bloqueios são mudados no Keycloak, não no Maunz:{' '}
        <a className="link-alvo" href={console_} target="_blank" rel="noreferrer">abrir o Keycloak</a>. A mudança aparece aqui quando a pessoa entrar de novo.
      </p>
      {!dados ? (
        <Espera erro={erro} repetir={repetir} />
      ) : (
        <>
          <table className="relatorio" aria-label="Usuários">
            <thead>
              <tr><th scope="col">Nome</th><th scope="col">E-mail</th><th scope="col">Telefone</th><th scope="col">Papéis</th><th scope="col">Situação</th></tr>
            </thead>
            <tbody>
              {dados.itens.map((u) => (
                <tr key={u.id}>
                  <td data-rotulo="Nome">{u.nome}</td>
                  <td data-rotulo="E-mail">{u.email}</td>
                  <td data-rotulo="Telefone">{u.telefone ?? '—'}</td>
                  <td data-rotulo="Papéis">{u.papeis.join(', ') || '—'}</td>
                  <td data-rotulo="Situação">{u.ativo ? 'Ativo' : 'Inativo'}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <Paginacao pagina={pagina} paginas={Math.ceil(Number(dados.total) / TAMANHO)} ir={(n) => setParams({ pagina: String(n) }, { replace: true })} />
        </>
      )}
    </>
  )
}
