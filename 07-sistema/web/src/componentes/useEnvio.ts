import { useRef, useState } from 'react'
import type { FieldPath, FieldValues, UseFormReturn } from 'react-hook-form'
import { ErroDaApi } from '../api/cliente'
import { useSessao } from '../sessao'

export type Falha = (campo: string, mensagem: string) => void

const nomesDosItens: Record<string, string> = { partes: 'Parte', opcoes: 'Opção', itens: 'Item', fornecedores: 'Fornecedor', incompatibilidades: 'Incompatibilidade', dependencias: 'Dependência' }

/** "partes.0.opcoes.1" vira "Parte 1, Opção 2". */
const ondeFica = (caminho: string) =>
  [...caminho.matchAll(/(\w+)\.(\d+)/g)].map(([, lista, n]) => `${nomesDosItens[lista] ?? lista} ${Number(n) + 1}`).join(', ')

/**
 * Salvar um formulário com listas: trava o clique duplo, leva cada erro do servidor ao campo de mesmo nome
 * (o que não tem campo vai para o aviso geral) e reconhece o conflito de versão.
 */
export function useEnvio<V extends FieldValues>(form: UseFormReturn<V>) {
  const { token } = useSessao()
  const emEnvio = useRef(false)
  const [enviando, setEnviando] = useState(false)
  const [gerais, setGerais] = useState<string[]>([])
  const [conflito, setConflito] = useState(false)

  function apontar(erros: [string, string][]) {
    const semCampo: string[] = []
    let focou = false
    for (const [chave, mensagem] of erros) {
      const caminho = chave.replace(/\[(\d+)\]/g, '.$1')
      if (document.querySelector(`[name="${CSS.escape(caminho)}"]`)) {
        form.setError(caminho as FieldPath<V>, { message: mensagem }, { shouldFocus: !focou })
        focou = true
      } else semCampo.push([ondeFica(caminho), mensagem].filter(Boolean).join(': '))
    }
    setGerais(semCampo)
  }

  /** "montar" transforma os valores no corpo do pedido (apontando o que não dá para ler); "mandar" faz o pedido. */
  const salvar = <C,>(montar: (v: V, falha: Falha) => C, mandar: (token: string, corpo: C) => Promise<void>) =>
    form.handleSubmit(async (valores) => {
      if (emEnvio.current) return
      const falhas: [string, string][] = []
      const corpo = montar(valores as V, (campo, mensagem) => falhas.push([campo, mensagem]))
      setGerais([])
      if (falhas.length > 0) return apontar(falhas)
      emEnvio.current = true
      setEnviando(true)
      try {
        await mandar(await token(), corpo)
      } catch (erro) {
        if (!(erro instanceof ErroDaApi)) return setGerais(['Algo deu errado. Tente de novo.'])
        const campos = Object.entries(erro.erros)
        if (erro.status === 409 && campos.length === 0) setConflito(true)
        else if (campos.length > 0) apontar(campos.flatMap(([campo, mensagens]) => mensagens.map((m): [string, string] => [campo, m])))
        else setGerais([erro.message])
      } finally {
        emEnvio.current = false
        setEnviando(false)
      }
    })

  return { enviando, gerais, setGerais, conflito, setConflito, salvar }
}
