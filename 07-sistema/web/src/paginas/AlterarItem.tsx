// Pedir alteração pelo personalizador: parte da versão atual e manda à papelaria o que mudou (UC09).
import { useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { chamar, ErroDaApi, type ItemEntrada, type Modelo, type Pedido, type Solicitacao } from '../api/cliente'
import { Espera } from '../componentes/Consulta'
import { useConsulta } from '../componentes/useConsulta'
import { emReais } from '../numeros'
import type { Estado } from '../personalizador/alteracao'
import { EditorDaPeca } from '../personalizador/EditorDaPeca'
import { mudancas } from '../personalizador/mudancas'
import { useSessao } from '../sessao'
import { paraEntrada } from './itens'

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
  const [recado, setRecado] = useState('')
  const [versao, setVersao] = useState(Number(pedido.versao))
  const [inicial] = useState(() => paraEntrada(item))

  async function enviar(novo: ItemEntrada, antes: Estado, depois: Estado) {
    const linhas = mudancas(modelo, item, antes, depois)
    if (recado.trim()) linhas.push(`Recado: ${recado.trim()}`)
    if (linhas.length === 0) return 'Mude alguma coisa antes de enviar.'
    const posicao = pedido.itens.findIndex((i) => i.id === item.id) + 1
    const descricao = [`Alterar o item ${posicao} (${item.modelo}):`, ...linhas].join('\n')
    if (descricao.length > MAXIMO) return `O pedido de alteração passa de ${MAXIMO} letras. Encurte o recado ou os textos.`
    const arquivos = (['frente', 'verso'] as const).flatMap((face) => {
      const foto = depois.fundos[face]?.arquivoId
      return foto && foto !== antes.fundos[face]?.arquivoId ? [foto] : []
    })
    // Só o recado mudou: vai só o texto, sem peça para a papelaria recalcular.
    const itens = linhas.length === 1 && recado.trim() ? undefined : pedido.itens.map((i) => (i.id === item.id ? novo : paraEntrada(i)))
    const t = await token()
    try {
      await chamar<Solicitacao>(t, 'POST', `/api/v1/pedidos/${pedido.id}/solicitacoes`, { descricao, versao, arquivos, itens })
    } catch (erro) {
      // 409: o pedido mudou. Lê a versão nova e deixa a montagem na tela para conferir e mandar de novo.
      if (erro instanceof ErroDaApi && erro.status === 409) setVersao(Number((await chamar<Pedido>(t, 'GET', `/api/v1/pedidos/${pedido.id}`)).versao))
      throw erro
    }
    void navegar(`/meus-pedidos/${pedido.id}`, { state: { aviso: 'Pedido de alteração enviado à papelaria.' } })
  }

  return (
    <EditorDaPeca
      modelo={modelo}
      inicial={inicial}
      removidas={item.fotosRemovidas}
      intro={<p>Item de hoje: {item.quantidade} x {item.modelo}, {emReais(item.precoUnitario)} cada. Mude o que quiser; a papelaria responde.</p>}
      botao="Enviar à papelaria"
      aoEnviar={enviar}
    >
      <div className="campo">
        <label htmlFor="recado">Recado para a papelaria</label>
        <textarea id="recado" rows={3} maxLength={MAXIMO} value={recado} onChange={(e) => setRecado(e.target.value)} />
      </div>
    </EditorDaPeca>
  )
}
