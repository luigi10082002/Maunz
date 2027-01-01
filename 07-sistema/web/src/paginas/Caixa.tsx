import { useEffect, useRef, useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useSearchParams } from 'react-router'
import {
  chamar, ErroDaApi, type Caixa, type CategoriaDespesa, type FluxoDeCaixa, type FormaPagamento, type LancamentoCaixa, type MovimentoCaixa,
} from '../api/cliente'
import { Aviso } from '../componentes/Aviso'
import { Botao } from '../componentes/Botao'
import { Campo } from '../componentes/Campo'
import { Carregando, Falha } from '../componentes/Estados'
import { Dialogo } from '../componentes/Dialogo'
import { Gerais } from '../componentes/Gerais'
import { aoEsc, lerValor, useChaves, type Chaves } from '../componentes/lancamento'
import type { Recado } from '../componentes/useAcaoNoPedido'
import { useConsulta } from '../componentes/useConsulta'
import { useEnvio } from '../componentes/useEnvio'
import { dia, emReais, hoje } from '../numeros'
import { porSemana, somar } from '../semanas'

const ORIGENS: Record<string, string> = { recebimento: 'Recebimento', devolucao: 'Devolução', pagamento: 'Pagamento', lancamento: 'Lançamento avulso' }

function useTitulo(titulo: string) {
  useEffect(() => {
    document.title = `${titulo} - Maunz`
  }, [titulo])
}

/** "2027-01" vira o primeiro e o último dia do mês. */
function mesDe(data: string) {
  const [ano, mes] = data.split('-').map(Number)
  const ultimo = new Date(Date.UTC(ano, mes, 0)).getUTCDate()
  return { de: `${data.slice(0, 7)}-01`, ate: `${data.slice(0, 7)}-${ultimo}` }
}

const daCentavos = (valor: number) => emReais(valor / 100)
const diaCurto = (data: string) => dia(data).slice(0, 5)

/** No 422, o motivo vem por campo. */
const Espera = ({ erro, repetir }: { erro?: ErroDaApi; repetir: () => void }) =>
  erro ? <Falha mensagem={Object.values(erro.erros).flat().join(' ') || erro.message} repetir={repetir} /> : <Carregando />

export function CaixaDoPeriodo() {
  useTitulo('Caixa')
  const [params, setParams] = useSearchParams()
  const mes = mesDe(hoje())
  const de = params.get('de') || mes.de
  const ate = params.get('ate') || mes.ate
  const chaves = useChaves()
  const { dados, erro, repetir } = useConsulta(`caixa ${de} ${ate}`, async (t, sinal) => ({
    caixa: await chamar<Caixa>(t, 'GET', `/api/v1/caixa?${new URLSearchParams({ de, ate })}`, undefined, sinal),
    formas: await chamar<FormaPagamento[]>(t, 'GET', '/api/v1/formas-pagamento', undefined, sinal),
  }))
  const [recado, setRecado] = useState<Recado | null>(null)
  const [lancando, setLancando] = useState(false)
  const [estornando, setEstornando] = useState<MovimentoCaixa | null>(null)

  // Quem desiste (Voltar ou Esc) volta ao botão que abriu; ele só reaparece depois que o formulário sai.
  const voltarPara = useRef<string | null>(null)
  useEffect(() => {
    if (!voltarPara.current || lancando || estornando) return
    document.querySelector<HTMLElement>(`[data-abre="${voltarPara.current}"]`)?.focus()
    voltarPara.current = null
  }, [lancando, estornando])

  function fechar() {
    setLancando(false)
    setEstornando(null)
  }
  function desistir() {
    voltarPara.current = estornando?.id ?? 'novo'
    fechar()
  }
  function terminar(tipo: Recado['tipo'], texto: string) {
    fechar()
    setRecado({ tipo, texto })
    repetir()
  }
  const acoes: Acoes = {
    chaves,
    feito: (texto) => terminar('ok', texto),
    conflito: (motivo) => terminar('erro', `${motivo} Confira como está agora antes de tentar de novo.`),
    fechar: desistir,
  }

  function trocar(nome: string, valor: string) {
    const novos = new URLSearchParams(params)
    if (valor) novos.set(nome, valor)
    else novos.delete(nome)
    fechar()
    setRecado(null)
    setParams(novos, { replace: true })
  }

  return (
    <>
      <h1>Caixa</h1>
      <p className="proximo-passo">Confira se o saldo final bate com o do banco.</p>
      <p><Link className="link-alvo" to="/caixa/fluxo">Fluxo previsto</Link></p>
      {recado && <Aviso tipo={recado.tipo}>{recado.texto}</Aviso>}
      {lancando ? (
        <NovoLancamento {...acoes} />
      ) : (
        <div className="acoes">
          <Botao data-abre="novo" onClick={() => { setRecado(null); setEstornando(null); setLancando(true) }}>Novo lançamento</Botao>
        </div>
      )}
      <div className="filtros">
        <div className="campo">
          <label htmlFor="filtro-de">De</label>
          <input id="filtro-de" type="date" value={de} onChange={(e) => trocar('de', e.target.value)} />
        </div>
        <div className="campo">
          <label htmlFor="filtro-ate">Até</label>
          <input id="filtro-ate" type="date" value={ate} onChange={(e) => trocar('ate', e.target.value)} />
        </div>
      </div>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {dados && (
        <Periodo caixa={dados.caixa} formas={dados.formas} estornar={(m) => { setRecado(null); setLancando(false); setEstornando(m) }} />
      )}
      {estornando && <Estorno movimento={estornando} {...acoes} />}
    </>
  )
}

