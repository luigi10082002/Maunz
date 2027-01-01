import { useEffect, useRef, useState, type KeyboardEvent } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { Link, useLocation, useParams, useSearchParams } from 'react-router'
import {
  buscarTodos, chamar, ErroDaApi, type Cobranca, type CobrancaNaLista, type Cobrancas, type DevolucaoRegistrada, type FormaPagamento,
  type Pagina, type Recebimento, type RecebimentoRegistrado,
} from '../api/cliente'
import { Aviso } from '../componentes/Aviso'
import { Botao } from '../componentes/Botao'
import { Campo } from '../componentes/Campo'
import { Espera } from '../componentes/Consulta'
import { Dialogo } from '../componentes/Dialogo'
import { DialogoConfirmacao } from '../componentes/DialogoConfirmacao'
import { Gerais } from '../componentes/Gerais'
import { nomeDaSituacao } from '../componentes/situacoes'
import type { Recado } from '../componentes/useAcaoNoPedido'
import { useConsulta } from '../componentes/useConsulta'
import { useEnvio, type Falha } from '../componentes/useEnvio'
import { avisoDeNumero, dia, emReais, lerNumero } from '../numeros'
import { podeAcessar, useSessao } from '../sessao'

const TAMANHO = 20
const FILTROS = { em_aberto: 'Em aberto', vencida: 'Vencidas', aberta: 'A vencer', paga: 'Pagas', cancelada: 'Canceladas', todas: 'Todas' }
const SITUACOES: Record<string, string> = { aberta: 'A vencer', vencida: 'Vencida', paga: 'Paga', cancelada: 'Cancelada' }
const CAUSAS: Record<string, string> = {
  excedente: 'Valor pago a mais',
  desistencia_antes_compra: 'Desistência antes da compra dos insumos',
  desistencia_depois_compra: 'Desistência depois da compra dos insumos',
}
const nomeDoTipo = (tipo: string) => (tipo === 'sinal' ? 'Sinal' : 'Saldo')
// A data do aparelho, só para o calendário; quem decide o que é futuro é o servidor.
const hoje = () => new Date().toLocaleDateString('en-CA')

function useTitulo(titulo: string) {
  useEffect(() => {
    document.title = `${titulo} - Maunz`
  }, [titulo])
}

