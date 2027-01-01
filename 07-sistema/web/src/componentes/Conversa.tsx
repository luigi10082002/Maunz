import { useState, type FormEvent } from 'react'
import { chamar, ErroDaApi, type Comentario } from '../api/cliente'
import { useSessao } from '../sessao'
import { Espera } from './Consulta'
import { useConsulta } from './useConsulta'

const MAXIMO_DO_COMENTARIO = 1000

/** A conversa do pedido. O texto sai sempre como texto, nunca como HTML. */
export function Conversa({ id, rotulo = 'Escrever para a papelaria' }: { id: string; rotulo?: string }) {
  const { token } = useSessao()
  const caminho = `/api/v1/pedidos/${id}/comentarios`
  const { dados, erro, repetir } = useConsulta(`comentários ${id}`, (t, sinal) => chamar<Comentario[]>(t, 'GET', caminho, undefined, sinal))
  const [novos, setNovos] = useState<Comentario[]>([])
  const [texto, setTexto] = useState('')
  const [falha, setFalha] = useState('')
  const [enviando, setEnviando] = useState(false)
  const todos = [...(dados ?? []), ...novos.filter((n) => !dados?.some((c) => c.id === n.id))]

  async function comentar(e: FormEvent) {
    e.preventDefault()
    if (!texto.trim()) return setFalha('Escreva o comentário.')
    setEnviando(true)
    setFalha('')
    try {
      const novo = await chamar<Comentario>(await token(), 'POST', caminho, { texto })
      setNovos((n) => [...n, novo])
      setTexto('')
    } catch (erroDoEnvio) {
      setFalha(erroDoEnvio instanceof ErroDaApi ? erroDoEnvio.message : 'Algo deu errado. Tente de novo.')
    } finally {
      setEnviando(false)
    }
  }

  return (
    <section aria-labelledby="titulo-conversa">
      <h2 id="titulo-conversa">Comentários</h2>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {dados && todos.length === 0 && <p>Nenhum comentário ainda.</p>}
      {todos.length > 0 && (
        <ul className="cartoes" aria-label="Comentários">
          {todos.map((c) => (
            <li key={c.id} className="cartao">
              <span className="dica">{c.autor}, {new Date(c.criadoEm).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' })}</span>
              <span className="texto-livre">{c.texto}</span>
            </li>
          ))}
        </ul>
      )}
      <form onSubmit={(e) => void comentar(e)} noValidate>
        <div className="campo">
          <label htmlFor="comentario">{rotulo}</label>
          <textarea id="comentario" rows={3} maxLength={MAXIMO_DO_COMENTARIO} value={texto} onChange={(e) => setTexto(e.target.value)} />
        </div>
        {falha && <p role="alert" className="caixa-erro">{falha}</p>}
        <button type="submit" className="secundario" disabled={enviando}>Enviar comentário</button>
      </form>
    </section>
  )
}
