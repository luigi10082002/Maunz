import { useCallback, useEffect, useRef, useState, type KeyboardEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { chamar, ErroDaApi, type ItemEntrada, type Modelo } from '../api/cliente'
import { entrar } from '../auth'
import { Botao } from '../componentes/Botao'
import { Espera } from '../componentes/Consulta'
import { useConsulta } from '../componentes/useConsulta'
import { emReais } from '../numeros'
import { Medidas, Preco, Previa } from '../personalizador/Blocos'
import { apagarMontagem, gravarRascunho, guardarMontagem, lerMontagem, type Montagem as Dados } from '../personalizador/montagem'
import { EditorTextos } from '../personalizador/EditorTextos'
import { FotoDeFundo, PrazoDasFotos } from '../personalizador/FotoDeFundo'
import { areasDeImagem, SEM_FUNDOS } from '../personalizador/fotos'
import { useFotos } from '../personalizador/usarFotos'
import { montarPeca } from '../personalizador/peca'
import { Opcoes } from '../personalizador/Opcoes'
import { escolhasIniciais, marcar, partesDoCliente, preco, problemas, selecionadas, type Parte } from '../personalizador/regras'
import { errosDosTextos, type ErroDeTexto, type Texto } from '../personalizador/textos'
import { conjuntoDe, textosParaApi, useTextos } from '../personalizador/usarTextos'
import { useSessaoOpcional } from '../sessao'
import { ResumoEnvio } from './ResumoEnvio'

/** Marca que o login foi pedido para salvar: ao voltar, o rascunho é gravado sem outro toque. */
const SALVAR = 'maunz:salvar'

const ETAPAS = [
  { id: 'capa', nome: 'Capa' },
  { id: 'textos', nome: 'Textos' },
  { id: 'miolo', nome: 'Miolo' },
  { id: 'extras', nome: 'Extras' },
  { id: 'resumo', nome: 'Resumo' },
] as const

type Etapa = (typeof ETAPAS)[number]['id']

const DA_CAPA = ['cor', 'capa', 'estampa', 'impressao', 'acabamento', 'glossy']
const DO_MIOLO = ['miolo', 'gramatura', 'pauta', 'wireo', 'wire-o']

const SEM_TEXTOS: Texto[] = []

/** Em que etapa o cliente escolhe a parte, pelo código; o que não for da capa nem do miolo é extra. */
function etapaDaParte(parte: Parte): Etapa {
  const codigo = parte.codigo.toLowerCase()
  return DA_CAPA.includes(codigo) ? 'capa' : DO_MIOLO.includes(codigo) ? 'miolo' : 'extras'
}

/** O personalizador do cliente: monta sem login e só pede a conta para salvar (CA231). */
export function Montagem() {
  const { id } = useParams()
  const { dados, erro, repetir } = useConsulta(`catálogo ${id}`, (_, sinal) => chamar<Modelo>('', 'GET', `/api/v1/modelos/${id}`, undefined, sinal))
  useEffect(() => {
    document.title = dados ? `${dados.nome} - Maunz` : 'Personalizar - Maunz'
  }, [dados])
  return (
    <>
      <Link className="voltar" to="/catalogo">Voltar para os modelos</Link>
      <h1>{dados?.nome ?? 'Personalizar'}</h1>
      {!dados && (erro?.status === 404 ? <p>Este modelo não está mais disponível.</p> : <Espera erro={erro} repetir={repetir} />)}
      {dados && <Montar key={dados.id} modelo={dados} />}
    </>
  )
}

function Montar({ modelo }: { modelo: Modelo }) {
  const sessao = useSessaoOpcional()
  const navegar = useNavigate()
  const [montagem, setMontagem] = useState(() => lerMontagem(modelo.id))
  const [aviso, setAviso] = useState('')
  const [falhas, setFalhas] = useState<string[]>([])
  const [salvo, setSalvo] = useState<{ id: string; numero: number; total: number; versao: number } | null>(null)
  const [enviando, setEnviando] = useState(false)
  const emEnvio = useRef(false)
  const [errosDeTexto, setErrosDeTexto] = useState<ErroDeTexto[]>([])
  const escolhas = escolhasIniciais(modelo, montagem.escolhas ?? undefined)
  const etapa = ETAPAS[montagem.etapa] ?? ETAPAS[0]
  const proxima = ETAPAS[montagem.etapa + 1]
  const quantidade = Number(montagem.quantidade)
  const quantidadeValida = Number.isInteger(quantidade) && quantidade >= 1 && quantidade <= 9999
  const ehCliente = sessao?.eu.papeis.includes('cliente') ?? false
  const textos = montagem.textos ?? SEM_TEXTOS
  const { blocos, falhou } = useTextos(modelo, escolhas, textos)
  const areasDaFoto = areasDeImagem(modelo)
  const fundos = montagem.fundos ?? SEM_FUNDOS
  const { naArte, erros: errosDeFoto } = useFotos(modelo, fundos, ehCliente ? sessao?.token : undefined)

  useEffect(() => guardarMontagem(modelo.id, montagem), [modelo.id, montagem])

  const mudar = (novo: Partial<Dados>) => {
    setMontagem((m) => ({ ...m, ...novo }))
    setSalvo(null)
    setFalhas([])
    setErrosDeTexto([])
  }
  const irEtapa = (n: number) => {
    setMontagem((m) => ({ ...m, etapa: n }))
    window.scrollTo({ top: 0 })
  }

  function teclaNasAbas(e: KeyboardEvent) {
    const passo = e.key === 'ArrowRight' ? 1 : e.key === 'ArrowLeft' ? -1 : 0
    if (!passo) return
    e.preventDefault()
    const n = (montagem.etapa + passo + ETAPAS.length) % ETAPAS.length
    setMontagem((m) => ({ ...m, etapa: n }))
    document.getElementById(`aba-${ETAPAS[n].id}`)?.focus()
  }

  async function salvar() {
    if (!quantidadeValida) return setFalhas(['A quantidade vai de 1 a 9999.'])
    if (!sessao) {
      guardarMontagem(modelo.id, montagem)
      sessionStorage.setItem(SALVAR, modelo.id)
      return entrar()
    }
    if (!ehCliente || emEnvio.current) return
    emEnvio.current = true
    setEnviando(true)
    setFalhas([])
    setErrosDeTexto([])
    let ids: string[] = []
    let indice = 0
    try {
      const enviados = await textosParaApi(modelo, escolhas, textos)
      ids = enviados.ids
      const item: ItemEntrada = {
        modeloId: modelo.id,
        quantidade,
        opcoes: Object.values(escolhas).filter(Boolean),
        // Sem nunca ter mexido nos textos, a lista não vai: o servidor mantém a gravada (RN139).
        personalizacao: { queroAlgoDiferente: montagem.diferente.trim() || null, ...(montagem.textos && { itens: enviados.itens }), ...(montagem.fundos && { fundos: montagem.fundos }) },
      }
      const { pedido, itemId } = await gravarRascunho(await sessao.token(), montagem, item, (i) => (indice = i))
      setMontagem((m) => ({ ...m, pedidoId: pedido.id, itemId }))
      setSalvo({ id: pedido.id, numero: Number(pedido.numero), total: Number(pedido.total), versao: Number(pedido.versao) })
    } catch (erro) {
      if (!(erro instanceof ErroDaApi)) setFalhas(['Algo deu errado. Tente de novo.'])
      else if (erro.status === 403) setFalhas(['Confirme seu e-mail para salvar. O que você montou continua guardado neste aparelho.'])
      else {
        const dosTextos = errosDosTextos(erro.erros, ids, indice)
        setErrosDeTexto(dosTextos)
        if (dosTextos.length > 0) setMontagem((m) => ({ ...m, etapa: ETAPAS.findIndex((e) => e.id === 'textos') }))
        setFalhas(Object.values(erro.erros).flat().length > 0 ? Object.values(erro.erros).flat() : [erro.message])
      }
    } finally {
      emEnvio.current = false
      setEnviando(false)
    }
  }

  // Voltou do login pedido pelo botão: grava uma vez (a marca sai antes, para não repetir).
  const aoVoltar = useRef(salvar)
  useEffect(() => {
    if (sessionStorage.getItem(SALVAR) !== modelo.id) return
    sessionStorage.removeItem(SALVAR)
    if (sessao) void aoVoltar.current()
  }, [modelo.id, sessao])

  function comecarDeNovo() {
    apagarMontagem(modelo.id)
    setMontagem(lerMontagem(modelo.id))
    setAviso('')
    setSalvo(null)
    window.scrollTo({ top: 0 })
  }

  // O mesmo objeto quando nada muda, para não redesenhar à toa.
  const totalNovo = useCallback((total: number) => setSalvo((s) => (s && s.total !== total ? { ...s, total } : s)), [])

  function enviado(numero: number) {
    apagarMontagem(modelo.id)
    void navegar('/meus-pedidos', { state: { aviso: `Pedido ${numero} enviado à papelaria.` } })
  }

  const temPartes = partesDoCliente(modelo).some((p) => etapaDaParte(p) === etapa.id)
  const incompativeis = problemas(modelo, escolhas)

  return (
    <div className="personalizador montagem">
      <section className="previa" aria-label="Prévia">
        <Previa modelo={modelo} escolhas={escolhas} textos={blocos} fundos={naArte} />
        <div className="etapas" role="tablist" aria-label="Etapas" onKeyDown={teclaNasAbas}>
          {ETAPAS.map((e, i) => (
            <button
              key={e.id}
              id={`aba-${e.id}`}
              type="button"
              className="secundario"
              role="tab"
              data-etapa={e.id}
              aria-selected={e.id === etapa.id}
              aria-controls="etapa"
              tabIndex={e.id === etapa.id ? 0 : -1}
              onClick={() => irEtapa(i)}
            >
              {e.nome}
            </button>
          ))}
        </div>
      </section>
      <div className="escolhas">
        <div id="etapa" role="tabpanel" aria-labelledby={`aba-${etapa.id}`}>
          {etapa.id !== 'resumo' && etapa.id !== 'textos' && (
            <>
              <Opcoes
                modelo={modelo}
                escolhas={escolhas}
                mostrar={(p) => etapaDaParte(p) === etapa.id}
                fotoNasDuas={!!(fundos.frente && fundos.verso)}
                aoRecusar={setAviso}
                aoMarcar={(parteId, opcaoId) => {
                  const depois = marcar(modelo, escolhas, parteId, opcaoId)
                  mudar({ escolhas: depois.escolhas })
                  setAviso(depois.aviso)
                }}
              />
              {!temPartes && <p>Este modelo não tem o que escolher nesta etapa.</p>}
            </>
          )}
          {etapa.id === 'capa' && areasDaFoto.length > 0 && (
            <>
              {!sessao && (
                <>
                  <h2>Foto de fundo</h2>
                  <PrazoDasFotos />
                  <Botao variante="secundario" onClick={() => { guardarMontagem(modelo.id, montagem); void entrar() }}>Entrar para enviar foto</Botao>
                </>
              )}
              {sessao && !ehCliente && <p className="dica">Só a conta de cliente envia foto por aqui. A equipe envia em Pedidos.</p>}
              {sessao && ehCliente && <FotoDeFundo areas={areasDaFoto} fundos={fundos} erros={errosDeFoto} token={sessao.token} aoMudar={(novos) => mudar({ fundos: novos })} />}
            </>
          )}
          {etapa.id === 'textos' && (
            <EditorTextos
              conjunto={conjuntoDe(modelo, escolhas, textos)}
              peca={{ ...montarPeca(modelo, Number(modelo.papel.espessuraFolhaMm), selecionadas(modelo, escolhas)), fundos: naArte }}
              erros={errosDeTexto}
              aoMudar={(novos: Texto[]) => mudar({ textos: novos })}
            />
          )}
          {falhou && <p role="alert" className="caixa-erro">Não deu para carregar as letras dos textos. Recarregue a página.</p>}
          {etapa.id === 'resumo' && (
            <>
              {!salvo && <Preco modelo={modelo} escolhas={escolhas} quantidade={quantidadeValida ? quantidade : 0} />}
              <Medidas modelo={modelo} escolhas={escolhas} />
              <div className="campo">
                <label htmlFor="quantidade">Quantidade</label>
                <input id="quantidade" inputMode="numeric" maxLength={4} value={montagem.quantidade} aria-invalid={!quantidadeValida} onChange={(e) => mudar({ quantidade: e.target.value })} />
              </div>
              <div className="campo">
                <label htmlFor="diferente">Quero algo diferente</label>
                <textarea id="diferente" maxLength={1000} rows={3} value={montagem.diferente} onChange={(e) => mudar({ diferente: e.target.value })} />
              </div>
              <Botao variante="secundario" onClick={comecarDeNovo}>Começar de novo</Botao>
              {sessao && !ehCliente && <p>Só a conta de cliente salva por aqui. A equipe lança o pedido em Pedidos.</p>}
            </>
          )}
        </div>
        {/* Sempre na página, para o leitor de tela anunciar o que mudar; sem role="status", que não fica vazio (#29). */}
        <div aria-live="polite" className={aviso ? 'aviso-escolha' : undefined}>{aviso}</div>
        {incompativeis.map((m) => (
          <p key={m} role="alert" className="caixa-erro">{m}</p>
        ))}
        {falhas.length > 0 && (
          <div role="alert" className="caixa-erro">
            {falhas.map((f) => (
              <p key={f}>{f}</p>
            ))}
          </div>
        )}
        <div aria-live="polite">
          {salvo && <p className="aviso-ok">Rascunho salvo: pedido nº {salvo.numero}, total {emReais(salvo.total)}. Ele ainda não foi enviado à papelaria.</p>}
        </div>
        {salvo && etapa.id === 'resumo' && <ResumoEnvio key={`${salvo.id} ${salvo.versao}`} id={salvo.id} aoEnviar={enviado} aoTotal={totalNovo} />}
        <div className="acoes salvar">
          {proxima ? (
            <Botao onClick={() => irEtapa(montagem.etapa + 1)}>Continuar: {proxima.nome}</Botao>
          ) : (
            <Botao variante={salvo ? 'secundario' : 'principal'} disabled={enviando || incompativeis.length > 0 || (sessao !== null && !ehCliente)} onClick={() => void salvar()}>
              {sessao ? 'Salvar rascunho' : 'Entrar e salvar'}
            </Botao>
          )}
          <strong>{emReais(salvo ? salvo.total : preco(modelo, escolhas).unitario * (quantidadeValida ? quantidade : 1))}</strong>
        </div>
      </div>
    </div>
  )
}
