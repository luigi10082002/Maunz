import { useEffect, useId, useMemo, useRef, useState, type ReactNode } from 'react'
import { chamar, type Modelo, type Pedido } from '../api/cliente'
import { emReais } from '../numeros'
import { Previa } from '../personalizador/Blocos'
import { modeloDoPedido } from '../personalizador/doPedido'
import { lerFundos } from '../personalizador/fotos'
import { escolhasIniciais } from '../personalizador/regras'
import { daApi } from '../personalizador/textos'
import { useFotos } from '../personalizador/usarFotos'
import { useTextos } from '../personalizador/usarTextos'
import { useSessao } from '../sessao'
import { Botao } from './Botao'
import { Espera } from './Consulta'
import { DadosDoItem } from './DadosDoItem'
import { useConsulta } from './useConsulta'

type Item = Pedido['itens'][number]

/** Um 3D por vez, o do item escolhido. */
export function Pecas({ itens, total, titulo = 'O que você pediu', extra }: { itens: Item[]; total: Pedido['total']; titulo?: string; extra?: (item: Item) => ReactNode }) {
  const [escolhido, setEscolhido] = useState(0)
  const item = itens[escolhido]
  const tituloId = useId()
  return (
    <section aria-labelledby={tituloId}>
      <h2 id={tituloId}>{titulo}</h2>
      {item && (
        <QuandoAparecer>
          <Peca3d key={item.id} item={item} />
        </QuandoAparecer>
      )}
      <ul className="cartoes" aria-label="Itens do pedido">
        {itens.map((i, n) => (
          <li key={i.id} className="cartao">
            <DadosDoItem item={i} />
            {extra?.(i)}
            {itens.length > 1 && (
              <Botao variante="secundario" aria-pressed={n === escolhido} aria-label={`Ver em 3D o item ${n + 1}`} onClick={() => setEscolhido(n)}>Ver em 3D</Botao>
            )}
          </li>
        ))}
      </ul>
      <p className="total">Total: {emReais(total)}</p>
    </section>
  )
}

/** Só monta o conteúdo quando ele chega à tela: o 3D e o modelo não são baixados antes. */
function QuandoAparecer({ children }: { children: ReactNode }) {
  const caixa = useRef<HTMLDivElement>(null)
  const [apareceu, setApareceu] = useState(() => typeof IntersectionObserver === 'undefined')
  useEffect(() => {
    if (apareceu) return
    const observador = new IntersectionObserver((entradas) => entradas.some((e) => e.isIntersecting) && setApareceu(true))
    observador.observe(caixa.current!)
    return () => observador.disconnect()
  }, [apareceu])
  return <div ref={caixa} className="moldura-3d">{apareceu && children}</div>
}

function Peca3d({ item }: { item: Item }) {
  const { dados, erro, repetir } = useConsulta(`modelo ${item.modeloId}`, (t, sinal) => chamar<Modelo>(t, 'GET', `/api/v1/modelos/${item.modeloId}`, undefined, sinal))
  if (erro?.status === 404) return <p>Este modelo saiu do catálogo; não dá para mostrar a prévia.</p>
  if (!dados) return <Espera erro={erro} repetir={repetir} />
  return <PecaPronta modelo={dados} item={item} />
}

function PecaPronta({ modelo: doCatalogo, item }: { modelo: Modelo; item: Item }) {
  const { token } = useSessao()
  const modelo = useMemo(() => modeloDoPedido(doCatalogo, item), [doCatalogo, item])
  // O pedido guarda as escolhas pelo código da parte; a prévia trabalha pelo id.
  const [{ escolhas, textos, fundos, aproximada }] = useState(() => {
    const doItem: Record<string, string> = {}
    for (const o of item.opcoes) {
      const parte = modelo.partes.find((p) => p.codigo === o.parteCodigo)
      if (parte) doItem[parte.id] = o.opcaoId
    }
    const gravados = lerFundos(item.personalizacao.fundos)
    const guardado = (f: typeof gravados.frente) => (f && !item.fotosRemovidas.includes(f.arquivoId) ? f : null)
    const ids = new Set(modelo.partes.flatMap((p) => p.opcoes.map((o) => o.id)))
    return {
      escolhas: escolhasIniciais(modelo, doItem),
      textos: daApi(item.personalizacao.itens),
      fundos: { frente: guardado(gravados.frente), verso: guardado(gravados.verso) },
      aproximada: item.opcoes.some((o) => !ids.has(o.opcaoId)),
    }
  })
  const { blocos } = useTextos(modelo, escolhas, textos)
  const { naArte, erros } = useFotos(modelo, fundos, token)
  return (
    <>
      <Previa modelo={modelo} escolhas={escolhas} textos={blocos} fundos={naArte} />
      {aproximada && <p className="dica">Alguma opção saiu do catálogo: a prévia é aproximada. Vale o que está escrito no item.</p>}
      {item.opcoes.some((o) => o.valor == null) && <p className="dica">Pedido anterior à cópia da aparência: a prévia usa as cores de hoje.</p>}
      {item.fotosRemovidas.length > 0 && <p className="dica">A foto já foi apagada no prazo de guarda.</p>}
      {Object.keys(erros).length > 0 && <p className="dica">Não deu para carregar a foto.</p>}
    </>
  )
}
