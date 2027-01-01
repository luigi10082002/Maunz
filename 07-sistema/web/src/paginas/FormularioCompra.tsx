import { useCallback, useEffect, useState } from 'react'
import { useFieldArray, useForm, useWatch } from 'react-hook-form'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router'
import { buscarTodos, chamar, ErroDaApi, type Compra, type CompraEntrada, type Fornecedor, type Insumo, type Necessidades } from '../api/cliente'
import { Aviso } from '../componentes/Aviso'
import { AvisoDeConflito, AvisoDeSaida } from '../componentes/Avisos'
import { Botao } from '../componentes/Botao'
import { Campo } from '../componentes/Campo'
import { Espera } from '../componentes/Consulta'
import { DialogoConfirmacao } from '../componentes/DialogoConfirmacao'
import { Gerais } from '../componentes/Gerais'
import { useConsulta } from '../componentes/useConsulta'
import { useEnvio } from '../componentes/useEnvio'
import { continuar, esquecerAndamento, lerAndamento, novoAndamento, PASSOS, type Andamento } from '../compras/jaRecebida'
import { avisoDeNumero, hoje, lerNumero, paraCampo } from '../numeros'
import { useSessao } from '../sessao'

type Modo = 'nova' | 'editar' | 'recebida'
const TITULOS = { nova: 'Nova compra', editar: 'Editar compra', recebida: 'Compra já recebida' }

type Item = { insumoId: string; embalagens: string; precoTotal: string; ligar: boolean; pedidos: { pedidoId: string; numero: number; quantidade: number }[] }
type Valores = { fornecedorId: string; previsao: string; observacao: string; recebidoEm: string; itens: Item[] }

const itemVazio = (): Item => ({ insumoId: '', embalagens: '', precoTotal: '', ligar: false, pedidos: [] })
const pedidosDe = (lista: { pedidoId: string; numero: number | string; quantidade: number | string }[]) =>
  lista.map((p) => ({ pedidoId: p.pedidoId, numero: Number(p.numero), quantidade: Number(p.quantidade) }))

const deCompra = (c: Compra): Valores => ({
  fornecedorId: c.fornecedorId,
  previsao: c.previsao ?? '',
  observacao: c.observacao ?? '',
  recebidoEm: '',
  itens: c.itens.map((i) => ({ insumoId: i.insumoId, embalagens: paraCampo(i.embalagens), precoTotal: paraCampo(i.precoTotal, 2), ligar: i.pedidos.length > 0, pedidos: pedidosDe(i.pedidos) })),
})

/** O que a sugestão manda comprar do fornecedor, com os pedidos que esperam o material. */
function daSugestao(n: Necessidades, fornecedorId: string): Item[] {
  const fornecedor = n.fornecedores.find((f) => f.fornecedorId === fornecedorId)
  return (fornecedor?.insumos ?? []).map((i) => ({ insumoId: i.insumoId, embalagens: paraCampo(i.embalagens), precoTotal: '', ligar: i.pedidos.length > 0, pedidos: pedidosDe(i.pedidos) }))
}

export function FormularioCompra({ modo }: { modo: Modo }) {
  const titulo = TITULOS[modo]
  useEffect(() => {
    document.title = `${titulo} - Maunz`
  }, [titulo])
  const [pendente, setPendente] = useState(() => (modo === 'recebida' ? lerAndamento() : null))
  return (
    <>
      <Link className="voltar" to="/compras">Voltar para as compras</Link>
      <h1>{titulo}</h1>
      {pendente ? <Retomar andamento={pendente} desistiu={() => setPendente(null)} /> : <Carregar modo={modo} parou={() => setPendente(lerAndamento())} />}
    </>
  )
}

function useConcluir() {
  const navegar = useNavigate()
  return useCallback((compra: Compra) => navegar(`/compras/${compra.id}`, { replace: true, state: { recado: `Compra ${compra.numero} criada, enviada e recebida.` } }), [navegar])
}

const motivoDe = (erro: unknown) => (erro instanceof ErroDaApi ? Object.values(erro.erros).flat().join(' ') || erro.message : 'Algo deu errado.')

