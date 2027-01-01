import { useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { chamar, ErroDaApi, type Cobrancas, type Comentario, type FormaAceita, type Modelo, type Pedido, type Solicitacao, type Termos } from '../api/cliente'
import { Botao } from '../componentes/Botao'
import { Espera } from '../componentes/Consulta'
import { DadosDoItem } from '../componentes/DadosDoItem'
import { SeloSituacao } from '../componentes/SeloSituacao'
import { proximoPasso } from '../componentes/situacoes'
import { useConsulta } from '../componentes/useConsulta'
import { emReais } from '../numeros'
import { Previa } from '../personalizador/Blocos'
import { lerFundos } from '../personalizador/fotos'
import { escolhasIniciais } from '../personalizador/regras'
import { daApi } from '../personalizador/textos'
import { useFotos } from '../personalizador/usarFotos'
import { useTextos } from '../personalizador/usarTextos'
import { useSessao } from '../sessao'
import { PedirMudanca, SolicitacaoAberta, UltimaResposta, type Digitado } from './Mudancas'
import { ResumoEnvio } from './ResumoEnvio'

type Item = Pedido['itens'][number]

const MAXIMO_DO_COMENTARIO = 1000

/** A data sem hora ("2027-01-20"), sem passar pelo fuso do aparelho. */
const dia = (data: string) => data.split('-').reverse().join('/')

const mensagem = (erro: unknown) => (erro instanceof ErroDaApi ? erro.message : 'Algo deu errado. Tente de novo.')

/** O pedido do cliente: o rascunho confere e envia; o enviado acompanha (CA237). Nada de custo nem dado interno. */
export function MeuPedido() {
  const { id = '' } = useParams()
  const navegar = useNavigate()
  const { dados, erro, repetir } = useConsulta(`meu pedido ${id}`, (t, sinal) => chamar<Pedido>(t, 'GET', `/api/v1/pedidos/${id}`, undefined, sinal))
  // Fica aqui para valer depois de reler o pedido (409): o recado e o que já foi digitado.
  const [aviso, setAviso] = useState<string>((useLocation().state as { aviso?: string } | null)?.aviso ?? '')
  const [digitado, setDigitado] = useState<Digitado>({ diferente: '', motivo: '' })
  const mudou = (recado: string) => {
    setAviso(recado)
    repetir()
  }
  const titulo = !dados ? 'Pedido' : dados.situacao === 'rascunho' ? 'Conferir e enviar' : `Pedido ${dados.numero}`
  useEffect(() => {
    document.title = `${titulo} - Maunz`
  }, [titulo])

  return (
    <>
      <Link className="voltar" to="/meus-pedidos">Voltar para meus pedidos</Link>
      <h1>{titulo}</h1>
      <div aria-live="polite" className={aviso ? 'aviso-ok' : undefined}>{aviso}</div>
      {!dados && (erro?.status === 404 ? <p>Não encontramos este pedido.</p> : <Espera erro={erro} repetir={repetir} />)}
      {dados?.situacao === 'rascunho' && (
        <>
          {dados.devolucao && (
            <div className="caixa-erro">
              <p>{proximoPasso(dados.situacao, dados.devolucao)}</p>
              <p className="texto-livre">Comentário da papelaria: {dados.devolucao}</p>
            </div>
          )}
          <ResumoEnvio id={id} aoEnviar={(numero) => void navegar('/meus-pedidos', { state: { aviso: `Pedido ${numero} enviado à papelaria.` } })} />
          {dados.devolucao && <Conversa id={id} />}
        </>
      )}
      {dados && dados.situacao !== 'rascunho' && <Acompanhamento pedido={dados} digitado={digitado} anotar={setDigitado} mudou={mudou} />}
    </>
  )
}

function Acompanhamento({ pedido, digitado, anotar, mudou }: { pedido: Pedido; digitado: Digitado; anotar: (d: Digitado) => void; mudou: (recado: string) => void }) {
  const { dados, erro, repetir } = useConsulta(`solicitações ${pedido.id}`, (t, sinal) => chamar<Solicitacao[]>(t, 'GET', `/api/v1/pedidos/${pedido.id}/solicitacoes`, undefined, sinal))
  const aberta = dados?.find((s) => s.situacao === 'pendente' || s.situacao === 'aguardando_cliente')
  // O aceite das regras sobe a versão do pedido: as mudanças seguintes usam a nova, sem recarregar a tela.
  const { token } = useSessao()
  const [versao, setVersao] = useState(pedido.versao)
  async function reler() {
    setVersao((await chamar<Pedido>(await token(), 'GET', `/api/v1/pedidos/${pedido.id}`)).versao)
  }
  return (
    <>
      <SeloSituacao situacao={pedido.situacao} />
      <p className="proximo-passo">{proximoPasso(pedido.situacao)}</p>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {aberta && <SolicitacaoAberta key={aberta.id} pedido={pedido} solicitacao={aberta} mudou={mudou} />}
      {dados && !aberta && <UltimaResposta solicitacao={dados[0]} />}
      <Pecas itens={pedido.itens} total={pedido.total} />
      <Pagamento id={pedido.id} cancelado={pedido.situacao === 'cancelado'} />
      <TermosDoPedido id={pedido.id} situacao={pedido.situacao} aoAceitar={reler} />
      {dados && !aberta && <PedirMudanca pedido={{ ...pedido, versao }} digitado={digitado} anotar={anotar} mudou={mudou} />}
      <Conversa id={pedido.id} />
    </>
  )
}

/** Um 3D por vez, o do item escolhido. */
function Pecas({ itens, total }: { itens: Item[]; total: Pedido['total'] }) {
  const [escolhido, setEscolhido] = useState(0)
  const item = itens[escolhido]
  return (
    <section aria-labelledby="titulo-pecas">
      <h2 id="titulo-pecas">O que você pediu</h2>
      {item && (
        <QuandoAparecer>
          <Peca3d key={item.id} item={item} />
        </QuandoAparecer>
      )}
      <ul className="cartoes" aria-label="Itens do pedido">
        {itens.map((i, n) => (
          <li key={i.id} className="cartao">
            <DadosDoItem item={i} />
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

function PecaPronta({ modelo, item }: { modelo: Modelo; item: Item }) {
  const { token } = useSessao()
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
      {item.fotosRemovidas.length > 0 && <p className="dica">A foto já foi apagada no prazo de guarda.</p>}
      {Object.keys(erros).length > 0 && <p className="dica">Não deu para carregar a foto.</p>}
    </>
  )
}

/** Valores, vencimentos e formas aceitas. O pagamento é fora do sistema: nada aqui cobra. */
function Pagamento({ id, cancelado }: { id: string; cancelado: boolean }) {
  const { dados, erro, repetir } = useConsulta(`cobranças ${id}`, async (t, sinal) => ({
    conta: await chamar<Cobrancas>(t, 'GET', `/api/v1/pedidos/${id}/cobrancas`, undefined, sinal),
    formas: await chamar<FormaAceita[]>(t, 'GET', '/api/v1/formas-pagamento/aceitas', undefined, sinal),
  }))
  if (!dados) return <Espera erro={erro} repetir={repetir} />
  const { conta, formas } = dados
  const ativas = conta.cobrancas.filter((c) => !c.cancelada)
  return (
    <section aria-labelledby="titulo-pagamento">
      <h2 id="titulo-pagamento">Pagamento e entrega</h2>
      {!cancelado && (
        <p>
          Entrega prevista: <strong>{conta.entregaPrevista ? dia(conta.entregaPrevista) : 'ainda sem data'}</strong>
          {conta.entregaPrevista && '. Pode ser remarcada.'}
        </p>
      )}
      {ativas.length === 0 && <p>{cancelado ? 'Não há cobranças em aberto.' : 'Sinal e saldo aparecem quando a papelaria aceitar o pedido.'}</p>}
      {ativas.length > 0 && (
        <>
          <dl className="valores">
            {ativas.map((c) => (
              <div key={c.id} className="cobranca">
                <dt>
                  {c.tipo === 'sinal' ? 'Sinal' : 'Saldo'}
                  <span className="dica">{c.vencimento ? `vence em ${dia(c.vencimento)}` : c.tipo === 'sinal' ? 'antes da produção' : 'na entrega'}</span>
                </dt>
                <dd>{emReais(c.valor)}</dd>
              </div>
            ))}
            <dt>Já pago</dt>
            <dd>{emReais(conta.recebido)}</dd>
            <dt className="total">Falta pagar</dt>
            <dd className="total">{emReais(conta.aPagar)}</dd>
          </dl>
          {!cancelado && (
            <p>
              Pague direto à papelaria; o site não cobra.{' '}
              {formas.length > 0 && `Formas aceitas: ${formas.map((f) => (Number(f.maximoParcelas) > 1 ? `${f.nome} (até ${f.maximoParcelas}x)` : f.nome)).join(', ')}.`}
            </p>
          )}
        </>
      )}
    </section>
  )
}

function TermosDoPedido({ id, situacao, aoAceitar }: { id: string; situacao: string; aoAceitar: () => Promise<void> }) {
  const { token } = useSessao()
  const { dados, erro, repetir } = useConsulta(`termos ${id}`, (t, sinal) => chamar<Termos>(t, 'GET', `/api/v1/pedidos/${id}/termos`, undefined, sinal))
  const [falha, setFalha] = useState('')
  const [enviando, setEnviando] = useState(false)
  if (!dados) return <Espera erro={erro} repetir={repetir} />
  // Depois do sinal o aceite que valeu fica; antes dele, regra nova pede novo aceite.
  const antesDoSinal = situacao === 'enviado' || situacao === 'aguardando_sinal'
  const pede = situacao !== 'cancelado' && (!dados.aceitoEm || (antesDoSinal && Number(dados.versaoAceita) !== Number(dados.versao)))

  async function aceitar(versao: number) {
    setEnviando(true)
    setFalha('')
    try {
      await chamar<Termos>(await token(), 'POST', `/api/v1/pedidos/${id}/termos/aceite`, { versao })
      await aoAceitar()
      repetir()
    } catch (e) {
      // As regras mudaram enquanto eram lidas: busca o texto novo.
      if (e instanceof ErroDaApi && e.status === 409) repetir()
      setFalha(mensagem(e))
    } finally {
      setEnviando(false)
    }
  }

  return (
    <section aria-labelledby="titulo-termos">
      <h2 id="titulo-termos">Regras de cancelamento</h2>
      <p className="texto-livre">{dados.texto || 'A papelaria ainda não cadastrou o texto das regras.'}</p>
      {dados.aceitoEm && !pede && <p className="aviso-ok">Você aceitou em {new Date(dados.aceitoEm).toLocaleDateString('pt-BR')}.</p>}
      {falha && <p role="alert" className="caixa-erro">{falha}</p>}
      {pede && <Botao disabled={enviando} onClick={() => void aceitar(Number(dados.versao))}>Aceitar as regras</Botao>}
    </section>
  )
}

/** A conversa com a papelaria. O texto sai sempre como texto, nunca como HTML. */
function Conversa({ id }: { id: string }) {
  const { token } = useSessao()
  const caminho = `/api/v1/pedidos/${id}/comentarios`
  const { dados, erro, repetir } = useConsulta(`comentários ${id}`, (t, sinal) => chamar<Comentario[]>(t, 'GET', caminho, undefined, sinal))
  const [novos, setNovos] = useState<Comentario[]>([])
  const [texto, setTexto] = useState('')
  const [falha, setFalha] = useState('')
  const [enviando, setEnviando] = useState(false)
  const todos = [...(dados ?? []), ...novos.filter((n) => !dados?.some((c) => c.id === n.id))]

  async function comentar(e: FormEvent) {
    e.preventDefault()
    if (!texto.trim()) return setFalha('Escreva o comentário.')
    setEnviando(true)
    setFalha('')
    try {
      const novo = await chamar<Comentario>(await token(), 'POST', caminho, { texto })
      setNovos((n) => [...n, novo])
      setTexto('')
    } catch (erroDoEnvio) {
      setFalha(mensagem(erroDoEnvio))
    } finally {
      setEnviando(false)
    }
  }

  return (
    <section aria-labelledby="titulo-conversa">
      <h2 id="titulo-conversa">Comentários</h2>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {dados && todos.length === 0 && <p>Nenhum comentário ainda.</p>}
      {todos.length > 0 && (
        <ul className="cartoes" aria-label="Comentários">
          {todos.map((c) => (
            <li key={c.id} className="cartao">
              <span className="dica">{c.autor}, {new Date(c.criadoEm).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' })}</span>
              <span className="texto-livre">{c.texto}</span>
            </li>
          ))}
        </ul>
      )}
      <form onSubmit={(e) => void comentar(e)} noValidate>
        <div className="campo">
          <label htmlFor="comentario">Escrever para a papelaria</label>
          <textarea id="comentario" rows={3} maxLength={MAXIMO_DO_COMENTARIO} value={texto} onChange={(e) => setTexto(e.target.value)} />
        </div>
        {falha && <p role="alert" className="caixa-erro">{falha}</p>}
        <button type="submit" className="secundario" disabled={enviando}>Enviar comentário</button>
      </form>
    </section>
  )
}