export function ListaCobrancas() {
  useTitulo('Cobranças')
  const [params, setParams] = useSearchParams()
  const filtro = params.get('situacao') ?? 'em_aberto'
  const ate = params.get('vencimentoAte') ?? ''
  const pagina = Math.max(1, Number(params.get('pagina')) || 1)
  const { dados, erro, repetir } = useConsulta(`cobranças ${filtro} ${ate} ${pagina}`, async (t, sinal): Promise<Pagina<CobrancaNaLista>> => {
    const caminho = (situacao: string) =>
      `/api/v1/cobrancas?${new URLSearchParams({ ...(situacao === 'todas' ? {} : { situacao }), ...(ate ? { vencimentoAte: ate } : {}) })}`
    if (filtro !== 'em_aberto') return chamar(t, 'GET', `${caminho(filtro)}&pagina=${pagina}&tamanho=${TAMANHO}`, undefined, sinal)
    // O servidor separa vencidas de a vencer; em aberto são as duas, nesta ordem, que é a dos vencimentos.
    const itens = [
      ...(await buscarTodos<CobrancaNaLista>(t, caminho('vencida'), sinal)),
      ...(await buscarTodos<CobrancaNaLista>(t, caminho('aberta'), sinal)),
    ]
    return { itens, total: itens.length, pagina: 1, tamanho: itens.length }
  })

  function trocar(nome: string, valor: string) {
    const novos = new URLSearchParams(params)
    if (valor) novos.set(nome, valor)
    else novos.delete(nome)
    if (nome !== 'pagina') novos.delete('pagina')
    setParams(novos, { replace: true })
  }

  const paginas = dados && filtro !== 'em_aberto' ? Math.max(1, Math.ceil(Number(dados.total) / TAMANHO)) : 1
  return (
    <>
      <h1>Cobranças</h1>
      <p className="proximo-passo">Abra a cobrança para registrar o que o cliente pagou.</p>
      <div className="filtros">
        <div className="campo">
          <label htmlFor="filtro-situacao">Situação</label>
          <select id="filtro-situacao" value={filtro} onChange={(e) => trocar('situacao', e.target.value)}>
            {Object.entries(FILTROS).map(([valor, texto]) => (
              <option key={valor} value={valor}>{texto}</option>
            ))}
          </select>
        </div>
        <div className="campo">
          <label htmlFor="filtro-vencimento">Vencimento até</label>
          <input id="filtro-vencimento" type="date" value={ate} onChange={(e) => trocar('vencimentoAte', e.target.value)} />
        </div>
      </div>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {dados?.itens.length === 0 && <p>Nenhuma cobrança com este filtro.</p>}
      {dados && dados.itens.length > 0 && (
        <ul className="cartoes" aria-label="Cobranças">
          {dados.itens.map((c) => (
            <li key={c.id}>
              <article className="cartao" aria-label={`${nomeDoTipo(c.tipo)} do pedido ${c.pedidoNumero}`}>
                <h2>
                  <Link className="link-alvo" to={`/cobrancas/${c.pedidoId}`} state={{ numero: c.pedidoNumero, cliente: c.cliente }}>
                    {nomeDoTipo(c.tipo)} do pedido {c.pedidoNumero}
                  </Link>
                </h2>
                <p>Cliente: {c.cliente}</p>
                <p className={c.situacao === 'vencida' ? 'erro' : undefined}>
                  {SITUACOES[c.situacao]}
                  {c.vencimento ? `, vencimento em ${dia(c.vencimento)}` : ', sem data de vencimento'}
                </p>
                <p>Valor: {emReais(c.valor)}</p>
                {Number(c.falta) > 0 && <p><strong>Falta: {emReais(c.falta)}</strong></p>}
              </article>
            </li>
          ))}
        </ul>
      )}
      {paginas > 1 && (
        <nav className="acoes" aria-label="Páginas">
          <Botao variante="secundario" disabled={pagina <= 1} onClick={() => trocar('pagina', String(pagina - 1))}>Anterior</Botao>
          <span>Página {pagina} de {paginas}</span>
          <Botao variante="secundario" disabled={pagina >= paginas} onClick={() => trocar('pagina', String(pagina + 1))}>Próxima</Botao>
        </nav>
      )}
    </>
  )
}

/** A mesma chave vale para toda nova tentativa do mesmo lançamento; só muda depois que o servidor resolve. */
type Chaves = { de: (lancamento: string) => string; renovar: (lancamento: string) => void }

function useChaves(): Chaves {
  const chaves = useRef(new Map<string, string>())
  return {
    de: (lancamento) => {
      if (!chaves.current.has(lancamento)) chaves.current.set(lancamento, crypto.randomUUID())
      return chaves.current.get(lancamento)!
    },
    renovar: (lancamento) => void chaves.current.delete(lancamento),
  }
}

type PropsDoLancamento = {
  pedido: Cobrancas
  formas: FormaPagamento[]
  chaves: Chaves
  /** Gravou: a resposta já traz o dinheiro do pedido atualizado. */
  feito: (pedido: Cobrancas, texto: string) => void
  /** 409: nada a repetir; relê e mostra o motivo. */
  conflito: (motivo: string) => void
  fechar: () => void
}