function Periodo({ caixa, formas, estornar }: { caixa: Caixa; formas: FormaPagamento[]; estornar: (m: MovimentoCaixa) => void }) {
  const semanas = porSemana(caixa.linhas, caixa.de, caixa.ate)
  const resultados = semanas.map((s) => somar(s.itens.map((m) => m.valor)))
  const saldos = resultados.map((_, i) => somar([caixa.saldoAnterior]) + resultados.slice(0, i + 1).reduce((a, b) => a + b, 0))
  const nomeDaForma = (forma: string) => formas.find((f) => f.forma === forma)?.nome ?? forma
  return (
    <>
      <dl className="valores" aria-label="Resumo do período">
        <dt>Saldo anterior</dt><dd>{emReais(caixa.saldoAnterior)}</dd>
        <dt>Recebimentos</dt><dd>{emReais(caixa.entradas)}</dd>
        <dt>Pagamentos e devoluções</dt><dd>{emReais(-Number(caixa.saidas) || 0)}</dd>
        <dt>Lançamentos avulsos</dt><dd>{emReais(caixa.avulsos)}</dd>
        <dt className="total">Saldo final</dt><dd className="total">{emReais(caixa.saldoFinal)}</dd>
      </dl>
      {semanas.length === 0 && <p>Nenhum movimento neste período.</p>}
      {semanas.map((semana, i) => {
        const titulo = `Semana de ${diaCurto(semana.de)} a ${diaCurto(semana.ate)}`
        return (
          <section key={semana.de} aria-label={titulo}>
            <h2>{titulo}</h2>
            <table className="movimentos">
              <thead>
                <tr><th scope="col">Dia</th><th scope="col">Movimento</th><th scope="col">Valor</th></tr>
              </thead>
              <tbody>
                {semana.itens.map((m) => (
                  <tr key={m.id}>
                    <td>{diaCurto(m.data)}</td>
                    <td>
                      {m.descricao}
                      <span className="dica">{ORIGENS[m.origem] ?? m.origem}{m.forma && `, ${nomeDaForma(m.forma)}`}</span>
                      {/* Os outros movimentos se estornam onde foram registrados. */}
                      {m.origem === 'lancamento' && (
                        <Botao variante="secundario" data-abre={m.id} aria-label={`Estornar ${m.descricao}`} onClick={() => estornar(m)}>Estornar</Botao>
                      )}
                    </td>
                    <td>{emReais(m.valor)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <dl className="valores">
              <dt>Resultado da semana</dt><dd>{daCentavos(resultados[i])}</dd>
              <dt>Saldo ao fim da semana</dt><dd>{daCentavos(saldos[i])}</dd>
            </dl>
          </section>
        )
      })}
      {semanas.length > 0 && (
        <dl className="valores secao">
          <dt className="total">Total das semanas</dt><dd className="total">{daCentavos(resultados.reduce((a, b) => a + b, 0))}</dd>
        </dl>
      )}
    </>
  )
}

type Acoes = {
  chaves: Chaves
  feito: (texto: string) => void
  /** 409: nada a repetir; relê e mostra o motivo. */
  conflito: (motivo: string) => void
  fechar: () => void
}

/** Manda com a chave do lançamento, que se repete até o servidor resolver. */
async function lancar(token: string, corpo: unknown, qual: string, { chaves, conflito }: Acoes, feito: (l: LancamentoCaixa) => void) {
  try {
    const gravado = await chamar<LancamentoCaixa>(token, 'POST', '/api/v1/caixa/lancamentos', corpo, undefined, chaves.de(qual))
    chaves.renovar(qual)
    feito(gravado)
  } catch (erro) {
    if (!(erro instanceof ErroDaApi) || erro.status !== 409) throw erro
    chaves.renovar(qual)
    conflito(erro.message)
  }
}

function NovoLancamento(acoes: Acoes) {
  const { dados, erro, repetir } = useConsulta('categorias do caixa', async (t, sinal) =>
    (await chamar<CategoriaDespesa[]>(t, 'GET', '/api/v1/categorias-despesa', undefined, sinal)).filter((c) => c.ativo))
  const form = useForm({ defaultValues: { tipo: '', valor: '', data: hoje(), descricao: '', categoriaId: '' } })
  const { enviando, gerais, salvar } = useEnvio(form)
  const { setFocus } = form
  useEffect(() => {
    if (dados) setFocus('tipo')
  }, [dados, setFocus])

  const enviar = salvar(
    (v, falha) => {
      const valor = lerValor(v.valor, 'valor', falha)
      if (!v.tipo) falha('tipo', 'Escolha entrada ou saída.')
      if (valor === null) falha('valor', 'Informe o valor.')
      else if (valor !== undefined && valor <= 0) falha('valor', 'Informe um valor maior que zero.')
      if (!v.data) falha('data', 'Informe a data.')
      else if (v.data > hoje()) falha('data', 'A data do lançamento não pode ser futura.')
      if (!v.descricao.trim()) falha('descricao', 'Informe a descrição.')
      return { data: v.data, valor: v.tipo === 'saida' ? -valor! : valor, descricao: v.descricao.trim(), categoriaId: v.categoriaId || null }
    },
    (token, corpo) => lancar(token, corpo, 'novo', acoes, (l) => acoes.feito(`Lançamento de ${emReais(l.valor)} em ${dia(l.data)} registrado.`)),
  )

  if (!dados) return <Espera erro={erro} repetir={repetir} />
  const { errors } = form.formState
  return (
    <form onSubmit={enviar} onKeyDown={aoEsc(acoes.fechar)} noValidate aria-label="Novo lançamento">
      <Gerais mensagens={gerais} />
      <Campo campo={{ nome: 'tipo', rotulo: 'Tipo', tipo: 'lista', opcoes: [{ valor: '', texto: 'Escolha' }, { valor: 'entrada', texto: 'Entrada' }, { valor: 'saida', texto: 'Saída' }] }} registro={form.register('tipo')} erro={errors.tipo} />
      <Campo campo={{ nome: 'valor', rotulo: 'Valor (R$)', inputMode: 'decimal' }} registro={form.register('valor')} erro={errors.valor} />
      <div className="campo">
        <label htmlFor="campo-data">Data</label>
        <input id="campo-data" type="date" max={hoje()} aria-invalid={errors.data ? true : undefined} {...form.register('data')} />
        {errors.data && <p className="erro">{errors.data.message}</p>}
      </div>
      <Campo campo={{ nome: 'descricao', rotulo: 'Descrição', maxLength: 200, dica: 'Por exemplo: saldo inicial, aporte ou retirada.' }} registro={form.register('descricao')} erro={errors.descricao} />
      <Campo campo={{ nome: 'categoriaId', rotulo: 'Categoria (se houver)', tipo: 'lista', opcoes: [{ valor: '', texto: 'Nenhuma' }, ...dados.map((c) => ({ valor: c.id, texto: c.nome }))] }} registro={form.register('categoriaId')} erro={errors.categoriaId} />
      <div className="acoes">
        <Botao variante="secundario" onClick={acoes.fechar}>Voltar</Botao>
        <button type="submit" disabled={enviando}>Registrar lançamento</button>
      </div>
    </form>
  )
}

function Estorno({ movimento, ...acoes }: Acoes & { movimento: MovimentoCaixa }) {
  const form = useForm({ defaultValues: { motivo: '' } })
  const { enviando, gerais, salvar } = useEnvio(form)
  const enviar = salvar(
    (v, falha) => {
      if (!v.motivo.trim()) falha('motivo', 'Informe o motivo do estorno.')
      return { estornaId: movimento.id, descricao: v.motivo.trim() }
    },
    (token, corpo) => lancar(token, corpo, `estorno ${movimento.id}`, acoes, () => acoes.feito(`Lançamento ${movimento.descricao} estornado.`)),
  )
  // O motivo vai como descrição do estorno.
  const erro = form.formState.errors.motivo
  return (
    <Dialogo aberto titulo={`Estornar ${emReais(movimento.valor)} de ${dia(movimento.data)}?`} aoFechar={acoes.fechar}>
      <form onSubmit={enviar} noValidate>
        <p>Use para um lançamento registrado errado: ele e o estorno saem do caixa, mesmo de um mês já conferido. Não dá para desfazer.</p>
        <Gerais mensagens={gerais} />
        <Campo campo={{ nome: 'motivo', rotulo: 'Motivo do estorno', tipo: 'area', maxLength: 200 }} registro={form.register('motivo')} erro={erro} />
        <div className="acoes">
          <Botao variante="secundario" onClick={acoes.fechar}>Voltar</Botao>
          <button type="submit" className="perigo" disabled={enviando}>Estornar</button>
        </div>
      </form>
    </Dialogo>
  )
}

/** Oito semanas à frente, se o endereço não disser até quando. */
const emOitoSemanas = () => new Date(Date.parse(`${hoje()}T00:00:00Z`) + 56 * 86_400_000).toISOString().slice(0, 10)

export function FluxoPrevisto() {
  useTitulo('Fluxo previsto')
  const [params, setParams] = useSearchParams()
  const ate = params.get('ate') || emOitoSemanas()
  const { dados, erro, repetir } = useConsulta(`fluxo ${ate}`, (t, sinal) =>
    chamar<FluxoDeCaixa>(t, 'GET', `/api/v1/caixa/fluxo?${new URLSearchParams({ ate })}`, undefined, sinal))
  return (
    <>
      <h1>Fluxo previsto</h1>
      <p className="proximo-passo">Veja se o dinheiro cobre as contas das próximas semanas.</p>
      <p className="dica">O que está vencido conta hoje.</p>
      <p><Link className="link-alvo" to="/caixa">Voltar ao caixa</Link></p>
      <div className="filtros">
        <div className="campo">
          <label htmlFor="filtro-ate">Até</label>
          <input id="filtro-ate" type="date" min={hoje()} value={ate} onChange={(e) => setParams(e.target.value ? { ate: e.target.value } : {}, { replace: true })} />
        </div>
      </div>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {dados && (
        <>
          <dl className="valores" aria-label="Resumo do fluxo">
            <dt>Saldo de hoje</dt><dd>{emReais(dados.saldoAtual)}</dd>
            <dt className="total">Saldo previsto em {dia(dados.ate)}</dt><dd className="total">{emReais(dados.saldoFinal)}</dd>
            {Number(dados.semVencimento) > 0 && (<><dt>A receber sem vencimento, fora dos saldos</dt><dd>{emReais(dados.semVencimento)}</dd></>)}
          </dl>
          {dados.dias.length === 0 && <p>Nada a receber nem a pagar até essa data.</p>}
          <ul className="cartoes" aria-label="Semanas">
            {porSemana(dados.dias, dados.hoje, dados.ate).map((semana) => {
              const titulo = `Semana de ${diaCurto(semana.de)} a ${diaCurto(semana.ate)}`
              return (
                <li key={semana.de}>
                  <article className="cartao" aria-label={titulo}>
                    <h2>{titulo}</h2>
                    <p>A receber: {daCentavos(somar(semana.itens.map((d) => d.aReceber)))}</p>
                    <p>A pagar: {daCentavos(somar(semana.itens.map((d) => d.aPagar)))}</p>
                    <p>Saldo ao fim da semana: {emReais(semana.itens[semana.itens.length - 1].saldo)}</p>
                  </article>
                </li>
              )
            })}
          </ul>
        </>
      )}
    </>
  )
}
