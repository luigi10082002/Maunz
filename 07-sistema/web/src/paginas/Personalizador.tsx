import { useEffect, useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { Link, useNavigate, useParams } from 'react-router'
import { buscarTodos, chamar, ErroDaApi, type ItemEntrada, type Modelo, type ModeloResumo, type Pedido } from '../api/cliente'
import { Campo } from '../componentes/Campo'
import { Espera } from '../componentes/Consulta'
import { Gerais } from '../componentes/Gerais'
import { useConsulta } from '../componentes/useConsulta'
import { useEnvio } from '../componentes/useEnvio'
import { emReais, lerNumero } from '../numeros'
import { EditorTextos } from '../personalizador/EditorTextos'
import { FotoDeFundo } from '../personalizador/FotoDeFundo'
import { areasDeImagem, lerFundos, type Fundos } from '../personalizador/fotos'
import { useFotos } from '../personalizador/usarFotos'
import { useSessao } from '../sessao'
import { montarPeca } from '../personalizador/peca'
import { Medidas, Preco, Previa } from '../personalizador/Blocos'
import { Opcoes } from '../personalizador/Opcoes'
import { escolhasIniciais, marcar, problemas, selecionadas, type Escolhas } from '../personalizador/regras'
import { daApi, errosDosTextos, type ErroDeTexto, type Texto } from '../personalizador/textos'
import { conjuntoDe, textosParaApi, useTextos } from '../personalizador/usarTextos'
import { paraEntrada, type Item } from './itens'

/** A montagem ainda não salva fica no aparelho, para voltar se a conexão ou a página cair (CA14). */
type Montagem = { modeloId: string; quantidade: string; diferente: string; escolhas: Escolhas | null; textos?: Texto[] | null; fundos?: Fundos | null }

function lerGuardada(chave: string): Montagem | null {
  try {
    return JSON.parse(localStorage.getItem(chave) ?? 'null')
  } catch {
    return null
  }
}

export function Personalizador() {
  const { id, itemId } = useParams()
  const { dados, erro, repetir } = useConsulta(`pedido ${id} item ${itemId}`, (t, sinal) => chamar<Pedido>(t, 'GET', `/api/v1/pedidos/${id}`, undefined, sinal))
  const item = dados?.itens.find((i) => i.id === itemId)
  const titulo = itemId ? 'Personalizar item' : 'Adicionar item'
  useEffect(() => {
    document.title = `${titulo} - Maunz`
  }, [titulo])
  return (
    <>
      <Link className="voltar" to={`/pedidos/${id}`}>Voltar para o pedido</Link>
      <h1>{dados ? `${titulo} - Pedido ${dados.numero}` : titulo}</h1>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {dados && dados.situacao !== 'rascunho' && <p>Só rascunho pode ter os itens trocados.</p>}
      {dados?.situacao === 'rascunho' && itemId && (!item || !item.modeloDisponivel) && <p>Este item não está mais disponível para personalizar.</p>}
      {dados?.situacao === 'rascunho' && (!itemId || item?.modeloDisponivel) && <Editor key={dados.versao} pedido={dados} item={item} recarregar={repetir} />}
    </>
  )
}

function Editor({ pedido, item, recarregar }: { pedido: Pedido; item?: Item; recarregar: () => void }) {
  const navegar = useNavigate()
  const chave = `maunz:montagem:${pedido.id}:${item?.id ?? 'novo'}`
  const [guardada] = useState(() => lerGuardada(chave))
  const form = useForm({
    defaultValues: {
      modeloId: item?.modeloId ?? guardada?.modeloId ?? '',
      quantidade: guardada?.quantidade ?? String(item?.quantidade ?? 1),
      diferente: guardada?.diferente ?? item?.personalizacao.queroAlgoDiferente ?? '',
    },
  })
  const [modeloId, quantidade, diferente] = useWatch({ control: form.control, name: ['modeloId', 'quantidade', 'diferente'] })
  const [escolhas, setEscolhas] = useState<Escolhas | null>(guardada?.escolhas ?? null)
  const [aviso, setAviso] = useState('')
  // Nulo enquanto ninguém mexeu: valem os textos gravados no item.
  const [textosMexidos, setTextos] = useState<Texto[] | null>(guardada?.textos ?? null)
  const [errosDeTexto, setErrosDeTexto] = useState<ErroDeTexto[]>([])
  const [gravados] = useState(() => daApi(item?.personalizacao.itens))
  const textos = textosMexidos ?? gravados
  // Como nos textos: nulo enquanto ninguém mexeu nas fotos.
  const [fundosMexidos, setFundos] = useState<Fundos | null>(guardada?.fundos ?? null)
  const [fundosGravados] = useState(() => lerFundos(item?.personalizacao.fundos))
  const fundos = fundosMexidos ?? fundosGravados
  const { token } = useSessao()
  const [mexeu, setMexeu] = useState(guardada !== null)
  const modelos = useConsulta('modelos publicados', async (t, sinal) => (item ? [] : (await buscarTodos<ModeloResumo>(t, '/api/v1/modelos', sinal)).filter((m) => m.publicado)))
  const catalogo = useConsulta(`modelo ${modeloId}`, async (t, sinal) => {
    if (!modeloId) return null
    return chamar<Modelo>(t, 'GET', `/api/v1/modelos/${modeloId}`, undefined, sinal)
  })
  const { enviando, gerais, conflito, setConflito, salvar } = useEnvio(form)
  const modelo = catalogo.dados ?? undefined

  // O item já salvo guarda as escolhas pelo código da parte; a tela trabalha pelo id.
  const doItem = item && modelo && Object.fromEntries(item.opcoes.flatMap((o) => {
    const parte = modelo.partes.find((p) => p.codigo === o.parteCodigo)
    return parte ? [[parte.id, o.opcaoId]] : []
  }))
  const atuais = modelo ? escolhasIniciais(modelo, escolhas ?? doItem) : null
  const { blocos, falhou } = useTextos(modelo, atuais, textos)
  const { naArte, erros: errosDeFoto } = useFotos(modelo, fundos, token)

  useEffect(() => {
    if (mexeu || form.formState.isDirty) localStorage.setItem(chave, JSON.stringify({ modeloId, quantidade, diferente, escolhas, textos: textosMexidos, fundos: fundosMexidos }))
  }, [mexeu, form.formState.isDirty, chave, modeloId, quantidade, diferente, escolhas, textosMexidos, fundosMexidos])

  const comecarDeNovo = () => {
    localStorage.removeItem(chave)
    recarregar()
  }

  const enviar = salvar(
    (v, falha) => {
      if (!v.modeloId) falha('modeloId', 'Escolha o modelo.')
      const n = lerNumero(v.quantidade, 0)
      if (!n || n < 1 || n > 9999) falha('quantidade', 'Use um número de 1 a 9999.')
      const novo: ItemEntrada = {
        id: item?.id,
        modeloId: v.modeloId,
        quantidade: n ?? 0,
        opcoes: Object.values(atuais ?? {}).filter(Boolean),
        personalizacao: { queroAlgoDiferente: v.diferente.trim() || null },
      }
      return novo
    },
    async (token, novo) => {
      setErrosDeTexto([])
      let ids: string[] = []
      // A caixa e o centro de cada texto são medidos de novo com as escolhas de agora.
      if (modelo && atuais && (textosMexidos || textos.length > 0)) {
        const enviados = await textosParaApi(modelo, atuais, textos)
        ids = enviados.ids
        novo.personalizacao = { ...novo.personalizacao, itens: enviados.itens }
      }
      // Sem mexer, as fotos não vão: o servidor mantém as gravadas.
      if (fundosMexidos) novo.personalizacao = { ...novo.personalizacao, fundos: fundosMexidos }
      const itens = item ? pedido.itens.map((i) => (i.id === item.id ? novo : paraEntrada(i))) : [...pedido.itens.map(paraEntrada), novo]
      try {
        await chamar<Pedido>(token, 'PUT', `/api/v1/pedidos/${pedido.id}/itens`, { versao: pedido.versao, itens })
      } catch (erro) {
        const dosTextos = erro instanceof ErroDaApi ? errosDosTextos(erro.erros, ids, item ? pedido.itens.indexOf(item) : pedido.itens.length) : []
        setErrosDeTexto(dosTextos)
        // Os dos textos aparecem no editor; os demais seguem o caminho de sempre.
        if (dosTextos.length > 0) throw new ErroDaApi(422, 'Confira os textos da capa.')
        throw erro
      }
      localStorage.removeItem(chave)
      const foco = item ? pedido.itens.indexOf(item) : pedido.itens.length
      void navegar(`/pedidos/${pedido.id}`, { state: { aviso: item ? 'Item salvo.' : 'Item adicionado.', foco } })
    },
  )
  const erros = form.formState.errors

  return (
    <form onSubmit={(e) => void enviar(e)} noValidate className="personalizador">
      {modelo && atuais && (
        <section className="previa" aria-label="Prévia">
          <Previa modelo={modelo} escolhas={atuais} textos={blocos} fundos={naArte} />
        </section>
      )}
      <div className="escolhas">
        {conflito && (
          <div role="alert" className="caixa-erro">
            <p>Este pedido mudou desde que você o abriu.</p>
            <button type="button" onClick={() => { setConflito(false); recarregar() }}>Recarregar o pedido</button>
          </div>
        )}
        <Gerais mensagens={gerais} />
        {guardada && (
          <p role="status" className="aviso-ok">
            Recuperamos o que você tinha montado. <button type="button" className="secundario" onClick={comecarDeNovo}>Começar de novo</button>
          </p>
        )}
        {item?.motivo && <div className="caixa-erro"><p>{item.motivo}</p></div>}
        {item ? (
          <p>Modelo: <strong>{item.modelo}</strong></p>
        ) : (
          <>
            {!modelos.dados && <Espera erro={modelos.erro} repetir={modelos.repetir} />}
            {modelos.dados?.length === 0 && <p>Nenhum modelo publicado. Publique um em <Link to="/modelos">Modelos</Link>.</p>}
            {modelos.dados && modelos.dados.length > 0 && (
              <Campo
                campo={{ nome: 'modeloId', rotulo: 'Modelo', tipo: 'lista', obrigatorio: true, opcoes: [{ valor: '', texto: 'Escolha o modelo' }, ...modelos.dados.map((m) => ({ valor: m.id, texto: `${m.nome} - ${emReais(m.precoBase)}` }))] }}
                registro={form.register('modeloId', { onChange: () => { setEscolhas(null); setTextos(null); setFundos(null); setErrosDeTexto([]) } })}
                erro={erros.modeloId}
              />
            )}
          </>
        )}
        {modeloId && !modelo && <Espera erro={catalogo.erro} repetir={catalogo.repetir} />}
        {modelo && atuais && (
          <>
            <Opcoes
              modelo={modelo}
              escolhas={atuais}
              fotoNasDuas={!!(fundos.frente && fundos.verso)}
              aoRecusar={setAviso}
              aoMarcar={(parteId, opcaoId) => {
                const depois = marcar(modelo, atuais, parteId, opcaoId)
                setEscolhas(depois.escolhas)
                setAviso(depois.aviso)
                setMexeu(true)
              }}
            />
            {problemas(modelo, atuais).map((m) => (
              <p key={m} role="alert" className="caixa-erro">{m}</p>
            ))}
          </>
        )}
        {/* Sempre na página, para o leitor de tela anunciar o que mudar; sem role="status", que não fica vazio (#29). */}
        <div aria-live="polite" className={aviso ? 'aviso-escolha' : undefined}>{aviso}</div>
        {modelo && atuais && (
          <>
            <FotoDeFundo areas={areasDeImagem(modelo)} fundos={fundos} erros={errosDeFoto} token={token} aoMudar={(novos) => { setFundos(novos); setMexeu(true) }} />
            <h2>Textos da capa</h2>
            <EditorTextos
              conjunto={conjuntoDe(modelo, atuais, textos)}
              peca={{ ...montarPeca(modelo, Number(modelo.papel.espessuraFolhaMm), selecionadas(modelo, atuais)), fundos: naArte }}
              erros={errosDeTexto}
              aoMudar={(novos) => { setTextos(novos); setErrosDeTexto([]); setMexeu(true) }}
            />
          </>
        )}
        {falhou && <p role="alert" className="caixa-erro">Não deu para carregar as letras dos textos. Recarregue a página.</p>}
        <Campo campo={{ nome: 'quantidade', rotulo: 'Quantidade', obrigatorio: true, inputMode: 'numeric', maxLength: 4 }} registro={form.register('quantidade')} erro={erros.quantidade} />
        <Campo campo={{ nome: 'diferente', rotulo: 'Quero algo diferente', tipo: 'area', maxLength: 1000, dica: 'O que a pessoa pediu e não está nas opções.' }} registro={form.register('diferente')} />
        {modelo && atuais && <Medidas modelo={modelo} escolhas={atuais} />}
        {modelo && atuais && <Preco modelo={modelo} escolhas={atuais} quantidade={lerNumero(quantidade, 0) || 0} />}
        <div className="acoes salvar">
          <button type="submit" disabled={enviando || (modeloId !== '' && !modelo)}>
            {item ? 'Salvar opções' : 'Adicionar item'}
          </button>
        </div>
      </div>
    </form>
  )
}