export function PagamentosDoPedido() {
  const { id = '' } = useParams()
  // Número e nome vêm da lista, pelo histórico: a resposta das cobranças não os traz e o nome não vai no endereço.
  const origem = useLocation().state as { numero?: number; cliente?: string } | null
  const titulo = origem?.numero ? `Pagamentos do pedido ${origem.numero}` : 'Pagamentos do pedido'
  useTitulo(titulo)
  const { eu } = useSessao()
  const chaves = useChaves()
  const { dados, erro, repetir } = useConsulta(`pagamentos ${id}`, async (t, sinal) => ({
    pedido: await chamar<Cobrancas>(t, 'GET', `/api/v1/pedidos/${id}/cobrancas`, undefined, sinal),
    formas: await chamar<FormaPagamento[]>(t, 'GET', '/api/v1/formas-pagamento', undefined, sinal),
  }))
  const [novo, setNovo] = useState<Cobrancas | null>(null)
  const [recado, setRecado] = useState<Recado | null>(null)
  const [aberto, setAberto] = useState<{ cobranca: Cobranca } | 'devolucao' | null>(null)
  const [estornando, setEstornando] = useState<Recebimento | null>(null)
  const pedido = novo ?? dados?.pedido

  // Quem desiste (Voltar ou Esc) volta ao botão que abriu; ele só reaparece depois que o formulário sai.
  const voltarPara = useRef<string | null>(null)
  useEffect(() => {
    if (!voltarPara.current || aberto || estornando) return
    document.querySelector<HTMLElement>(`[data-abre="${voltarPara.current}"]`)?.focus()
    voltarPara.current = null
  }, [aberto, estornando])

  function fechar() {
    setAberto(null)
    setEstornando(null)
  }
  function desistir() {
    voltarPara.current = estornando?.id ?? (aberto === 'devolucao' ? 'devolucao' : (aberto?.cobranca.id ?? null))
    fechar()
  }
  function feito(atualizado: Cobrancas, texto: string) {
    fechar()
    setNovo(atualizado)
    setRecado({ tipo: 'ok', texto })
  }
  function conflito(motivo: string) {
    fechar()
    setNovo(null)
    setRecado({ tipo: 'erro', texto: `${motivo} Confira como está agora antes de tentar de novo.` })
    repetir()
  }

  return (
    <>
      <Link className="voltar" to="/cobrancas">Voltar para as cobranças</Link>
      <h1>{titulo}</h1>
      {origem?.cliente && <p>Cliente: {origem.cliente}</p>}
      {podeAcessar(eu.papeis, 'pedidos') && <p><Link className="link-alvo" to={`/pedidos/${id}`}>Abrir o pedido</Link></p>}
      {recado && <Aviso tipo={recado.tipo}>{recado.texto}</Aviso>}
      {(!pedido || !dados) && <Espera erro={erro} repetir={repetir} />}
      {pedido && dados && (
        <Conteudo
          pedido={pedido} formas={dados.formas} chaves={chaves} feito={feito} conflito={conflito} fechar={desistir}
          aberto={aberto} abrir={(o) => { setRecado(null); setAberto(o) }}
          estornar={(r) => { setRecado(null); setAberto(null); setEstornando(r) }}
        />
      )}
      {estornando && <Estorno recebimento={estornando} feito={feito} conflito={conflito} fechar={desistir} />}
    </>
  )
}

type PropsDoConteudo = PropsDoLancamento & {
  aberto: { cobranca: Cobranca } | 'devolucao' | null
  abrir: (o: { cobranca: Cobranca } | 'devolucao') => void
  estornar: (r: Recebimento) => void
}

