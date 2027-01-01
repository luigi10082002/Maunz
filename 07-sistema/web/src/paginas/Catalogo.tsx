import { useEffect } from 'react'
import { Link } from 'react-router'
import { buscarTodos, type ModeloResumo } from '../api/cliente'
import { Cartao } from '../componentes/Cartao'
import { Espera } from '../componentes/Consulta'
import { useConsulta } from '../componentes/useConsulta'
import { emReais } from '../numeros'

/** As peças publicadas, para qualquer pessoa. Lido sem token: a API responde só o que é público. */
export function Catalogo() {
  const { dados, erro, repetir } = useConsulta('catálogo', (_, sinal) => buscarTodos<ModeloResumo>('', '/api/v1/modelos', sinal))
  // Só o que está publicado, mesmo que a resposta traga rascunhos.
  const publicados = dados?.filter((m) => m.publicado)
  useEffect(() => {
    document.title = 'Modelos - Maunz'
  }, [])
  return (
    <>
      <h1>Modelos</h1>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {publicados?.length === 0 && <p>Nenhum modelo disponível no momento.</p>}
      <ul className="catalogo">
        {publicados?.map((m) => (
          <li key={m.id}>
            <Cartao>
              <h2>{m.nome}</h2>
              {m.descricao && <p>{m.descricao}</p>}
              <p className="total">A partir de {emReais(m.precoBase)}</p>
              <Link className="botao" to={`/catalogo/${m.id}`} aria-label={`Montar ${m.nome}`}>Montar</Link>
            </Cartao>
          </li>
        ))}
      </ul>
    </>
  )
}
