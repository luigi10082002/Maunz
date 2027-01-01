import { useEffect, useRef, useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useSearchParams } from 'react-router'
import {
  buscarTodos, chamar, ErroDaApi, type CategoriaDespesa, type ContaPagar, type FormaPagamento, type Fornecedor, type Pagamento,
  type PagamentoRegistrado, type Pagina,
} from '../api/cliente'
import { Aviso } from '../componentes/Aviso'
import { Botao } from '../componentes/Botao'
import { Campo } from '../componentes/Campo'
import { Espera } from '../componentes/Consulta'
import { Dialogo } from '../componentes/Dialogo'
import { DialogoConfirmacao } from '../componentes/DialogoConfirmacao'
import { Gerais } from '../componentes/Gerais'
import { aoEsc, lerValor, opcoesDeForma, useChaves, type Chaves } from '../componentes/lancamento'
import type { Recado } from '../componentes/useAcaoNoPedido'
import { useConsulta } from '../componentes/useConsulta'
import { useEnvio } from '../componentes/useEnvio'
import { dia, emReais, hoje, paraCampo } from '../numeros'
import { podeAcessar, useSessao } from '../sessao'

const TAMANHO = 20
// "aberta" inclui a paga em parte e a vencida; é o filtro inicial.
const FILTROS = { aberta: 'Em aberto', vencida: 'Vencidas', parcial: 'Pagas em parte', paga: 'Pagas', cancelada: 'Canceladas', todas: 'Todas' }
const SITUACOES: Record<string, string> = { aberta: 'Em aberto', parcial: 'Paga em parte', paga: 'Paga', cancelada: 'Cancelada' }

function useTitulo(titulo: string) {
  useEffect(() => {
    document.title = `${titulo} - Maunz`
  }, [titulo])
}

const tituloDa = (c: ContaPagar) => (Number(c.totalParcelas) > 1 ? `${c.descricao} (parcela ${c.parcela} de ${c.totalParcelas})` : c.descricao)
const faltaDa = (c: ContaPagar) => Math.round((Number(c.valor) - Number(c.pago)) * 100) / 100

type Aberto = 'nova' | { pagar: string } | { editar: string } | null

/** O data-abre do botão que abriu o formulário. */
function botaoQueAbriu(aberto: Aberto): string | null {
  if (aberto === null) return null
  if (aberto === 'nova') return 'nova'
  return 'pagar' in aberto ? aberto.pagar : `editar-${aberto.editar}`
}