function Conteudo({ aberto, abrir, estornar, ...props }: PropsDoConteudo) {
  const { pedido, formas } = props
  const nomeDaForma = (forma: string) => formas.find((f) => f.forma === forma)?.nome ?? forma
  const cancelado = pedido.situacao === 'cancelado'
  const coberta = (c: Cobranca) => c.recebimentos.reduce((soma, r) => soma + (r.estornadoEm ? 0 : Number(r.valor)), 0) >= Number(c.valor)
  const aReceber = (c: Cobranca) => Number(pedido.aPagar) > 0 && !c.cancelada && !coberta(c)
  // O próximo passo: a primeira cobrança ainda não paga.
  const destaque = pedido.cobrancas.find(aReceber)?.id
  const podeDevolver = Number(pedido.recebido) > 0 && (cancelado || Number(pedido.excedente) > 0)
  return (
    <>
      <p>Situação do pedido: {nomeDaSituacao(pedido.situacao)}</p>
      <section aria-label="Saldo do pedido">
        <dl className="valores">
          <dt>Total do pedido</dt>
          <dd>{emReais(pedido.total)}</dd>
          <dt>Já recebido</dt>
          <dd>{emReais(pedido.recebido)}</dd>
          {Number(pedido.excedente) > 0 && (
            <>
              <dt>Pago a mais</dt>
              <dd>{emReais(pedido.excedente)}</dd>
            </>
          )}
          <dt className="total">Falta receber</dt>
          <dd className="total">{emReais(pedido.aPagar)}</dd>
        </dl>
      </section>
      {pedido.cobrancas.length === 0 && <p>Este pedido não tem cobranças.</p>}
      <div className="cartoes">
        {pedido.cobrancas.map((c) => (
          <section key={c.id} className="cartao" aria-label={nomeDoTipo(c.tipo)}>
            <h2>{nomeDoTipo(c.tipo)}: {emReais(c.valor)}</h2>
            <p>{c.cancelada ? 'Cancelada' : c.vencimento ? `Vencimento em ${dia(c.vencimento)}` : 'Sem data de vencimento'}</p>
            {c.recebimentos.length === 0 && <p>Nenhum recebimento.</p>}
            {c.recebimentos.length > 0 && (
              <ul className="cartoes" aria-label={`Recebimentos do ${nomeDoTipo(c.tipo).toLowerCase()}`}>
                {c.recebimentos.map((r) => (
                  <li key={r.id}>
                    <p>
                      {emReais(r.valor)} em {dia(r.recebidoEm)}, {nomeDaForma(r.forma)}
                      {Number(r.parcelas) > 1 && ` em ${r.parcelas}x`}
                    </p>
                    {r.estornadoEm ? (
                      <p className="erro">Estornado: não conta.</p>
                    ) : (
                      <Botao variante="secundario" aria-label={`Estornar ${emReais(r.valor)} de ${dia(r.recebidoEm)}`} data-abre={r.id} onClick={() => estornar(r)}>Estornar</Botao>
                    )}
                  </li>
                ))}
              </ul>
            )}
            {aReceber(c) && !aberto && (
              <div className="acoes">
                <Botao variante={c.id === destaque ? 'principal' : 'secundario'} data-abre={c.id} onClick={() => abrir({ cobranca: c })}>
                  Registrar recebimento do {nomeDoTipo(c.tipo).toLowerCase()}
                </Botao>
              </div>
            )}
            {aberto && aberto !== 'devolucao' && aberto.cobranca.id === c.id && <NovoRecebimento cobranca={c} {...props} />}
          </section>
        ))}
      </div>
      {(pedido.devolucoes.length > 0 || podeDevolver) && (
        <section aria-labelledby="titulo-devolucoes">
          <h2 id="titulo-devolucoes">Devoluções</h2>
          {pedido.devolucoes.length > 0 && (
            <ul>
              {pedido.devolucoes.map((d) => (
                <li key={d.id}>
                  {emReais(d.valor)} em {dia(d.devolvidoEm)}, {nomeDaForma(d.forma)}: {CAUSAS[d.causa] ?? d.causa}
                  {Number(d.custoRetido) > 0 && ` (custo retido: ${emReais(d.custoRetido)})`}
                </li>
              ))}
            </ul>
          )}
          {podeDevolver && pedido.devolucaoSugerida != null && <p>Devolução sugerida: {emReais(pedido.devolucaoSugerida)}</p>}
          {podeDevolver && !aberto && (
            <div className="acoes">
              <Botao variante={destaque ? 'secundario' : 'principal'} data-abre="devolucao" onClick={() => abrir('devolucao')}>Registrar devolução</Botao>
            </div>
          )}
          {aberto === 'devolucao' && <NovaDevolucao {...props} />}
        </section>
      )}
    </>
  )
}

function lerValor(texto: string, campo: string, falha: Falha) {
  const valor = lerNumero(texto, 2)
  if (valor === undefined) falha(campo, avisoDeNumero(texto, '49,90', true))
  return valor
}

