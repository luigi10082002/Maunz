// O personalizador de uma peça de pedido fechado: o cliente pede a alteração e a papelaria propõe outros itens.
import { useState, type FormEvent, type ReactNode } from 'react'
import { ErroDaApi, type ItemEntrada, type Modelo } from '../api/cliente'
import { useSessao } from '../sessao'
import { estadoDe, itemAlterado, textosMudaram, type Estado } from './alteracao'
import { Medidas, Preco, Previa } from './Blocos'
import { EditorTextos } from './EditorTextos'
import { FotoDeFundo } from './FotoDeFundo'
import { areasDeImagem, type Fundos } from './fotos'
import { Opcoes } from './Opcoes'
import { montarPeca } from './peca'
import { marcar, problemas, selecionadas, type Escolhas } from './regras'
import type { Texto } from './textos'
import { useFotos } from './usarFotos'
import { conjuntoDe, textosParaApi, useTextos } from './usarTextos'

type Props = {
  modelo: Modelo
  inicial: ItemEntrada
  removidas: string[]
  intro: ReactNode
  botao: string
  /** Campos a mais da tela, acima das medidas. */
  children?: ReactNode
  /** Recebe a peça montada; devolve a falha a mostrar, quando houver. */
  aoEnviar: (item: ItemEntrada, antes: Estado, depois: Estado) => Promise<string | void> | string | void
}

export function EditorDaPeca({ modelo, inicial, removidas, intro, botao, children, aoEnviar }: Props) {
  const { token } = useSessao()
  const [antes] = useState(() => estadoDe(modelo, inicial, removidas))
  const [escolhas, setEscolhas] = useState<Escolhas>(antes.escolhas)
  const [quantidade, setQuantidade] = useState(String(antes.quantidade))
  const [textos, setTextos] = useState<Texto[]>(antes.textos)
  const [fundos, setFundos] = useState<Fundos>(antes.fundos)
  const [aviso, setAviso] = useState('')
  const [falha, setFalha] = useState('')
  const [enviando, setEnviando] = useState(false)
  const { blocos, falhou } = useTextos(modelo, escolhas, textos)
  const { naArte, erros: errosDeFoto } = useFotos(modelo, fundos, token)
  const areas = areasDeImagem(modelo)
  const n = Number(quantidade)

  async function enviar(e: FormEvent) {
    e.preventDefault()
    if (!Number.isInteger(n) || n < 1 || n > 9999) return setFalha('A quantidade vai de 1 a 9999.')
    if (problemas(modelo, escolhas).length > 0) return setFalha('Ajuste as opções antes de enviar.')
    const depois = { escolhas, quantidade: n, textos, fundos }
    setEnviando(true)
    setFalha('')
    try {
      const medidos = textosMudaram(antes, depois) ? (await textosParaApi(modelo, escolhas, textos)).itens : undefined
      const recusa = await aoEnviar(itemAlterado(inicial, antes, depois, medidos), antes, depois)
      setFalha(recusa || '')
    } catch (erro) {
      setFalha(erro instanceof ErroDaApi ? Object.values(erro.erros).flat().join(' ') || erro.message : 'Algo deu errado. Tente de novo.')
    } finally {
      setEnviando(false)
    }
  }

  return (
    <form onSubmit={(e) => void enviar(e)} noValidate className="personalizador">
      <section className="previa" aria-label="Prévia">
        <Previa modelo={modelo} escolhas={escolhas} textos={blocos} fundos={naArte} />
      </section>
      <div className="escolhas">
        {intro}
        <Opcoes
          modelo={modelo}
          escolhas={escolhas}
          fotoNasDuas={!!(fundos.frente && fundos.verso)}
          aoRecusar={setAviso}
          aoMarcar={(parteId, opcaoId) => {
            const depois = marcar(modelo, escolhas, parteId, opcaoId)
            setEscolhas(depois.escolhas)
            setAviso(depois.aviso)
          }}
        />
        <div aria-live="polite" className={aviso ? 'aviso-escolha' : undefined}>{aviso}</div>
        {problemas(modelo, escolhas).map((m) => (
          <p key={m} role="alert" className="caixa-erro">{m}</p>
        ))}
        {areas.length > 0 && <FotoDeFundo areas={areas} fundos={fundos} erros={errosDeFoto} token={token} aoMudar={setFundos} />}
        <h2>Textos da capa</h2>
        <EditorTextos
          conjunto={conjuntoDe(modelo, escolhas, textos)}
          peca={{ ...montarPeca(modelo, Number(modelo.papel.espessuraFolhaMm), selecionadas(modelo, escolhas)), fundos: naArte }}
          erros={[]}
          aoMudar={setTextos}
        />
        {falhou && <p role="alert" className="caixa-erro">Não deu para carregar as letras dos textos. Recarregue a página.</p>}
        <div className="campo">
          <label htmlFor="quantidade">Quantidade</label>
          <input id="quantidade" inputMode="numeric" maxLength={4} value={quantidade} onChange={(e) => setQuantidade(e.target.value)} />
        </div>
        {children}
        <Medidas modelo={modelo} escolhas={escolhas} />
        <Preco modelo={modelo} escolhas={escolhas} quantidade={n || 0} />
        <p className="dica">Preço pelo catálogo de hoje. O que vale é a proposta da papelaria.</p>
        {falha && <p role="alert" className="caixa-erro">{falha}</p>}
        <div className="acoes salvar">
          <button type="submit" disabled={enviando}>{botao}</button>
        </div>
      </div>
    </form>
  )
}
