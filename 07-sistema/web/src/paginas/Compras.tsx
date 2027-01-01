import { useEffect, useRef, useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useLocation, useNavigate, useParams, useSearchParams } from 'react-router'
import { chamar, ErroDaApi, type Compra, type CompraResumo, type Necessidade, type Necessidades, type Pagina } from '../api/cliente'
import { Aviso } from '../componentes/Aviso'
import { Botao } from '../componentes/Botao'
import { Campo } from '../componentes/Campo'
import { Espera } from '../componentes/Consulta'
import { Dialogo } from '../componentes/Dialogo'
import { DialogoConfirmacao } from '../componentes/DialogoConfirmacao'
import { Gerais } from '../componentes/Gerais'
import type { Recado } from '../componentes/useAcaoNoPedido'
import { useConsulta } from '../componentes/useConsulta'
import { useEnvio } from '../componentes/useEnvio'
import { lerAndamento, PASSOS } from '../compras/jaRecebida'
import { avisoDeNumero, dia, emReais, hoje, lerNumero, paraCampo } from '../numeros'
import { useSessao } from '../sessao'

const TAMANHO = 20
const SITUACOES: Record<string, string> = { rascunho: 'Rascunho', enviada: 'Enviada', recebida_parcial: 'Recebida em parte', recebida: 'Recebida', cancelada: 'Cancelada' }

function useTitulo(titulo: string) {
  useEffect(() => {
    document.title = `${titulo} - Maunz`
  }, [titulo])
}

const quantidade = (valor: number | string, unidade: string) => `${paraCampo(valor)} ${unidade}`

export function Compras() {
  useTitulo('Compras')
  const pendente = lerAndamento()
  return (
    <>
      <h1>Compras</h1>
      {pendente && (
        <Aviso tipo="erro">
          <p>Há uma compra já recebida pela metade: falta {PASSOS[pendente.passo]}.</p>
          <Botao para="/compras/recebida">Continuar a compra</Botao>
        </Aviso>
      )}
      <div className="acoes">
        <Botao variante="secundario" para="/compras/nova">Nova compra</Botao>
        {!pendente && <Botao variante="secundario" para="/compras/recebida">Compra já recebida</Botao>}
      </div>
      <OQueComprar />
      <Lista />
    </>
  )
}

function OQueComprar() {
  const [params, setParams] = useSearchParams()
  // Estado próprio: o endereço muda numa transição, e a caixa voltaria a desmarcada por um instante.
  const [minimo, setMinimo] = useState(params.get('minimo') === '1')
  const { dados, erro, repetir } = useConsulta(`necessidades ${minimo}`, (t, sinal) =>
    chamar<Necessidades>(t, 'GET', `/api/v1/compras/necessidades?incluirMinimo=${minimo}`, undefined, sinal))
  function marcar(valor: boolean) {
    setMinimo(valor)
    const novos = new URLSearchParams(params)
    if (valor) novos.set('minimo', '1')
    else novos.delete('minimo')
    setParams(novos, { replace: true })
  }
  return (
    <section aria-labelledby="titulo-comprar" className="secao">
      <h2 id="titulo-comprar">O que comprar</h2>
      <label className="marca-linha">
        <input type="checkbox" checked={minimo} onChange={(e) => marcar(e.target.checked)} />
        Repor também o estoque mínimo
      </label>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {dados && dados.fornecedores.length === 0 && dados.semFornecedor.length === 0 && <p>Nada a comprar agora.</p>}
      {dados?.fornecedores.map((f) => (
        <section key={f.fornecedorId} className="bloco" aria-label={f.nome}>
          <h3>{f.nome}</h3>
          <ul>
            {f.insumos.map((i) => <Linha key={i.insumoId} i={i} />)}
          </ul>
          <Botao para={`/compras/nova?fornecedor=${f.fornecedorId}${minimo ? '&minimo=1' : ''}`}>Montar a compra</Botao>
        </section>
      ))}
      {dados && dados.semFornecedor.length > 0 && (
        <section className="bloco" aria-label="Sem fornecedor principal">
          <h3>Sem fornecedor principal</h3>
          <ul>
            {dados.semFornecedor.map((i) => <Linha key={i.insumoId} i={i} ligar />)}
          </ul>
        </section>
      )}
      {dados && dados.previsao.length > 0 && (
        <p>Aguardando sinal (não entra na conta): {dados.previsao.map((p) => `${p.nome}, ${quantidade(p.quantidade, p.unidade)}`).join('; ')}.</p>
      )}
      {dados && dados.itensSemConsumo.length > 0 && (
        <p>Peças sem consumo gravado, fora da conta: {dados.itensSemConsumo.map((i) => `pedido ${i.numero}, item ${i.sequencia}`).join('; ')}.</p>
      )}
    </section>
  )
}