const opcoesDeForma = (formas: FormaPagamento[]) => [
  { valor: '', texto: 'Escolha' },
  ...formas.filter((f) => f.ativo).map((f) => ({ valor: f.forma, texto: f.nome })),
]

/** Esc desiste do formulário na página; dentro de um diálogo, o Esc é dele. */
const aoEsc = (fechar: () => void) => (e: KeyboardEvent) => {
  if (e.key === 'Escape' && !(e.target as Element).closest('dialog')) fechar()
}

type CorpoDoRecebimento = { valor: number | null | undefined; forma: string; parcelas: number; recebidoEm: string | null; confirmarDiferenca: boolean }

function NovoRecebimento({ cobranca, pedido, formas, chaves, feito, conflito, fechar }: PropsDoLancamento & { cobranca: Cobranca }) {
  const form = useForm({ defaultValues: { valor: '', forma: '', parcelas: '1', recebidoEm: hoje() } })
  const { enviando, gerais, salvar } = useEnvio(form)
  // O servidor diz quanto esperava; só depois de confirmado o valor diferente é enviado.
  const [diferente, setDiferente] = useState<{ motivo: string; corpo: CorpoDoRecebimento } | null>(null)
  const forma = useWatch({ control: form.control, name: 'forma' })
  const maximo = Number(formas.find((f) => f.forma === forma)?.maximoParcelas ?? 1)
  const { setFocus } = form
  useEffect(() => setFocus('valor'), [setFocus])

  async function mandar(token: string, corpo: CorpoDoRecebimento) {
    try {
      const r = await chamar<RecebimentoRegistrado>(token, 'POST', `/api/v1/cobrancas/${cobranca.id}/recebimentos`, corpo, undefined, chaves.de(cobranca.id))
      chaves.renovar(cobranca.id)
      feito(r.pedido, `Recebimento de ${emReais(r.recebimento.valor)} registrado.`)
    } catch (erro) {
      if (erro instanceof ErroDaApi && erro.erros.confirmarDiferenca) return setDiferente({ motivo: erro.erros.confirmarDiferenca[0], corpo })
      if (erro instanceof ErroDaApi && erro.status === 409) {
        chaves.renovar(cobranca.id)
        return conflito(erro.message)
      }
      throw erro
    }
  }

  const enviar = salvar((v, falha): CorpoDoRecebimento => {
    const valor = lerValor(v.valor, 'valor', falha)
    if (valor === null) falha('valor', 'Informe o valor.')
    if (!v.forma) falha('forma', 'Escolha a forma de pagamento.')
    if (!v.recebidoEm) falha('recebidoEm', 'Informe a data do recebimento.')
    else if (v.recebidoEm > hoje()) falha('recebidoEm', 'A data do recebimento não pode ser futura.')
    return { valor, forma: v.forma, parcelas: maximo > 1 ? Number(v.parcelas) : 1, recebidoEm: v.recebidoEm, confirmarDiferenca: false }
  }, mandar)

  function confirmar() {
    const corpo = { ...diferente!.corpo, confirmarDiferenca: true }
    setDiferente(null)
    void salvar(() => corpo, mandar)()
  }

  return (
    <form onSubmit={enviar} onKeyDown={aoEsc(fechar)} noValidate aria-label="Novo recebimento">
      <Gerais mensagens={gerais} />
      <Campo campo={{ nome: 'valor', rotulo: 'Valor recebido (R$)', inputMode: 'decimal', dica: `Falta receber no pedido: ${emReais(pedido.aPagar)}.` }} registro={form.register('valor')} erro={form.formState.errors.valor} />
      <Campo campo={{ nome: 'forma', rotulo: 'Forma de pagamento', tipo: 'lista', opcoes: opcoesDeForma(formas) }} registro={form.register('forma')} erro={form.formState.errors.forma} />
      {maximo > 1 && (
        <Campo
          campo={{ nome: 'parcelas', rotulo: 'Parcelas', tipo: 'lista', opcoes: Array.from({ length: maximo }, (_, i) => ({ valor: String(i + 1), texto: `${i + 1}x` })) }}
          registro={form.register('parcelas')} erro={form.formState.errors.parcelas}
        />
      )}
      <div className="campo">
        <label htmlFor="campo-recebidoEm">Data do recebimento</label>
        <input id="campo-recebidoEm" type="date" max={hoje()} aria-invalid={form.formState.errors.recebidoEm ? true : undefined} {...form.register('recebidoEm')} />
        {form.formState.errors.recebidoEm && <p className="erro">{form.formState.errors.recebidoEm.message}</p>}
      </div>
      <div className="acoes">
        <Botao variante="secundario" onClick={fechar}>Voltar</Botao>
        <button type="submit" disabled={enviando}>Registrar</button>
      </div>
      <DialogoConfirmacao aberto={!!diferente} titulo="Registrar um valor diferente?" confirmar="Registrar assim" cancelar="Corrigir" aoConfirmar={confirmar} aoFechar={() => setDiferente(null)}>
        <p>{diferente?.motivo}</p>
      </DialogoConfirmacao>
    </form>
  )
}