function Retomar({ andamento, desistiu }: { andamento: Andamento & { motivo?: string }; desistiu: () => void }) {
  const { token } = useSessao()
  const concluir = useConcluir()
  const [atual, setAtual] = useState(andamento)
  const [motivo, setMotivo] = useState('')
  const [ocupado, setOcupado] = useState(false)
  const [desistindo, setDesistindo] = useState(false)

  async function seguir() {
    if (ocupado) return
    setOcupado(true)
    setMotivo('')
    const a = { ...atual }
    try {
      concluir(await continuar(await token(), a))
    } catch (erro) {
      setAtual(a)
      setMotivo(motivoDe(erro))
      setOcupado(false)
    }
  }

  return (
    <>
      <Aviso tipo="erro">
        <p>
          A compra parou no passo {atual.passo} de 3: {PASSOS[atual.passo]}.
          {atual.numero ? ` A compra ${atual.numero} já existe e não será criada de novo.` : ''}
        </p>
        {motivo && <p>{motivo}</p>}
      </Aviso>
      <div className="acoes">
        <Botao disabled={ocupado} onClick={() => void seguir()}>{ocupado ? 'Continuando...' : 'Continuar de onde parou'}</Botao>
        {atual.compraId && <Botao variante="secundario" para={`/compras/${atual.compraId}`}>Ver a compra</Botao>}
        <Botao variante="perigo" disabled={ocupado} onClick={() => setDesistindo(true)}>Desistir</Botao>
      </div>
      <DialogoConfirmacao aberto={desistindo} titulo="Desistir de continuar?" confirmar="Desistir" cancelar="Voltar" aoConfirmar={() => { esquecerAndamento(); desistiu() }} aoFechar={() => setDesistindo(false)}>
        <p>O que já foi gravado continua. Confira a lista de compras e apague ou cancele a compra, se for o caso.</p>
      </DialogoConfirmacao>
    </>
  )
}

type Dados = { fornecedores: Fornecedor[]; insumos: Insumo[]; compra?: Compra; sugestao: Item[] }

function Carregar({ modo, parou }: { modo: Modo; parou: () => void }) {
  const { id = '' } = useParams()
  const [params] = useSearchParams()
  const escolhido = (modo === 'nova' && params.get('fornecedor')) || ''
  const [versaoDaCarga, setVersaoDaCarga] = useState(0)
  const { dados, erro, repetir } = useConsulta(`compra form ${id} ${escolhido} ${versaoDaCarga}`, async (t, sinal): Promise<Dados> => ({
    fornecedores: await buscarTodos<Fornecedor>(t, '/api/v1/fornecedores', sinal),
    insumos: await buscarTodos<Insumo>(t, '/api/v1/insumos', sinal),
    compra: modo === 'editar' ? await chamar<Compra>(t, 'GET', `/api/v1/compras/${id}`, undefined, sinal) : undefined,
    sugestao: escolhido
      ? daSugestao(await chamar<Necessidades>(t, 'GET', `/api/v1/compras/necessidades?incluirMinimo=${params.get('minimo') === '1'}`, undefined, sinal), escolhido)
      : [],
  }))
  if (!dados) return <Espera erro={erro} repetir={repetir} />
  if (dados.compra && dados.compra.status !== 'rascunho')
    return (
      <Aviso tipo="erro">
        <p>Só o rascunho pode ser editado.</p>
        <Botao para={`/compras/${id}`}>Ver a compra</Botao>
      </Aviso>
    )
  const inicial: Valores = dados.compra
    ? deCompra(dados.compra)
    : { fornecedorId: escolhido, previsao: '', observacao: '', recebidoEm: hoje(), itens: dados.sugestao.length > 0 ? dados.sugestao : [itemVazio()] }
  return <Formulario key={versaoDaCarga} modo={modo} dados={dados} inicial={inicial} parou={parou} recarregar={() => setVersaoDaCarga((n) => n + 1)} />
}

