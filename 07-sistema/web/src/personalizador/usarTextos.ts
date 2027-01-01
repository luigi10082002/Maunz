// Os textos postos nas faces de um modelo, já com as fontes carregadas.
import { useEffect, useMemo, useState } from 'react'
import type { Modelo } from '../api/cliente'
import { carregarFontes, medir } from './desenhoDeTextos'
import { montarPeca } from './peca'
import { selecionadas, type Escolhas } from './regras'
import { areasDeTexto, montarBlocos, paraApi, type Bloco, type Texto } from './textos'

export function conjuntoDe(modelo: Modelo, escolhas: Escolhas, textos: Texto[]) {
  const peca = montarPeca(modelo, Number(modelo.papel.espessuraFolhaMm), selecionadas(modelo, escolhas))
  return { textos, areas: areasDeTexto(modelo), larguraCapa: peca.largura, elastico: peca.elastico !== null }
}

/** O que enviar à API. Espera as fontes, porque a caixa de cada texto é medida. */
export async function textosParaApi(modelo: Modelo, escolhas: Escolhas, textos: Texto[]) {
  const conjunto = conjuntoDe(modelo, escolhas, textos)
  if (textos.length > 0) await carregarFontes(conjunto.areas)
  return paraApi(conjunto, medir)
}

/** O 3D só refaz os textos quando a pessoa para de mexer (RF11). Compara o conteúdo: a lista é nova a cada desenho. */
function useAtrasado(blocos: Bloco[]) {
  const chave = JSON.stringify(blocos)
  const [pronta, setPronta] = useState('[]')
  useEffect(() => {
    const espera = setTimeout(() => setPronta(chave), 500)
    return () => clearTimeout(espera)
  }, [chave])
  return useMemo(() => JSON.parse(pronta) as Bloco[], [pronta])
}

export function useTextos(modelo: Modelo | undefined, escolhas: Escolhas | null, textos: Texto[]) {
  const [fontes, setFontes] = useState<{ modelo: string; falhou: boolean }>()
  const usa = textos.length > 0
  useEffect(() => {
    if (!modelo || !usa) return
    let ativo = true
    carregarFontes(areasDeTexto(modelo)).then(
      () => ativo && setFontes({ modelo: modelo.id, falhou: false }),
      () => ativo && setFontes({ modelo: modelo.id, falhou: true }),
    )
    return () => {
      ativo = false
    }
  }, [modelo, usa])
  const prontas = !!modelo && fontes?.modelo === modelo.id && !fontes.falhou
  const blocos = useMemo(
    () => (prontas && modelo && escolhas ? montarBlocos(conjuntoDe(modelo, escolhas, textos), medir) : []),
    [prontas, modelo, escolhas, textos],
  )
  return { blocos: useAtrasado(blocos), falhou: !!modelo && fontes?.modelo === modelo.id && fontes.falhou }
}