type CorpoDaDevolucao = { valor: number | null | undefined; forma: string; devolvidoEm: string; causa: string; custoRetido: number | null; motivo: string }

function NovaDevolucao({ pedido, formas, chaves, feito, conflito, fechar }: PropsDoLancamento) {
  const cancelado = pedido.situacao === 'cancelado'
  const causas = Object.keys(CAUSAS).filter((c) => (c === 'excedente' ? Number(pedido.excedente) > 0 : cancelado))
  const form = useForm({ defaultValues: { causa: causas.length === 1 ? causas[0] : '', valor: '', custoRetido: '', forma: '', devolvidoEm: hoje(), motivo: '' } })
  const { enviando, gerais, salvar } = useEnvio(form)
  const [confirmando, setConfirmando] = useState<CorpoDaDevolucao | null>(null)
  const retem = useWatch({ control: form.control, name: 'causa' }) === 'desistencia_depois_compra'
  const { setFocus } = form
  useEffect(() => setFocus('causa'), [setFocus])

  async function mandar(token: string, corpo: CorpoDaDevolucao) {
    try {
      const r = await chamar<DevolucaoRegistrada>(token, 'POST', `/api/v1/pedidos/${pedido.pedidoId}/devolucoes`, corpo, undefined, chaves.de('devolucao'))
      chaves.renovar('devolucao')
      feito(r.pedido, `Devolução de ${emReais(r.devolucao.valor)} registrada.`)
    } catch (erro) {
      if (!(erro instanceof ErroDaApi) || erro.status !== 409) throw erro
      chaves.renovar('devolucao')
      conflito(erro.message)
    }
  }

  // Devolução não se desfaz: confere o digitado, pede confirmação e só então envia.
  const conferir = salvar((v, falha): CorpoDaDevolucao => {
    const valor = lerValor(v.valor, 'valor', falha)
    if (valor === null) falha('valor', 'Informe o valor.')
    const custo = retem ? lerValor(v.custoRetido, 'custoRetido', falha) : null
    if (!v.causa) falha('causa', 'Escolha a causa.')
    if (!v.forma) falha('forma', 'Escolha a forma de pagamento.')
    if (!v.devolvidoEm) falha('devolvidoEm', 'Informe a data da devolução.')
    else if (v.devolvidoEm > hoje()) falha('devolvidoEm', 'A data da devolução não pode ser futura.')
    if (!v.motivo.trim()) falha('motivo', 'Informe o motivo da devolução.')
    return { valor, forma: v.forma, devolvidoEm: v.devolvidoEm, causa: v.causa, custoRetido: custo ?? null, motivo: v.motivo.trim() }
  }, async (_, corpo) => setConfirmando(corpo))

  function confirmar() {
    const corpo = confirmando!
    setConfirmando(null)
    void salvar(() => corpo, mandar)()
  }

  const { errors } = form.formState
  return (
    <form onSubmit={conferir} onKeyDown={aoEsc(fechar)} noValidate aria-label="Nova devolução">
      <Gerais mensagens={gerais} />
      <Campo campo={{ nome: 'causa', rotulo: 'Causa', tipo: 'lista', opcoes: [{ valor: '', texto: 'Escolha' }, ...causas.map((c) => ({ valor: c, texto: CAUSAS[c] }))] }} registro={form.register('causa')} erro={errors.causa} />
      <Campo campo={{ nome: 'valor', rotulo: 'Valor devolvido (R$)', inputMode: 'decimal' }} registro={form.register('valor')} erro={errors.valor} />
      {retem && <Campo campo={{ nome: 'custoRetido', rotulo: 'Custo retido (R$)', inputMode: 'decimal' }} registro={form.register('custoRetido')} erro={errors.custoRetido} />}
      <Campo campo={{ nome: 'forma', rotulo: 'Forma de pagamento', tipo: 'lista', opcoes: opcoesDeForma(formas) }} registro={form.register('forma')} erro={errors.forma} />
      <div className="campo">
        <label htmlFor="campo-devolvidoEm">Data da devolução</label>
        <input id="campo-devolvidoEm" type="date" max={hoje()} aria-invalid={errors.devolvidoEm ? true : undefined} {...form.register('devolvidoEm')} />
        {errors.devolvidoEm && <p className="erro">{errors.devolvidoEm.message}</p>}
      </div>
      <Campo campo={{ nome: 'motivo', rotulo: 'Motivo', tipo: 'area', maxLength: 1000 }} registro={form.register('motivo')} erro={errors.motivo} />
      <div className="acoes">
        <Botao variante="secundario" onClick={fechar}>Voltar</Botao>
        <button type="submit" disabled={enviando}>Devolver</button>
      </div>
      <DialogoConfirmacao aberto={!!confirmando} titulo="Registrar a devolução?" confirmar="Registrar devolução" cancelar="Voltar" aoConfirmar={confirmar} aoFechar={() => setConfirmando(null)}>
        <p>{confirmando && `${emReais(confirmando.valor!)} saem do que o cliente pagou. A devolução não pode ser desfeita.`}</p>
      </DialogoConfirmacao>
    </form>
  )
}

