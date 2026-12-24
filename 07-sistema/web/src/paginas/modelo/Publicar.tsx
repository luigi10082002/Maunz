import { useRef, useState } from 'react'
import { chamar, ErroDaApi, type Modelo } from '../../api/cliente'
import { Gerais } from '../../componentes/Gerais'
import { useSessao } from '../../sessao'
import type { PropsDaSecao } from './comum'
import { ConflitoDoModelo } from './Conflito'

export function Publicar({ modelo, salvou, atualizar, recarregar }: PropsDaSecao) {
  const { token } = useSessao()
  const emEnvio = useRef(false)
  const [enviando, setEnviando] = useState(false)
  const [faltas, setFaltas] = useState<string[]>([])
  const [gerais, setGerais] = useState<string[]>([])
  const [conflito, setConflito] = useState(false)

  async function mudar(publicado: boolean) {
    if (emEnvio.current) return
    emEnvio.current = true
    setEnviando(true)
    setFaltas([])
    setGerais([])
    try {
      const corpo = { ...modelo, publicado, versao: Number(modelo.versao) }
      const novo = await chamar<Modelo>(await token(), 'PATCH', `/api/v1/modelos/${modelo.id}`, corpo)
      salvou(novo, publicado ? 'Modelo publicado.' : 'O modelo voltou para rascunho.')
    } catch (erro) {
      if (!(erro instanceof ErroDaApi)) setGerais(['Algo deu errado. Tente de novo.'])
      else if (erro.erros.publicado) setFaltas(erro.erros.publicado)
      else if (erro.status === 409) setConflito(true)
      else setGerais([...Object.values(erro.erros).flat(), ...(Object.keys(erro.erros).length ? [] : [erro.message])])
    } finally {
      emEnvio.current = false
      setEnviando(false)
    }
  }

  return (
    <>
      {conflito && <ConflitoDoModelo modelo={modelo} atualizar={atualizar} recarregar={recarregar} aoResolver={() => setConflito(false)} falhou={(m) => setGerais([m])} />}
      <Gerais mensagens={gerais} />
      <p>{modelo.publicado ? 'Os clientes veem este modelo no catálogo.' : 'Ao publicar, o modelo aparece no catálogo para os clientes.'}</p>
      {faltas.length > 0 && (
        <div role="alert" className="caixa-erro">
          <p>Ainda falta:</p>
          <ul>
            {faltas.map((f) => (
              <li key={f}>{f}</li>
            ))}
          </ul>
        </div>
      )}
      <div className="acoes">
        <button type="button" className={modelo.publicado ? 'secundario' : undefined} disabled={enviando || conflito} onClick={() => void mudar(!modelo.publicado)}>
          {modelo.publicado ? 'Voltar para rascunho' : 'Publicar'}
        </button>
      </div>
    </>
  )
}
