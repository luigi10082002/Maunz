import { useEffect, useRef, useState } from 'react'
import { ErroDaApi } from '../api/cliente'
import { useSessaoOpcional } from '../sessao'

type Resultado<T> = { chave: string; dados?: T; erro?: ErroDaApi }

// Sem login (catálogo), o token vai vazio e a API responde só o que é público.
const semToken = async () => ''

/** Carrega o que a tela precisa; "chave" diz quando buscar de novo. */
export function useConsulta<T>(chave: string, buscar: (token: string, sinal: AbortSignal) => Promise<T>) {
  const token = useSessaoOpcional()?.token ?? semToken
  const [tentativa, setTentativa] = useState(0)
  const [resultado, setResultado] = useState<Resultado<T> | null>(null)
  const atual = `${chave}#${tentativa}`
  const funcao = useRef(buscar)
  useEffect(() => {
    funcao.current = buscar
  })

  useEffect(() => {
    const controle = new AbortController()
    token()
      .then((t) => funcao.current(t, controle.signal))
      .then((dados) => !controle.signal.aborted && setResultado({ chave: atual, dados }))
      .catch((erro) => {
        if (controle.signal.aborted) return
        setResultado({ chave: atual, erro: erro instanceof ErroDaApi ? erro : new ErroDaApi(0, 'Algo deu errado. Tente de novo.') })
      })
    return () => controle.abort()
  }, [atual, token])

  const valido = resultado?.chave === atual ? resultado : null
  return { dados: valido?.dados, erro: valido?.erro, repetir: () => setTentativa((n) => n + 1) }
}