function Estorno({ recebimento, feito, conflito, fechar }: { recebimento: Recebimento; feito: PropsDoLancamento['feito']; conflito: PropsDoLancamento['conflito']; fechar: () => void }) {
  const form = useForm({ defaultValues: { motivo: '' } })
  const { enviando, gerais, salvar } = useEnvio(form)
  const enviar = salvar(
    (v, falha) => {
      if (!v.motivo.trim()) falha('motivo', 'Informe o motivo do estorno.')
      return { motivo: v.motivo.trim() }
    },
    // Estornar de novo não grava nada: dispensa chave.
    async (token, corpo) => {
      try {
        const r = await chamar<RecebimentoRegistrado>(token, 'POST', `/api/v1/recebimentos/${recebimento.id}/estorno`, corpo)
        feito(r.pedido, `Recebimento de ${emReais(r.recebimento.valor)} estornado.`)
      } catch (erro) {
        if (!(erro instanceof ErroDaApi) || erro.status !== 409) throw erro
        conflito(erro.message)
      }
    },
  )
  return (
    <Dialogo aberto titulo={`Estornar ${emReais(recebimento.valor)} de ${dia(recebimento.recebidoEm)}?`} aoFechar={fechar}>
      <form onSubmit={enviar} noValidate>
        <p>Use para um lançamento errado: ele fica no histórico e deixa de contar. Sem o sinal coberto e antes da produção, o pedido volta a aguardar o sinal. Não dá para desfazer.</p>
        <Gerais mensagens={gerais} />
        <Campo campo={{ nome: 'motivo', rotulo: 'Motivo do estorno', tipo: 'area', maxLength: 1000 }} registro={form.register('motivo')} erro={form.formState.errors.motivo} />
        <div className="acoes">
          <Botao variante="secundario" onClick={fechar}>Voltar</Botao>
          <button type="submit" className="perigo" disabled={enviando}>Estornar</button>
        </div>
      </form>
    </Dialogo>
  )
}