function Linha({ i, ligar }: { i: Necessidade; ligar?: boolean }) {
  return (
    <li>
      {ligar ? <Link to={`/insumos/${i.insumoId}`}>{i.nome}</Link> : i.nome}: {quantidade(i.quantidadeComprar, i.unidade)}
      {i.embalagens != null && Number(i.quantidadePorEmbalagem) !== 1 && ` (${paraCampo(i.embalagens)} embalagens de ${quantidade(i.quantidadePorEmbalagem!, i.unidade)})`}
      {i.pedidos.length > 0 && `, para ${i.pedidos.map((p) => `o pedido ${p.numero}`).join(' e ')}`}
    </li>
  )
}

function Lista() {
  const [params, setParams] = useSearchParams()
  const status = params.get('status') ?? ''
  const pagina = Math.max(1, Number(params.get('pagina')) || 1)
  const { dados, erro, repetir } = useConsulta(`compras ${status} ${pagina}`, (t, sinal) =>
    chamar<Pagina<CompraResumo>>(t, 'GET', `/api/v1/compras?${new URLSearchParams({ ...(status ? { status } : {}), pagina: String(pagina), tamanho: String(TAMANHO) })}`, undefined, sinal))
  function trocar(nome: string, valor: string) {
    const novos = new URLSearchParams(params)
    if (valor) novos.set(nome, valor)
    else novos.delete(nome)
    if (nome !== 'pagina') novos.delete('pagina')
    setParams(novos, { replace: true })
  }
  const paginas = dados ? Math.max(1, Math.ceil(Number(dados.total) / TAMANHO)) : 1
  return (
    <section aria-labelledby="titulo-lista" className="secao">
      <h2 id="titulo-lista">Compras feitas</h2>
      <div className="campo">
        <label htmlFor="filtro-status">Situação</label>
        <select id="filtro-status" value={status} onChange={(e) => trocar('status', e.target.value)}>
          <option value="">Todas</option>
          {Object.entries(SITUACOES).map(([valor, texto]) => <option key={valor} value={valor}>{texto}</option>)}
        </select>
      </div>
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {dados?.itens.length === 0 && <p>Nenhuma compra.</p>}
      {dados && dados.itens.length > 0 && (
        <ul className="cartoes" aria-label="Compras">
          {dados.itens.map((c) => (
            <li key={c.id}>
              <article className="cartao" aria-label={`Compra ${c.numero}`}>
                <h3><Link className="link-alvo" to={`/compras/${c.id}`}>Compra {c.numero}</Link></h3>
                <p>{c.fornecedor}</p>
                <p>{SITUACOES[c.status]}{c.previsao && `, previsão ${dia(c.previsao)}`}</p>
                <p>Total: {emReais(c.total)}</p>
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
    </section>
  )
}

/** O pedido para mandar ao fornecedor: sem preços nem observação, que são da papelaria. */
function textoParaFornecedor(compra: Compra) {
  const parcial = compra.status === 'recebida_parcial'
  const linhas = compra.itens.flatMap((i) => {
    const total = parcial ? Number(i.quantidadeTotal) - Number(i.recebido) : Number(i.quantidadeTotal)
    if (total <= 0) return []
    const inteiro = parcial || Number(i.quantidadePorEmbalagem) === 1
    const embalagens = `${paraCampo(i.embalagens)} ${Number(i.embalagens) === 1 ? 'embalagem' : 'embalagens'} de ${quantidade(i.quantidadePorEmbalagem, i.unidade)}`
    return [`- ${i.insumo}: ${inteiro ? quantidade(total, i.unidade) : `${embalagens} (${quantidade(total, i.unidade)})`}`]
  })
  const abre = parcial ? 'Olá! Ainda falta chegar do meu pedido:' : 'Olá! Gostaria de fazer este pedido:'
  return [abre, ...linhas, '', parcial ? 'Pode me dizer quando chega?' : 'Pode confirmar o preço e o prazo?'].join('\n')
}

function TextoParaCopiar({ compra }: { compra: Compra }) {
  const texto = textoParaFornecedor(compra)
  const caixa = useRef<HTMLTextAreaElement>(null)
  const [recado, setRecado] = useState('')
  async function copiar() {
    try {
      await navigator.clipboard.writeText(texto)
      setRecado('Texto copiado. Cole na conversa do WhatsApp.')
    } catch {
      caixa.current?.select()
      setRecado('Não deu para copiar sozinho. O texto está selecionado: copie por ele.')
    }
  }
  return (
    <section aria-labelledby="titulo-whatsapp" className="secao">
      <h2 id="titulo-whatsapp">Pedido para o fornecedor</h2>
      <div className="campo">
        <label htmlFor="texto-whatsapp">Texto</label>
        <textarea id="texto-whatsapp" ref={caixa} readOnly rows={compra.itens.length + 4} value={texto} />
      </div>
      <Botao variante="secundario" onClick={() => void copiar()}>Copiar para o WhatsApp</Botao>
      {recado && <p role="status">{recado}</p>}
    </section>
  )
}

export function TelaCompra() {
  const { id = '' } = useParams()
  const { token } = useSessao()
  const navegar = useNavigate()
  const chegada = useLocation().state as { recado?: string } | null
  const { dados, erro, repetir } = useConsulta(`compra ${id}`, (t, sinal) => chamar<Compra>(t, 'GET', `/api/v1/compras/${id}`, undefined, sinal))
  const [nova, setNova] = useState<Compra | null>(null)
  const [recado, setRecado] = useState<Recado | null>(chegada?.recado ? { tipo: 'ok', texto: chegada.recado } : null)
  const [aberto, setAberto] = useState<'receber' | 'enviar' | 'apagar' | 'cancelar' | null>(null)
  const [ocupado, setOcupado] = useState(false)
  const compra = nova ?? dados
  useTitulo(compra ? `Compra ${compra.numero}` : 'Compra')

  function feito(atualizada: Compra, texto: string) {
    setAberto(null)
    setNova(atualizada)
    setRecado({ tipo: 'ok', texto })
  }
  /** 409: nada é repetido sozinho; avisa e relê. */
  function conflito(motivo: string) {
    setAberto(null)
    setNova(null)
    setRecado({ tipo: 'erro', texto: `${motivo} Confira como está agora antes de tentar de novo.` })
    repetir()
  }
  async function agir(acao: (token: string) => Promise<void>) {
    setAberto(null)
    setRecado(null)
    setOcupado(true)
    try {
      await acao(await token())
    } catch (e) {
      if (e instanceof ErroDaApi && e.status === 409) conflito(e.message)
      else setRecado({ tipo: 'erro', texto: e instanceof ErroDaApi ? (Object.values(e.erros).flat().join(' ') || e.message) : 'Algo deu errado. Tente de novo.' })
    } finally {
      setOcupado(false)
    }
  }
  const enviar = () => agir(async (t) => feito(await chamar<Compra>(t, 'POST', `/api/v1/compras/${id}/envio`, { versao: compra!.versao }), 'Compra marcada como enviada.'))
  const apagar = () => agir(async (t) => {
    await chamar(t, 'DELETE', `/api/v1/compras/${id}`)
    navegar('/compras', { replace: true })
  })

  const voltar = <Link className="voltar" to="/compras">Voltar para as compras</Link>
  if (!compra) return <>{voltar}<Espera erro={erro} repetir={repetir} /></>
  const aguardando = compra.status === 'enviada' || compra.status === 'recebida_parcial'
  const rascunho = compra.status === 'rascunho'
  return (
    <>
      {voltar}
      <h1>Compra {compra.numero}</h1>
      {recado && <Aviso tipo={recado.tipo}>{recado.texto}</Aviso>}
      <p>Fornecedor: {compra.fornecedor}</p>
      <p>Situação: <strong>{SITUACOES[compra.status]}</strong></p>
      {compra.previsao && <p>Previsão de entrega: {dia(compra.previsao)}</p>}
      {compra.observacao && <p className="texto-livre">{compra.observacao}</p>}
      <ul className="cartoes" aria-label="Itens da compra">
        {compra.itens.map((i) => (
          <li key={i.id} className="cartao">
            <h2>{i.insumo}</h2>
            <p>
              {quantidade(i.quantidadeTotal, i.unidade)}
              {Number(i.quantidadePorEmbalagem) !== 1 && ` (${paraCampo(i.embalagens)} embalagens de ${quantidade(i.quantidadePorEmbalagem, i.unidade)})`}, {emReais(i.precoTotal)}
            </p>
            {Number(i.recebido) > 0 && <p>Recebido: {quantidade(i.recebido, i.unidade)}</p>}
            {i.pedidos.length > 0 && <p>Para: {i.pedidos.map((p) => `pedido ${p.numero} (${quantidade(p.quantidade, i.unidade)})`).join(', ')}</p>}
          </li>
        ))}
      </ul>
      <p><strong>Total: {emReais(compra.total)}</strong></p>
      {aberto === 'receber' && <Recebimento compra={compra} feito={feito} conflito={conflito} fechar={() => setAberto(null)} />}
      {aberto !== 'receber' && (
        <div className="acoes">
          {rascunho && <Botao disabled={ocupado} onClick={() => setAberto('enviar')}>Marcar como enviada</Botao>}
          {rascunho && <Botao variante="secundario" para={`/compras/${id}/editar`}>Editar</Botao>}
          {aguardando && <Botao onClick={() => { setRecado(null); setAberto('receber') }}>Receber</Botao>}
          {rascunho && <Botao variante="perigo" disabled={ocupado} onClick={() => setAberto('apagar')}>Apagar rascunho</Botao>}
          {aguardando && <Botao variante="perigo" disabled={ocupado} onClick={() => setAberto('cancelar')}>Cancelar compra</Botao>}
        </div>
      )}
      {(rascunho || aguardando) && <TextoParaCopiar compra={compra} />}
      <DialogoConfirmacao aberto={aberto === 'enviar'} titulo="Marcar como enviada?" confirmar="Marcar como enviada" cancelar="Voltar" aoConfirmar={() => void enviar()} aoFechar={() => setAberto(null)}>
        <p>Faça isso depois de mandar o pedido ao fornecedor. A compra não pode mais ser editada.</p>
      </DialogoConfirmacao>
      <DialogoConfirmacao aberto={aberto === 'apagar'} titulo="Apagar o rascunho?" confirmar="Apagar" cancelar="Voltar" aoConfirmar={() => void apagar()} aoFechar={() => setAberto(null)}>
        <p>A compra {compra.numero} deixa de existir. Não dá para desfazer.</p>
      </DialogoConfirmacao>
      {aberto === 'cancelar' && <Cancelamento compra={compra} feito={feito} conflito={conflito} fechar={() => setAberto(null)} />}
    </>
  )
}

type Lancamento = { compra: Compra; feito: (compra: Compra, texto: string) => void; conflito: (motivo: string) => void; fechar: () => void }

function Cancelamento({ compra, feito, conflito, fechar }: Lancamento) {
  const form = useForm({ defaultValues: { motivo: '' } })
  const { enviando, gerais, salvar } = useEnvio(form)
  const enviar = salvar(
    (v, falha) => {
      if (!v.motivo.trim()) falha('motivo', 'Informe o motivo do cancelamento.')
      return { motivo: v.motivo.trim(), versao: compra.versao }
    },
    async (token, corpo) => {
      try {
        feito(await chamar<Compra>(token, 'POST', `/api/v1/compras/${compra.id}/cancelamento`, corpo), 'Compra cancelada.')
      } catch (erro) {
        if (!(erro instanceof ErroDaApi) || erro.status !== 409) throw erro
        conflito(erro.message)
      }
    },
  )
  return (
    <Dialogo aberto titulo={`Cancelar a compra ${compra.numero}?`} aoFechar={fechar}>
      <form onSubmit={enviar} noValidate>
        <p>O que falta deixa de ser esperado; o que já chegou continua no estoque. Não dá para desfazer.</p>
        <Gerais mensagens={gerais} />
        <Campo campo={{ nome: 'motivo', rotulo: 'Motivo do cancelamento', tipo: 'area', maxLength: 500 }} registro={form.register('motivo')} erro={form.formState.errors.motivo} />
        <div className="acoes">
          <Botao variante="secundario" onClick={fechar}>Voltar</Botao>
          <button type="submit" className="perigo" disabled={enviando}>Cancelar a compra</button>
        </div>
      </form>
    </Dialogo>
  )
}

type Chegada = { recebidoEm: string; itens: { itemId: string; quantidade: number }[]; confirmarExcedente: boolean }

function Recebimento({ compra, feito, conflito, fechar }: Lancamento) {
  const falta = (i: Compra['itens'][number]) => Math.max(0, Math.round((Number(i.quantidadeTotal) - Number(i.recebido)) * 1000) / 1000)
  const form = useForm({ defaultValues: { recebidoEm: hoje(), itens: compra.itens.map((i) => ({ quantidade: falta(i) ? paraCampo(falta(i)) : '' })) } })
  const { enviando, gerais, setGerais, salvar } = useEnvio(form)
  // A mesma chave em toda nova tentativa deste recebimento: repetir não grava duas vezes.
  const [chave] = useState(() => crypto.randomUUID())
  const [excedente, setExcedente] = useState<Chegada | null>(null)
  const { errors } = form.formState

  async function mandar(token: string, corpo: Chegada) {
    try {
      const atualizada = await chamar<Compra>(token, 'POST', `/api/v1/compras/${compra.id}/recebimentos`, corpo, undefined, chave)
      feito(atualizada, atualizada.status === 'recebida' ? 'Compra recebida por inteiro.' : 'Recebimento registrado; ainda falta material.')
    } catch (erro) {
      if (erro instanceof ErroDaApi && erro.status === 409) return conflito(erro.message)
      if (erro instanceof ErroDaApi && !corpo.confirmarExcedente && Object.values(erro.erros).flat().some((m) => m.includes('excedente')))
        return setExcedente(corpo)
      throw erro
    }
  }

  const enviar = salvar((v, falha): Chegada => {
    const itens = v.itens.flatMap((linha, n) => {
      const q = lerNumero(linha.quantidade, 3)
      if (q === undefined) falha(`itens.${n}.quantidade`, avisoDeNumero(linha.quantidade, '2,5'))
      return q ? [{ itemId: compra.itens[n].id, quantidade: q }] : []
    })
    if (!v.recebidoEm) falha('recebidoEm', 'Informe a data do recebimento.')
    return { recebidoEm: v.recebidoEm, itens, confirmarExcedente: false }
  }, async (token, corpo) => {
    // O servidor aponta o item pela posição no envio, que pula os vazios: a falta de todos é dita aqui.
    if (corpo.itens.length === 0) return setGerais(['Informe a quantidade de ao menos um item.'])
    await mandar(token, corpo)
  })

  function confirmar() {
    const corpo = { ...excedente!, confirmarExcedente: true }
    setExcedente(null)
    void salvar(() => corpo, mandar)()
  }

  return (
    <form onSubmit={enviar} noValidate aria-label="Receber compra" className="secao">
      <h2>Receber</h2>
      <p>Confira o que chegou. Deixe em branco o que não veio.</p>
      <Gerais mensagens={gerais} />
      {compra.itens.map((i, n) => (
        <Campo
          key={i.id}
          campo={{
            nome: `itens.${n}.quantidade`, rotulo: `${i.insumo} (${i.unidade})`, inputMode: 'decimal',
            dica: `Falta ${quantidade(falta(i), i.unidade)}${Number(i.quantidadePorEmbalagem) !== 1 ? `; a embalagem tem ${quantidade(i.quantidadePorEmbalagem, i.unidade)}` : ''}.`,
          }}
          registro={form.register(`itens.${n}.quantidade`)} erro={errors.itens?.[n]?.quantidade}
        />
      ))}
      <div className="campo">
        <label htmlFor="campo-recebidoEm">Data do recebimento</label>
        <input id="campo-recebidoEm" type="date" max={hoje()} aria-invalid={errors.recebidoEm ? true : undefined} {...form.register('recebidoEm')} />
        {errors.recebidoEm && <p className="erro">{errors.recebidoEm.message}</p>}
      </div>
      <div className="acoes">
        <Botao variante="secundario" onClick={fechar}>Voltar</Botao>
        <button type="submit" disabled={enviando}>Registrar recebimento</button>
      </div>
      <DialogoConfirmacao aberto={!!excedente} titulo="Receber mais do que o pedido?" confirmar="Registrar o excedente" cancelar="Corrigir" aoConfirmar={confirmar} aoFechar={() => setExcedente(null)}>
        <p>Há quantidade acima do que falta receber. Ela entra no estoque.</p>
      </DialogoConfirmacao>
    </form>
  )
}