function Formulario({ modo, dados, inicial, parou, recarregar }: { modo: Modo; dados: Dados; inicial: Valores; parou: () => void; recarregar: () => void }) {
  const { token } = useSessao()
  const navegar = useNavigate()
  const concluir = useConcluir()
  const form = useForm<Valores>({ defaultValues: inicial })
  const { fields, append, remove } = useFieldArray({ control: form.control, name: 'itens', keyName: 'chave' })
  const itens = useWatch({ control: form.control, name: 'itens' })
  const fornecedorId = useWatch({ control: form.control, name: 'fornecedorId' })
  const envio = useEnvio(form)
  const [versao, setVersao] = useState(dados.compra?.versao)
  const [salva, setSalva] = useState<Compra | null>(null)
  const { errors, isDirty } = form.formState

  // Navega só depois de o aviso de saída ser desligado.
  useEffect(() => {
    if (!salva) return
    if (modo === 'recebida') concluir(salva)
    else navegar(`/compras/${salva.id}`, { replace: true })
  }, [salva, modo, concluir, navegar])

  const salvar = envio.salvar(
    (v, falha) => {
      if (!v.fornecedorId) falha('fornecedorId', 'Escolha o fornecedor.')
      if (modo === 'recebida') {
        if (!v.recebidoEm) falha('recebidoEm', 'Informe a data do recebimento.')
        else if (v.recebidoEm > hoje()) falha('recebidoEm', 'A data do recebimento não pode ser futura.')
      }
      const corpo: CompraEntrada = {
        fornecedorId: v.fornecedorId,
        previsao: v.previsao || null,
        observacao: v.observacao.trim() || null,
        versao,
        itens: v.itens.map((i, n) => {
          const embalagens = lerNumero(i.embalagens, 3)
          const precoTotal = lerNumero(i.precoTotal, 2)
          if (!i.insumoId) falha(`itens.${n}.insumoId`, 'Escolha o insumo.')
          if (!embalagens || embalagens <= 0) falha(`itens.${n}.embalagens`, embalagens === undefined ? avisoDeNumero(i.embalagens, '2,5') : 'Informe um número maior que zero.')
          if (precoTotal == null) falha(`itens.${n}.precoTotal`, precoTotal === undefined ? avisoDeNumero(i.precoTotal, '49,90', true) : 'Informe o preço total (0 para brinde).')
          return { insumoId: i.insumoId, embalagens: embalagens ?? null, precoTotal: precoTotal ?? null, pedidos: i.ligar ? i.pedidos.map(({ pedidoId, quantidade }) => ({ pedidoId, quantidade })) : [] }
        }),
      }
      return { corpo, recebidoEm: v.recebidoEm }
    },
    async (t, { corpo, recebidoEm }) => {
      if (modo !== 'recebida') {
        const caminho = dados.compra ? `/api/v1/compras/${dados.compra.id}` : '/api/v1/compras'
        return setSalva(await chamar<Compra>(t, dados.compra ? 'PUT' : 'POST', caminho, corpo))
      }
      const andamento = novoAndamento(corpo, recebidoEm)
      try {
        setSalva(await continuar(t, andamento))
      } catch (erro) {
        // Recusada ainda na criação: nada ficou gravado, é só corrigir o formulário.
        if (!andamento.compraId && erro instanceof ErroDaApi && erro.status === 422) {
          esquecerAndamento()
          throw erro
        }
        parou()
      }
    },
  )

  async function manter() {
    try {
      const atual = await chamar<Compra>(await token(), 'GET', `/api/v1/compras/${dados.compra!.id}`)
      if (atual.status !== 'rascunho') return recarregar()
      setVersao(atual.versao)
      envio.setConflito(false)
    } catch {
      envio.setGerais(['Não conseguimos buscar a versão nova. Tente de novo.'])
    }
  }

  // Excluído continua aparecendo na compra que já o usa.
  const escolhas = (lista: { id: string; nome: string }[], extras: { id: string; nome: string }[]) => [
    { valor: '', texto: 'Escolha' },
    ...lista.map((x) => ({ valor: x.id, texto: x.nome })),
    ...extras.filter((e) => !lista.some((x) => x.id === e.id)).map((e) => ({ valor: e.id, texto: `${e.nome} (excluído)` })),
  ]
  const fornecedores = escolhas(dados.fornecedores, dados.compra ? [{ id: dados.compra.fornecedorId, nome: dados.compra.fornecedor }] : [])
  const insumos = escolhas(dados.insumos, (dados.compra?.itens ?? []).map((i) => ({ id: i.insumoId, nome: i.insumo })))

  function dicaDaEmbalagem(item: Item | undefined) {
    const insumo = dados.insumos.find((i) => i.id === item?.insumoId)
    if (!insumo) return undefined
    const porEmbalagem = Number(insumo.fornecedores.find((f) => f.fornecedorId === fornecedorId)?.quantidadePorEmbalagem ?? 1)
    const total = (lerNumero(item!.embalagens, 3) ?? 0) * porEmbalagem
    return `Cada embalagem tem ${paraCampo(porEmbalagem)} ${insumo.unidade}.${total > 0 ? ` Total: ${paraCampo(total)} ${insumo.unidade}.` : ''}`
  }

  return (
    <form onSubmit={salvar} noValidate aria-label={TITULOS[modo]}>
      <AvisoDeSaida sujo={isDirty && !salva} />
      {modo === 'recebida' && <p>Para o material que já chegou: a compra é criada, marcada como enviada e recebida por inteiro.</p>}
      {envio.conflito && <AvisoDeConflito o="esta compra" aoRecarregar={recarregar} aoManter={() => void manter()} />}
      <Gerais mensagens={envio.gerais} />
      <Campo campo={{ nome: 'fornecedorId', rotulo: 'Fornecedor', tipo: 'lista', opcoes: fornecedores }} registro={form.register('fornecedorId')} erro={errors.fornecedorId} />
      {modo === 'recebida' ? (
        <div className="campo">
          <label htmlFor="campo-recebidoEm">Data do recebimento</label>
          <input id="campo-recebidoEm" type="date" max={hoje()} aria-invalid={errors.recebidoEm ? true : undefined} {...form.register('recebidoEm')} />
          {errors.recebidoEm && <p className="erro">{errors.recebidoEm.message}</p>}
        </div>
      ) : (
        <div className="campo">
          <label htmlFor="campo-previsao">Previsão de entrega</label>
          <input id="campo-previsao" type="date" {...form.register('previsao')} />
        </div>
      )}
      {fields.map((campo, n) => (
        <fieldset key={campo.chave} className="bloco">
          <legend>Item {n + 1}</legend>
          <Campo campo={{ nome: `itens.${n}.insumoId`, rotulo: 'Insumo', tipo: 'lista', opcoes: insumos }} registro={form.register(`itens.${n}.insumoId`)} erro={errors.itens?.[n]?.insumoId} />
          <Campo campo={{ nome: `itens.${n}.embalagens`, rotulo: 'Embalagens', inputMode: 'decimal', dica: dicaDaEmbalagem(itens[n]) }} registro={form.register(`itens.${n}.embalagens`)} erro={errors.itens?.[n]?.embalagens} />
          <Campo campo={{ nome: `itens.${n}.precoTotal`, rotulo: 'Preço total do item (R$)', inputMode: 'decimal' }} registro={form.register(`itens.${n}.precoTotal`)} erro={errors.itens?.[n]?.precoTotal} />
          {campo.pedidos.length > 0 && (
            <label className="marca-linha">
              <input type="checkbox" {...form.register(`itens.${n}.ligar`)} />
              Ligar a {campo.pedidos.map((p) => `pedido ${p.numero}`).join(', ')}
            </label>
          )}
          {fields.length > 1 && (
            <button type="button" className="perigo" aria-label={`Remover item ${n + 1}`} onClick={() => remove(n)}>Remover</button>
          )}
        </fieldset>
      ))}
      <Botao variante="secundario" onClick={() => append(itemVazio())}>Adicionar item</Botao>
      <Campo campo={{ nome: 'observacao', rotulo: 'Observação (só da papelaria)', tipo: 'area', maxLength: modo === 'recebida' ? 1900 : 2000 }} registro={form.register('observacao')} erro={errors.observacao} />
      <div className="acoes">
        <button type="submit" disabled={envio.enviando || envio.conflito}>
          {envio.enviando ? 'Salvando...' : modo === 'recebida' ? 'Registrar compra recebida' : 'Salvar rascunho'}
        </button>
      </div>
    </form>
  )
}