export function ContasPagar() {
  useTitulo('Contas a pagar')
  const [params, setParams] = useSearchParams()
  const filtro = params.get('situacao') ?? 'aberta'
  const de = params.get('de') ?? ''
  const ate = params.get('ate') ?? ''
  const pagina = Math.max(1, Number(params.get('pagina')) || 1)
  const chaves = useChaves()
  const { dados, erro, repetir } = useConsulta(`contas ${filtro} ${de} ${ate} ${pagina}`, async (t, sinal) => {
    const busca = new URLSearchParams({ ...(filtro === 'todas' ? {} : { situacao: filtro }), ...(de ? { de } : {}), ...(ate ? { ate } : {}), pagina: String(pagina), tamanho: String(TAMANHO) })
    return {
      contas: await chamar<Pagina<ContaPagar>>(t, 'GET', `/api/v1/contas-pagar?${busca}`, undefined, sinal),
      formas: await chamar<FormaPagamento[]>(t, 'GET', '/api/v1/formas-pagamento', undefined, sinal),
    }
  })
  // A resposta de cada ação já traz a conta atualizada, que vale sobre a da lista até a próxima busca.
  const [novas, setNovas] = useState<Record<string, ContaPagar>>({})
  const [recado, setRecado] = useState<Recado | null>(null)
  const [aberto, setAberto] = useState<Aberto>(null)
  const [estornando, setEstornando] = useState<Pagamento | null>(null)
  const [cancelando, setCancelando] = useState<ContaPagar | null>(null)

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
    voltarPara.current = estornando?.id ?? botaoQueAbriu(aberto)
    fechar()
  }
  function abrir(o: Aberto) {
    setRecado(null)
    setEstornando(null)
    setAberto(o)
  }
  function recarregar() {
    setNovas({})
    repetir()
  }
  function feito(conta: ContaPagar, texto: string) {
    fechar()
    setNovas((n) => ({ ...n, [conta.id]: conta }))
    setRecado({ tipo: 'ok', texto })
  }
  function conflito(motivo: string) {
    fechar()
    setRecado({ tipo: 'erro', texto: `${motivo} Confira como está agora antes de tentar de novo.` })
    recarregar()
  }

  const { token } = useSessao()
  async function cancelar(conta: ContaPagar) {
    setCancelando(null)
    try {
      // Cancelar de novo não grava nada: dispensa chave.
      const atual = await chamar<ContaPagar>(await token(), 'POST', `/api/v1/contas-pagar/${conta.id}/cancelamento`, { versao: conta.versao })
      feito(atual, `Conta ${tituloDa(atual)} cancelada.`)
    } catch (e) {
      if (e instanceof ErroDaApi && e.status === 409) conflito(e.message)
      else setRecado({ tipo: 'erro', texto: e instanceof ErroDaApi ? e.message : 'Algo deu errado. Tente de novo.' })
    }
  }

  function trocar(nome: string, valor: string) {
    const outros = new URLSearchParams(params)
    if (valor) outros.set(nome, valor)
    else outros.delete(nome)
    if (nome !== 'pagina') outros.delete('pagina')
    fechar()
    setRecado(null)
    setNovas({})
    setParams(outros, { replace: true })
  }

  const contas = dados?.contas.itens.map((c) => novas[c.id] ?? c)
  const paginas = dados ? Math.max(1, Math.ceil(Number(dados.contas.total) / TAMANHO)) : 1
  return (
    <>
      <h1>Contas a pagar</h1>
      <p className="proximo-passo">Registre o pagamento das contas que estão vencendo.</p>
      <p><Link className="link-alvo" to="/contas-pagar/categorias">Categorias de despesa</Link></p>
      {recado && <Aviso tipo={recado.tipo}>{recado.texto}</Aviso>}
      {aberto === 'nova' ? (
        <NovaDespesa
          feito={(quantas) => {
            fechar()
            setRecado({ tipo: 'ok', texto: quantas > 1 ? `Despesa lançada em ${quantas} parcelas.` : 'Despesa lançada.' })
            recarregar()
          }}
          incerto={recarregar}
          fechar={desistir}
        />
      ) : (
        <div className="acoes">
          <Botao data-abre="nova" onClick={() => abrir('nova')}>Nova despesa</Botao>
        </div>
      )}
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
          <label htmlFor="filtro-de">Vencimento de</label>
          <input id="filtro-de" type="date" value={de} onChange={(e) => trocar('de', e.target.value)} />
        </div>
        <div className="campo">
          <label htmlFor="filtro-ate">Vencimento até</label>
          <input id="filtro-ate" type="date" value={ate} onChange={(e) => trocar('ate', e.target.value)} />
        </div>
      </div>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {contas?.length === 0 && <p>Nenhuma conta com este filtro.</p>}
      {dados && contas && contas.length > 0 && (
        <ul className="cartoes" aria-label="Contas">
          {contas.map((c) => (
            <li key={c.id}>
              <Conta
                conta={c} formas={dados.formas} chaves={chaves}
                pagando={typeof aberto === 'object' && !!aberto && 'pagar' in aberto && aberto.pagar === c.id}
                editando={typeof aberto === 'object' && !!aberto && 'editar' in aberto && aberto.editar === c.id}
                editar={() => abrir({ editar: c.id })}
                pagar={() => abrir({ pagar: c.id })} estornar={(p) => { abrir(null); setEstornando(p) }} cancelar={() => { abrir(null); setCancelando(c) }}
                feito={feito} conflito={conflito} fechar={desistir}
              />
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
      {estornando && <Estorno pagamento={estornando} feito={feito} conflito={conflito} fechar={desistir} />}
      <DialogoConfirmacao aberto={!!cancelando} titulo="Cancelar a conta?" confirmar="Cancelar a conta" cancelar="Voltar" aoConfirmar={() => void cancelar(cancelando!)} aoFechar={() => setCancelando(null)}>
        <p>{cancelando && `${tituloDa(cancelando)}, de ${emReais(cancelando.valor)}, deixa de ser cobrada e fica no histórico como cancelada. Não dá para desfazer.`}</p>
      </DialogoConfirmacao>
    </>
  )
}

type Acoes = {
  feito: (conta: ContaPagar, texto: string) => void
  /** 409: nada a repetir; relê e mostra o motivo. */
  conflito: (motivo: string) => void
  fechar: () => void
}

type PropsDaConta = Acoes & {
  conta: ContaPagar
  formas: FormaPagamento[]
  chaves: Chaves
  pagando: boolean
  editando: boolean
  pagar: () => void
  editar: () => void
  estornar: (p: Pagamento) => void
  cancelar: () => void
}

function Conta({ conta, formas, chaves, pagando, editando, pagar, editar, estornar, cancelar, ...props }: PropsDaConta) {
  const titulo = tituloDa(conta)
  const emAberto = conta.situacao === 'aberta' || conta.situacao === 'parcial'
  const nomeDaForma = (forma: string) => formas.find((f) => f.forma === forma)?.nome ?? forma
  return (
    <article className="cartao" aria-label={titulo}>
      <h2>{titulo}</h2>
      <p className="selos">
        {conta.vencida && <span className="selo">Vencida</span>} <span className="selo">{SITUACOES[conta.situacao]}</span>
      </p>
      <p>
        {conta.categoria}
        {conta.fornecedor && `, ${conta.fornecedor}`}
      </p>
      <p className={conta.vencida ? 'erro' : undefined}>Vencimento em {dia(conta.vencimento)}</p>
      <p>Valor: {emReais(conta.valor)}</p>
      {Number(conta.pago) > 0 && <p>Pago: {emReais(conta.pago)}</p>}
      {emAberto && <p><strong>Falta: {emReais(faltaDa(conta))}</strong></p>}
      {conta.pagamentos.length > 0 && (
        <ul className="cartoes" aria-label={`Pagamentos de ${titulo}`}>
          {conta.pagamentos.map((p) => (
            <li key={p.id}>
              <p>{emReais(p.valor)} em {dia(p.pagoEm)}, {nomeDaForma(p.forma)}</p>
              {p.estornadoEm ? (
                <p className="erro">Estornado: não conta.</p>
              ) : (
                <Botao variante="secundario" aria-label={`Estornar ${emReais(p.valor)} de ${dia(p.pagoEm)}`} data-abre={p.id} onClick={() => estornar(p)}>Estornar</Botao>
              )}
            </li>
          ))}
        </ul>
      )}
      {emAberto && !pagando && !editando && (
        <div className="acoes">
          <Botao variante="secundario" aria-label={`Pagar ${titulo}`} data-abre={conta.id} onClick={pagar}>Pagar</Botao>
          {/* O servidor só edita e cancela sem pagamento ativo. */}
          {conta.situacao === 'aberta' && (
            <>
              <Botao variante="secundario" aria-label={`Editar ${titulo}`} data-abre={`editar-${conta.id}`} onClick={editar}>Editar</Botao>
              <Botao variante="perigo" aria-label={`Cancelar a conta ${titulo}`} onClick={cancelar}>Cancelar a conta</Botao>
            </>
          )}
        </div>
      )}
      {pagando && <NovoPagamento conta={conta} formas={formas} chaves={chaves} {...props} />}
      {editando && <EditarConta conta={conta} {...props} />}
    </article>
  )
}

function NovoPagamento({ conta, formas, chaves, feito, conflito, fechar }: Acoes & { conta: ContaPagar; formas: FormaPagamento[]; chaves: Chaves }) {
  // Vem preenchido com o que falta, para pagar por inteiro; em parte, é só trocar.
  const form = useForm({ defaultValues: { valor: paraCampo(faltaDa(conta), 2), forma: '', pagoEm: hoje() } })
  const { enviando, gerais, salvar } = useEnvio(form)
  const { setFocus } = form
  useEffect(() => setFocus('valor'), [setFocus])

  const enviar = salvar(
    (v, falha) => {
      const valor = lerValor(v.valor, 'valor', falha)
      if (valor === null) falha('valor', 'Informe o valor.')
      if (!v.forma) falha('forma', 'Escolha a forma de pagamento.')
      if (!v.pagoEm) falha('pagoEm', 'Informe a data do pagamento.')
      else if (v.pagoEm > hoje()) falha('pagoEm', 'A data do pagamento não pode ser futura.')
      return { valor, forma: v.forma, pagoEm: v.pagoEm, versao: conta.versao }
    },
    async (token, corpo) => {
      try {
        const r = await chamar<PagamentoRegistrado>(token, 'POST', `/api/v1/contas-pagar/${conta.id}/pagamentos`, corpo, undefined, chaves.de(conta.id))
        chaves.renovar(conta.id)
        feito(r.conta, `Pagamento de ${emReais(r.pagamento.valor)} registrado.`)
      } catch (erro) {
        if (!(erro instanceof ErroDaApi) || erro.status !== 409) throw erro
        chaves.renovar(conta.id)
        conflito(erro.message)
      }
    },
  )

  const { errors } = form.formState
  return (
    <form onSubmit={enviar} onKeyDown={aoEsc(fechar)} noValidate aria-label="Novo pagamento">
      <Gerais mensagens={gerais} />
      <Campo campo={{ nome: 'valor', rotulo: 'Valor pago (R$)', inputMode: 'decimal' }} registro={form.register('valor')} erro={errors.valor} />
      <Campo campo={{ nome: 'forma', rotulo: 'Forma de pagamento', tipo: 'lista', opcoes: opcoesDeForma(formas) }} registro={form.register('forma')} erro={errors.forma} />
      <div className="campo">
        <label htmlFor="campo-pagoEm">Data do pagamento</label>
        <input id="campo-pagoEm" type="date" max={hoje()} aria-invalid={errors.pagoEm ? true : undefined} {...form.register('pagoEm')} />
        {errors.pagoEm && <p className="erro">{errors.pagoEm.message}</p>}
      </div>
      <div className="acoes">
        <Botao variante="secundario" onClick={fechar}>Voltar</Botao>
        <button type="submit" disabled={enviando}>Registrar pagamento</button>
      </div>
    </form>
  )
}

function Estorno({ pagamento, feito, conflito, fechar }: Acoes & { pagamento: Pagamento }) {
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
        const r = await chamar<PagamentoRegistrado>(token, 'POST', `/api/v1/pagamentos/${pagamento.id}/estorno`, corpo)
        feito(r.conta, `Pagamento de ${emReais(r.pagamento.valor)} estornado.`)
      } catch (erro) {
        if (!(erro instanceof ErroDaApi) || erro.status !== 409) throw erro
        conflito(erro.message)
      }
    },
  )
  return (
    <Dialogo aberto titulo={`Estornar ${emReais(pagamento.valor)} de ${dia(pagamento.pagoEm)}?`} aoFechar={fechar}>
      <form onSubmit={enviar} noValidate>
        <p>Use para um pagamento registrado errado: ele fica no histórico, deixa de contar e a conta volta a ficar em aberto. Não dá para desfazer.</p>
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

function EditarConta({ conta, feito, conflito, fechar }: Acoes & { conta: ContaPagar }) {
  const { dados, erro, repetir, comFornecedor } = useOpcoesDaConta()
  const form = useForm({
    defaultValues: {
      descricao: conta.descricao, categoriaId: conta.categoriaId, fornecedorId: conta.fornecedorId ?? '',
      valor: paraCampo(Number(conta.valor), 2), vencimento: conta.vencimento,
    },
  })
  const { enviando, gerais, salvar } = useEnvio(form)
  const { setFocus } = form
  useEffect(() => {
    if (dados) setFocus('vencimento')
  }, [dados, setFocus])

  const enviar = salvar(
    (v, falha) => {
      const valor = lerValor(v.valor, 'valor', falha)
      if (valor === null) falha('valor', 'Informe o valor.')
      if (!v.descricao.trim()) falha('descricao', 'Informe a descrição.')
      if (!v.vencimento) falha('vencimento', 'Informe o vencimento.')
      // O PATCH troca todos os campos: o fornecedor que não aparece vai como está.
      return { descricao: v.descricao.trim(), categoriaId: v.categoriaId, fornecedorId: v.fornecedorId || null, valor, vencimento: v.vencimento, versao: conta.versao }
    },
    async (token, corpo) => {
      try {
        const atual = await chamar<ContaPagar>(token, 'PATCH', `/api/v1/contas-pagar/${conta.id}`, corpo)
        feito(atual, `Conta ${tituloDa(atual)} atualizada.`)
      } catch (e) {
        if (!(e instanceof ErroDaApi) || e.status !== 409) throw e
        conflito(e.message)
      }
    },
  )

  if (!dados) return <Espera erro={erro} repetir={repetir} />
  const { errors } = form.formState
  // A categoria desativada e o fornecedor excluído que já estão na conta continuam valendo.
  const categorias = dados.categorias.some((c) => c.id === conta.categoriaId) ? dados.categorias : [{ id: conta.categoriaId, nome: conta.categoria }, ...dados.categorias]
  const fornecedores = !conta.fornecedorId || dados.fornecedores.some((f) => f.id === conta.fornecedorId) ? dados.fornecedores : [{ id: conta.fornecedorId, nome: conta.fornecedor! }, ...dados.fornecedores]
  return (
    <form onSubmit={enviar} onKeyDown={aoEsc(fechar)} noValidate aria-label="Editar conta">
      <Gerais mensagens={gerais} />
      {conta.compraId && <p>Conta de uma compra: o vencimento foi só sugerido pelo prazo do fornecedor. Confira na nota ou no boleto.</p>}
      <div className="campo">
        <label htmlFor="campo-vencimento">Vencimento</label>
        <input id="campo-vencimento" type="date" aria-invalid={errors.vencimento ? true : undefined} {...form.register('vencimento')} />
        {errors.vencimento && <p className="erro">{errors.vencimento.message}</p>}
      </div>
      <Campo campo={{ nome: 'descricao', rotulo: 'Descrição', maxLength: 200 }} registro={form.register('descricao')} erro={errors.descricao} />
      <Campo campo={{ nome: 'categoriaId', rotulo: 'Categoria', tipo: 'lista', opcoes: categorias.map((c) => ({ valor: c.id, texto: c.nome })) }} registro={form.register('categoriaId')} erro={errors.categoriaId} />
      {/* Na compra, o fornecedor é o dela. */}
      {comFornecedor && !conta.compraId && (
        <Campo campo={{ nome: 'fornecedorId', rotulo: 'Fornecedor (se houver)', tipo: 'lista', opcoes: [{ valor: '', texto: 'Nenhum' }, ...fornecedores.map((f) => ({ valor: f.id, texto: f.nome }))] }} registro={form.register('fornecedorId')} erro={errors.fornecedorId} />
      )}
      <Campo campo={{ nome: 'valor', rotulo: 'Valor (R$)', inputMode: 'decimal' }} registro={form.register('valor')} erro={errors.valor} />
      <div className="acoes">
        <Botao variante="secundario" onClick={fechar}>Voltar</Botao>
        <button type="submit" disabled={enviando}>Salvar conta</button>
      </div>
    </form>
  )
}

/** O que as listas do lançamento oferecem: categorias ativas e, a quem pode listar, fornecedores. */
function useOpcoesDaConta() {
  const { eu } = useSessao()
  // O servidor não deixa o financeiro listar fornecedores.
  const comFornecedor = podeAcessar(eu.papeis, 'fornecedores')
  const consulta = useConsulta(`opções de conta ${comFornecedor}`, async (t, sinal) => ({
    categorias: (await chamar<CategoriaDespesa[]>(t, 'GET', '/api/v1/categorias-despesa', undefined, sinal)).filter((c) => c.ativo),
    fornecedores: comFornecedor ? await buscarTodos<Fornecedor>(t, '/api/v1/fornecedores', sinal) : [],
  }))
  return { ...consulta, comFornecedor }
}

function NovaDespesa({ feito, incerto, fechar }: { feito: (quantas: number) => void; incerto: () => void; fechar: () => void }) {
  // Para o financeiro, a despesa sai sem fornecedor.
  const { dados, erro, repetir, comFornecedor } = useOpcoesDaConta()
  const form = useForm({ defaultValues: { descricao: '', categoriaId: '', fornecedorId: '', valor: '', parcelas: '1', vencimento: '' } })
  const { enviando, gerais, salvar } = useEnvio(form)
  const { setFocus } = form
  useEffect(() => {
    if (dados) setFocus('descricao')
  }, [dados, setFocus])

  const enviar = salvar(
    (v, falha) => {
      const valor = lerValor(v.valor, 'valor', falha)
      if (valor === null) falha('valor', 'Informe o valor.')
      const parcelas = Number(v.parcelas)
      if (!v.descricao.trim()) falha('descricao', 'Informe a descrição.')
      if (!v.categoriaId) falha('categoriaId', 'Escolha a categoria.')
      if (!Number.isInteger(parcelas) || parcelas < 1 || parcelas > 48) falha('parcelas', 'As parcelas vão de 1 a 48.')
      if (!v.vencimento) falha('vencimento', 'Informe o vencimento.')
      return { descricao: v.descricao.trim(), categoriaId: v.categoriaId, fornecedorId: v.fornecedorId || null, valor, parcelas, vencimento: v.vencimento }
    },
    async (token, corpo) => {
      try {
        feito((await chamar<ContaPagar[]>(token, 'POST', '/api/v1/contas-pagar', corpo)).length)
      } catch (e) {
        // Sem resposta, não se sabe se gravou, e o lançamento não tem chave de repetição.
        if (!(e instanceof ErroDaApi) || e.status !== 0) throw e
        incerto()
        throw new ErroDaApi(0, `${e.message} Antes de repetir, confira na lista se a despesa entrou.`)
      }
    },
  )

  if (!dados) return <Espera erro={erro} repetir={repetir} />
  const { errors } = form.formState
  return (
    <form onSubmit={enviar} onKeyDown={aoEsc(fechar)} noValidate aria-label="Nova despesa">
      <Gerais mensagens={gerais} />
      {dados.categorias.length === 0 && <p className="erro">Não há categoria ativa. Cadastre uma em Categorias de despesa.</p>}
      <Campo campo={{ nome: 'descricao', rotulo: 'Descrição', maxLength: 200 }} registro={form.register('descricao')} erro={errors.descricao} />
      <Campo campo={{ nome: 'categoriaId', rotulo: 'Categoria', tipo: 'lista', opcoes: [{ valor: '', texto: 'Escolha' }, ...dados.categorias.map((c) => ({ valor: c.id, texto: c.nome }))] }} registro={form.register('categoriaId')} erro={errors.categoriaId} />
      {comFornecedor && (
        <Campo campo={{ nome: 'fornecedorId', rotulo: 'Fornecedor (se houver)', tipo: 'lista', opcoes: [{ valor: '', texto: 'Nenhum' }, ...dados.fornecedores.map((f) => ({ valor: f.id, texto: f.nome }))] }} registro={form.register('fornecedorId')} erro={errors.fornecedorId} />
      )}
      <Campo campo={{ nome: 'valor', rotulo: 'Valor total (R$)', inputMode: 'decimal' }} registro={form.register('valor')} erro={errors.valor} />
      <Campo campo={{ nome: 'parcelas', rotulo: 'Parcelas', inputMode: 'numeric', dica: 'De 1 a 48, uma por mês. Os centavos que sobram vão na última.' }} registro={form.register('parcelas')} erro={errors.parcelas} />
      <div className="campo">
        <label htmlFor="campo-vencimento">Primeiro vencimento</label>
        <input id="campo-vencimento" type="date" aria-invalid={errors.vencimento ? true : undefined} {...form.register('vencimento')} />
        {errors.vencimento && <p className="erro">{errors.vencimento.message}</p>}
      </div>
      <div className="acoes">
        <Botao variante="secundario" onClick={fechar}>Voltar</Botao>
        <button type="submit" disabled={enviando}>Lançar despesa</button>
      </div>
    </form>
  )
}

export function CategoriasDeDespesa() {
  useTitulo('Categorias de despesa')
  const { dados, erro, repetir } = useConsulta('categorias de despesa', (t, sinal) => chamar<CategoriaDespesa[]>(t, 'GET', '/api/v1/categorias-despesa', undefined, sinal))
  const form = useForm({ defaultValues: { nome: '' } })
  const { enviando, gerais, salvar } = useEnvio(form)
  const [recado, setRecado] = useState('')
  const [editando, setEditando] = useState<string | null>(null)
  const voltarPara = useRef<string | null>(null)
  useEffect(() => {
    // Depois de salvar, a lista é relida: o botão só volta com ela.
    if (!voltarPara.current || editando || !dados) return
    document.querySelector<HTMLElement>(`[data-abre="${voltarPara.current}"]`)?.focus()
    voltarPara.current = null
  }, [editando, dados])
  const enviar = salvar(
    (v, falha) => {
      setRecado('')
      if (!v.nome.trim()) falha('nome', 'Informe o nome.')
      return { nome: v.nome.trim() }
    },
    async (token, corpo) => {
      const nova = await chamar<CategoriaDespesa>(token, 'POST', '/api/v1/categorias-despesa', corpo)
      form.reset()
      setRecado(`Categoria ${nova.nome} cadastrada.`)
      repetir()
    },
  )
  return (
    <>
      <Link className="voltar" to="/contas-pagar">Voltar para as contas a pagar</Link>
      <h1>Categorias de despesa</h1>
      {recado && <Aviso tipo="ok">{recado}</Aviso>}
      <form onSubmit={enviar} noValidate aria-label="Nova categoria">
        <Gerais mensagens={gerais} />
        <Campo campo={{ nome: 'nome', rotulo: 'Nome da categoria', maxLength: 60 }} registro={form.register('nome')} erro={form.formState.errors.nome} />
        <div className="acoes">
          <button type="submit" disabled={enviando}>Cadastrar</button>
        </div>
      </form>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {dados && (
        <ul aria-label="Categorias">
          {dados.map((c) => (
            <li key={c.id}>
              {editando === c.id ? (
                <EditarCategoria
                  categoria={c}
                  feito={(atual) => {
                    voltarPara.current = c.id
                    setEditando(null)
                    setRecado(`Categoria ${atual.nome} salva.`)
                    repetir()
                  }}
                  fechar={() => {
                    voltarPara.current = c.id
                    setEditando(null)
                  }}
                />
              ) : (
                <>
                  {c.nome}{!c.ativo && ' (desativada)'}{' '}
                  <Botao variante="secundario" aria-label={`Editar a categoria ${c.nome}`} data-abre={c.id} onClick={() => { setRecado(''); setEditando(c.id) }}>Editar</Botao>
                </>
              )}
            </li>
          ))}
        </ul>
      )}
    </>
  )
}

function EditarCategoria({ categoria, feito, fechar }: { categoria: CategoriaDespesa; feito: (atual: CategoriaDespesa) => void; fechar: () => void }) {
  const form = useForm({ defaultValues: { nome: categoria.nome, ativo: categoria.ativo } })
  const { enviando, gerais, salvar } = useEnvio(form)
  const { setFocus } = form
  useEffect(() => setFocus('nome'), [setFocus])
  const enviar = salvar(
    (v, falha) => {
      if (!v.nome.trim()) falha('nome', 'Informe o nome.')
      return { nome: v.nome.trim(), ativo: v.ativo }
    },
    async (token, corpo) => feito(await chamar<CategoriaDespesa>(token, 'PATCH', `/api/v1/categorias-despesa/${categoria.id}`, corpo)),
  )
  return (
    <form onSubmit={enviar} onKeyDown={aoEsc(fechar)} noValidate aria-label="Editar categoria">
      <Gerais mensagens={gerais} />
      {/* O id difere do campo do cadastro, que está na mesma página. */}
      <Campo campo={{ nome: 'editar-nome', rotulo: 'Novo nome', maxLength: 60 }} registro={form.register('nome')} erro={form.formState.errors.nome} />
      <label className="marca-linha">
        <input type="checkbox" {...form.register('ativo')} /> Ativa (aparece nas despesas novas)
      </label>
      <div className="acoes">
        <Botao variante="secundario" onClick={fechar}>Voltar</Botao>
        <button type="submit" disabled={enviando}>Salvar categoria</button>
      </div>
    </form>
  )
}
