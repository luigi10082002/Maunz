// Baixa, pelo link temporário, as fotos gravadas que ainda não estão neste aparelho.
import { useEffect, useMemo, useState } from 'react'
import { chamar, ErroDaApi, type Modelo } from '../api/cliente'
import { abrirFoto, fotoAberta, fundosNaArte, guardarFoto, type Fundos } from './fotos'

const GUARDADA = 'Esta foto não está mais disponível. Tire-a e envie outra.'
const FALHA = 'Não deu para carregar a foto. Recarregue a página.'

export function useFotos(modelo: Modelo | undefined, fundos: Fundos, token: (() => Promise<string>) | undefined) {
  const [erros, setErros] = useState<Record<string, string>>({})
  const [carregadas, setCarregadas] = useState(0)
  const faltam = [fundos.frente?.arquivoId, fundos.verso?.arquivoId].filter((id): id is string => !!id && !fotoAberta(id)).join()

  useEffect(() => {
    if (!token || !faltam) return
    let ativo = true
    for (const id of faltam.split(',')) {
      void (async () => {
        try {
          const link = await chamar<{ url: string }>(await token(), 'GET', `/api/v1/arquivos/${id}/link`)
          const resposta = await fetch(link.url)
          if (!resposta.ok) throw new Error(String(resposta.status))
          guardarFoto(id, await abrirFoto(await resposta.blob()))
          if (ativo) setCarregadas((n) => n + 1)
        } catch (erro) {
          if (ativo) setErros((e) => ({ ...e, [id]: erro instanceof ErroDaApi && erro.status === 404 ? GUARDADA : FALHA }))
        }
      })()
    }
    return () => {
      ativo = false
    }
    // O token é pedido na hora; só a lista de fotos faz baixar de novo.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [faltam, !token])

  // A prévia 3D só refaz a arte quando a pessoa para de mexer.
  const chave = modelo ? JSON.stringify([fundosNaArte(modelo, fundos), carregadas]) : '[[]]'
  const [pronta, setPronta] = useState('[[]]')
  useEffect(() => {
    const espera = setTimeout(() => setPronta(chave), 300)
    return () => clearTimeout(espera)
  }, [chave])
  const naArte = useMemo(() => (JSON.parse(pronta) as [ReturnType<typeof fundosNaArte>])[0], [pronta])
  return { naArte, erros }
}
