import { useEffect, useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { Link, useNavigate, useParams } from 'react-router'
import { buscarTodos, chamar, type ItemEntrada, type Modelo, type ModeloResumo, type Papel, type Pedido } from '../api/cliente'
import { Campo } from '../componentes/Campo'
import { Espera } from '../componentes/Consulta'
import { Gerais } from '../componentes/Gerais'
import { useConsulta } from '../componentes/useConsulta'
import { useEnvio } from '../componentes/useEnvio'
import { emReais, lerNumero } from '../numeros'
import { Opcoes } from '../personalizador/Opcoes'
import { medidas, montarPeca } from '../personalizador/peca'
import { escolhasIniciais, marcar, preco, problemas, selecionadas, type Escolhas } from '../personalizador/regras'
import { Visor } from '../personalizador/Visor'
import { paraEntrada, type Item } from './itens'

/** A montagem ainda não salva fica no aparelho, para voltar se a conexão ou a página cair (CA14). */
type Montagem = { modeloId: string; quantidade: string; diferente: string; escolhas: Escolhas | null }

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
  const [mexeu, setMexeu] = useState(guardada !== null)
  const modelos = useConsulta('modelos publicados', async (t, sinal) => (item ? [] : (await buscarTodos<ModeloResumo>(t, '/api/v1/modelos', sinal)).filter((m) => m.publicado)))
  const catalogo = useConsulta(`modelo ${modeloId}`, async (t, sinal) => {
    if (!modeloId) return null
    const modelo = await chamar<Modelo>(t, 'GET', `/api/v1/modelos/${modeloId}`, undefined, sinal)
    const papel = await chamar<Papel>(t, 'GET', `/api/v1/papeis/${modelo.papelId}`, undefined, sinal)
    return { modelo, folhaMm: Number(papel.espessuraFolhaMm) }
  })
  const { enviando, gerais, conflito, setConflito, salvar } = useEnvio(form)
  const modelo = catalogo.dados?.modelo

  // O item já salvo guarda as escolhas pelo código da parte; a tela trabalha pelo id.
  const doItem = item && modelo && Object.fromEntries(item.opcoes.flatMap((o) => {
    const parte = modelo.partes.find((p) => p.codigo === o.parteCodigo)
    return parte ? [[parte.id, o.opcaoId]] : []
  }))
  const atuais = modelo ? escolhasIniciais(modelo, escolhas ?? doItem) : null

  useEffect(() => {
    if (mexeu || form.formState.isDirty) localStorage.setItem(chave, JSON.stringify({ modeloId, quantidade, diferente, escolhas }))
  }, [mexeu, form.formState.isDirty, chave, modeloId, quantidade, diferente, escolhas])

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
      const itens = item ? pedido.itens.map((i) => (i.id === item.id ? novo : paraEntrada(i))) : [...pedido.itens.map(paraEntrada), novo]
      await chamar<Pedido>(token, 'PUT', `/api/v1/pedidos/${pedido.id}/itens`, { versao: pedido.versao, itens })
      localStorage.removeItem(chave)
      const foco = item ? pedido.itens.indexOf(item) : pedido.itens.length
      void navegar(`/pedidos/${pedido.id}`, { state: { aviso: item ? 'Item salvo.' : 'Item adicionado.', foco } })
    },
  )
  const erros = form.formState.errors

  return (
    <form onSubmit={(e) => void enviar(e)} noValidate className="personalizador">
      {modelo && atuais && <Previa modelo={modelo} folhaMm={catalogo.dados!.folhaMm} escolhas={atuais} />}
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
                registro={form.register('modeloId', { onChange: () => setEscolhas(null) })}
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
        {/* Sempre na página, para o leitor de tela anunciar o que mudar. */}
        <div role="status" className={aviso ? 'aviso-escolha' : undefined}>{aviso}</div>
        <Campo campo={{ nome: 'quantidade', rotulo: 'Quantidade', obrigatorio: true, inputMode: 'numeric', maxLength: 4 }} registro={form.register('quantidade')} erro={erros.quantidade} />
        <Campo campo={{ nome: 'diferente', rotulo: 'Quero algo diferente', tipo: 'area', maxLength: 1000, dica: 'O que a pessoa pediu e não está nas opções.' }} registro={form.register('diferente')} />
        {modelo && atuais && <Medidas modelo={modelo} folhaMm={catalogo.dados!.folhaMm} escolhas={atuais} />}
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

function Previa({ modelo, folhaMm, escolhas }: { modelo: Modelo; folhaMm: number; escolhas: Escolhas }) {
  const tem = selecionadas(modelo, escolhas)
  return (
    <section className="previa" aria-label="Prévia">
      <Visor peca={montarPeca(modelo, folhaMm, tem)} descricao={`Prévia de ${modelo.nome}. ${tem.map((s) => `${s.parte.nome}: ${s.opcao.nome}`).join('; ')}.`} />
    </section>
  )
}

/** Medidas que saem das escolhas; a ficha usa as que o servidor calcula. */
function Medidas({ modelo, folhaMm, escolhas }: { modelo: Modelo; folhaMm: number; escolhas: Escolhas }) {
  const peca = montarPeca(modelo, folhaMm, selecionadas(modelo, escolhas))
  const m = medidas(peca)
  const numero = (v: number) => v.toLocaleString('pt-BR', { maximumFractionDigits: 1 })
  return (
    <p className="dica">
      Grossura: {numero(m.grossura)} mm{peca.elastico && `. Elástico: corte de cerca de ${numero(m.corteElastico / 10)} cm`}. Cores e brilho mudam na peça impressa.
    </p>
  )
}

function Preco({ modelo, escolhas, quantidade }: { modelo: Modelo; escolhas: Escolhas; quantidade: number }) {
  const p = preco(modelo, escolhas)
  return (
    <section className="bloco preco" aria-label="Preço">
      <p>Preço base: {emReais(p.base)}</p>
      {p.acrescimos.map((a) => (
        <p key={a.nome}>{a.nome}: +{emReais(a.valor)}</p>
      ))}
      {p.descontos.map((a) => (
        <p key={a.nome} className="desconto">Desconto ({a.nome}): {emReais(a.valor)}</p>
      ))}
      <p className="total">Preço unitário: {emReais(p.unitario)}</p>
      {quantidade > 1 && <p>Total do item ({quantidade}): {emReais(p.unitario * quantidade)}</p>}
    </section>
  )
}
