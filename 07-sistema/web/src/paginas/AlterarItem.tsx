// Pedir alteração pelo personalizador: parte da versão atual e manda à papelaria o que mudou (UC09).
import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { chamar, ErroDaApi, type Modelo, type Pedido, type Solicitacao } from '../api/cliente'
import { Espera } from '../componentes/Consulta'
import { useConsulta } from '../componentes/useConsulta'
import { emReais } from '../numeros'
import { Medidas, Preco, Previa } from '../personalizador/Blocos'
import { EditorTextos } from '../personalizador/EditorTextos'
import { FotoDeFundo } from '../personalizador/FotoDeFundo'
import { areasDeImagem, lerFundos, type Fundos } from '../personalizador/fotos'
import { mudancas } from '../personalizador/mudancas'
import { Opcoes } from '../personalizador/Opcoes'
import { montarPeca } from '../personalizador/peca'
import { escolhasIniciais, marcar, problemas, selecionadas, type Escolhas } from '../personalizador/regras'
import { daApi, type Texto } from '../personalizador/textos'
import { useFotos } from '../personalizador/usarFotos'
import { conjuntoDe, useTextos } from '../personalizador/usarTextos'
import { useSessao } from '../sessao'

const MAXIMO = 1000

type Item = Pedido['itens'][number]

export function AlterarItem() {
  const { id, itemId } = useParams()
  const { dados, erro, repetir } = useConsulta(`alterar ${id}`, (t, sinal) => chamar<Pedido>(t, 'GET', `/api/v1/pedidos/${id}`, undefined, sinal))
  const item = dados?.itens.find((i) => i.id === itemId)
  useEffect(() => {
    document.title = 'Pedir alteração - Maunz'
  }, [])
  return (
    <>
      <Link className="voltar" to={`/meus-pedidos/${id}`}>Voltar para o pedido</Link>
      <h1>Pedir alteração</h1>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {dados && (!item || (dados.situacao !== 'aguardando_sinal' && dados.situacao !== 'sinal_pago')) && <p>Este item não aceita pedido de alteração.</p>}
      {dados && item && (dados.situacao === 'aguardando_sinal' || dados.situacao === 'sinal_pago') && <DoModelo pedido={dados} item={item} />}
    </>
  )
}

function DoModelo({ pedido, item }: { pedido: Pedido; item: Item }) {
  const { dados, erro, repetir } = useConsulta(`modelo ${item.modeloId}`, (t, sinal) => chamar<Modelo>(t, 'GET', `/api/v1/modelos/${item.modeloId}`, undefined, sinal))
  if (erro?.status === 404) return <p>Este modelo saiu do catálogo. Volte e use “Quero algo diferente”.</p>
  if (!dados) return <Espera erro={erro} repetir={repetir} />
  return <Editor pedido={pedido} item={item} modelo={dados} />
}

function Editor({ pedido, item, modelo }: { pedido: Pedido; item: Item; modelo: Modelo }) {
  const navegar = useNavigate()
  const { token } = useSessao()
  const [antes] = useState(() => {
    // O pedido guarda as escolhas pelo código da parte; a tela trabalha pelo id.
    const doItem: Escolhas = {}
    for (const o of item.opcoes) {
      const parte = modelo.partes.find((p) => p.codigo === o.parteCodigo)
      if (parte) doItem[parte.id] = o.opcaoId
    }
    const gravados = lerFundos(item.personalizacao.fundos)
    const guardado = (f: Fundos['frente']) => (f && !item.fotosRemovidas.includes(f.arquivoId) ? f : null)
    return {
      escolhas: escolhasIniciais(modelo, doItem),
      quantidade: Number(item.quantidade),
      textos: daApi(item.personalizacao.itens),
      fundos: { frente: guardado(gravados.frente), verso: guardado(gravados.verso) },
    }
  })
  const [escolhas, setEscolhas] = useState<Escolhas>(antes.escolhas)
  const [quantidade, setQuantidade] = useState(String(antes.quantidade))
  const [textos, setTextos] = useState<Texto[]>(antes.textos)
  const [fundos, setFundos] = useState<Fundos>(antes.fundos)
  const [recado, setRecado] = useState('')
  const [aviso, setAviso] = useState('')
  const [falha, setFalha] = useState('')
  const [versao, setVersao] = useState(Number(pedido.versao))
  const [enviando, setEnviando] = useState(false)
  const { blocos, falhou } = useTextos(modelo, escolhas, textos)
  const { naArte, erros: errosDeFoto } = useFotos(modelo, fundos, token)
  const areas = areasDeImagem(modelo)
  const n = Number(quantidade)

  async function enviar(e: FormEvent) {
    e.preventDefault()
    if (!Number.isInteger(n) || n < 1 || n > 9999) return setFalha('A quantidade vai de 1 a 9999.')
    if (problemas(modelo, escolhas).length > 0) return setFalha('Ajuste as opções antes de enviar.')
    const linhas = mudancas(modelo, item, antes, { escolhas, quantidade: n, textos, fundos })
    if (recado.trim()) linhas.push(`Recado: ${recado.trim()}`)
    if (linhas.length === 0) return setFalha('Mude alguma coisa antes de enviar.')
    const posicao = pedido.itens.findIndex((i) => i.id === item.id) + 1
    const descricao = [`Alterar o item ${posicao} (${item.modelo}):`, ...linhas].join('\n')
    if (descricao.length > MAXIMO) return setFalha(`O pedido de alteração passa de ${MAXIMO} letras. Encurte o recado ou os textos.`)
    const arquivos = (['frente', 'verso'] as const).flatMap((face) => {
      const novo = fundos[face]?.arquivoId
      return novo && novo !== antes.fundos[face]?.arquivoId ? [novo] : []
    })
    setEnviando(true)
    setFalha('')
    try {
      const t = await token()
      try {
        await chamar<Solicitacao>(t, 'POST', `/api/v1/pedidos/${pedido.id}/solicitacoes`, { descricao, versao, arquivos })
      } catch (erro) {
        // 409: o pedido mudou. Lê a versão nova e deixa a montagem na tela para conferir e mandar de novo.
        if (erro instanceof ErroDaApi && erro.status === 409) setVersao(Number((await chamar<Pedido>(t, 'GET', `/api/v1/pedidos/${pedido.id}`)).versao))
        throw erro
      }
      void navegar(`/meus-pedidos/${pedido.id}`, { state: { aviso: 'Pedido de alteração enviado à papelaria.' } })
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
        <p>Item de hoje: {item.quantidade} x {item.modelo}, {emReais(item.precoUnitario)} cada. Mude o que quiser; a papelaria responde.</p>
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
        <div className="campo">
          <label htmlFor="recado">Recado para a papelaria</label>
          <textarea id="recado" rows={3} maxLength={MAXIMO} value={recado} onChange={(e) => setRecado(e.target.value)} />
        </div>
        <Medidas modelo={modelo} escolhas={escolhas} />
        <Preco modelo={modelo} escolhas={escolhas} quantidade={n || 0} />
        <p className="dica">Preço pelo catálogo de hoje. O que vale é a proposta da papelaria.</p>
        {falha && <p role="alert" className="caixa-erro">{falha}</p>}
        <div className="acoes salvar">
          <button type="submit" disabled={enviando}>Enviar à papelaria</button>
        </div>
      </div>
    </form>
  )
}
