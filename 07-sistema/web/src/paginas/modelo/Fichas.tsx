import { useState } from 'react'
import { useFieldArray, useForm, useWatch } from 'react-hook-form'
import { buscarTodos, chamar, ErroDaApi, type Ficha, type Insumo, type Modelo, type Pagina } from '../../api/cliente'
import { AvisoDeSaida } from '../../componentes/Avisos'
import { Campo } from '../../componentes/Campo'
import { Espera } from '../../componentes/Consulta'
import { useConsulta } from '../../componentes/useConsulta'
import { Dialogo } from '../../componentes/Dialogo'
import { Gerais } from '../../componentes/Gerais'
import { useEnvio } from '../../componentes/useEnvio'
import { avisoDeNumero, lerNumero, paraCampo } from '../../numeros'
import { useSessao } from '../../sessao'
import { opcoesDoModelo } from './comum'

const formulas: Record<string, string> = { corte_elastico: 'Corte do elástico' }

type Item = { insumoId: string; opcaoId: string; formula: string; quantidade: string }
type Valores = { observacao: string; itens: Item[] }

const itemNovo: Item = { insumoId: '', opcaoId: '', formula: '', quantidade: '' }

const paraFormulario = (f: Ficha | null): Valores => ({
  observacao: f?.observacao ?? '',
  itens: f ? f.itens.map((i) => ({ insumoId: i.insumoId, opcaoId: i.opcaoId ?? '', formula: i.formula ?? '', quantidade: paraCampo(i.quantidade) })) : [itemNovo],
})

export function Fichas({ modelo }: { modelo: Modelo }) {
  const fichas = useConsulta(`fichas-${modelo.id}`, async (t, sinal) => ({
    lista: (await chamar<Pagina<Ficha>>(t, 'GET', `/api/v1/modelos/${modelo.id}/fichas?tamanho=100`, undefined, sinal)).itens,
    insumos: await buscarTodos<Insumo>(t, '/api/v1/insumos', sinal),
  }))
  const [base, setBase] = useState<{ ficha: Ficha | null } | null>(null)
  const [aviso, setAviso] = useState<string | null>(null)

  if (!fichas.dados) return <Espera erro={fichas.erro} repetir={fichas.repetir} />
  const { lista, insumos } = fichas.dados

  function concluir(mensagem: string) {
    setBase(null)
    setAviso(mensagem)
    fichas.repetir()
  }

  if (base) return <Editor modelo={modelo} base={base.ficha} insumos={insumos} cancelar={() => setBase(null)} salvou={concluir} />

  const vigente = lista.find((f) => f.vigente)
  const outras = lista.filter((f) => !f.vigente)
  const cartao = (f: Ficha) => <Leitura key={f.id} ficha={f} modelo={modelo} insumos={insumos} copiar={() => { setAviso(null); setBase({ ficha: f }) }} tornou={concluir} />
  return (
    <>
      {aviso && <p role="status" className="aviso-ok">{aviso}</p>}
      {lista.length === 0 && (
        <div className="vazio">
          <p>Este modelo ainda não tem ficha técnica.</p>
          <button type="button" onClick={() => setBase({ ficha: null })}>
            Criar ficha
          </button>
        </div>
      )}
      {lista.length > 0 && (
        <>
          <h2>Ficha vigente</h2>
          {vigente ? cartao(vigente) : <p>Nenhuma ficha é a vigente.</p>}
        </>
      )}
      {outras.length > 0 && (
        <>
          <h2>Outras fichas</h2>
          {outras.map(cartao)}
        </>
      )}
    </>
  )
}

type PropsLeitura = { ficha: Ficha; modelo: Modelo; insumos: Insumo[]; copiar: () => void; tornou: (mensagem: string) => void }

function Leitura({ ficha, modelo, insumos, copiar, tornou }: PropsLeitura) {
  const { token } = useSessao()
  const [confirmando, setConfirmando] = useState(false)
  const [enviando, setEnviando] = useState(false)
  const [erro, setErro] = useState<string | null>(null)
  const opcoes = opcoesDoModelo(modelo)

  async function tornarVigente() {
    setEnviando(true)
    try {
      await chamar(await token(), 'POST', `/api/v1/fichas/${ficha.id}/vigencia`)
      tornou(`A ficha ${ficha.numero} agora é a vigente.`)
    } catch (e) {
      setErro(e instanceof ErroDaApi ? e.message : 'Algo deu errado. Tente de novo.')
    }
    setEnviando(false)
    setConfirmando(false)
  }

  return (
    <article className="bloco" aria-label={`Ficha ${ficha.numero}`}>
      <h3>
        Ficha {ficha.numero}
        {ficha.vigente && <span className="selo publicado"> Vigente</span>}
      </h3>
      {ficha.observacao && <p>{ficha.observacao}</p>}
      <ul>
        {ficha.itens.map((i) => {
          const unidade = insumos.find((n) => n.id === i.insumoId)?.unidade ?? ''
          const consumo = i.formula ? (formulas[i.formula] ?? i.formula) : `${paraCampo(i.quantidade)} ${unidade}`
          const quando = i.opcaoId ? `só com ${opcoes.find((o) => o.valor === i.opcaoId)?.texto ?? 'uma opção'}` : 'sempre'
          return (
            <li key={i.id}>
              <strong>{i.insumoNome}</strong>: {consumo}, {quando}
            </li>
          )
        })}
      </ul>
      <Gerais mensagens={erro ? [erro] : []} />
      <div className="acoes">
        <button type="button" className="secundario" onClick={copiar}>
          Criar nova ficha a partir desta
        </button>
        {!ficha.vigente && (
          <button type="button" onClick={() => setConfirmando(true)}>
            Tornar vigente
          </button>
        )}
      </div>
      <Dialogo aberto={confirmando} titulo={`Tornar a ficha ${ficha.numero} vigente?`} aoFechar={() => setConfirmando(false)}>
        <p>Os próximos cadernos deste modelo passam a usar esta ficha.</p>
        <div className="acoes">
          <button type="button" disabled={enviando} onClick={() => void tornarVigente()}>
            Tornar vigente
          </button>
          <button type="button" className="secundario" autoFocus onClick={() => setConfirmando(false)}>
            Cancelar
          </button>
        </div>
      </Dialogo>
    </article>
  )
}

type PropsEditor = { modelo: Modelo; base: Ficha | null; insumos: Insumo[]; cancelar: () => void; salvou: (mensagem: string) => void }

function Editor({ modelo, base, insumos, cancelar, salvou }: PropsEditor) {
  const form = useForm<Valores>({ defaultValues: paraFormulario(base) })
  const itens = useFieldArray({ control: form.control, name: 'itens' })
  const atuais = useWatch({ control: form.control, name: 'itens' })
  const envio = useEnvio(form)
  const { isDirty, errors } = form.formState
  const [desistindo, setDesistindo] = useState(false)

  // Insumo excluído depois da ficha antiga continua visível até a pessoa trocar.
  const escolhas = [
    { valor: '', texto: 'Escolha' },
    ...insumos.map((i) => ({ valor: i.id, texto: `${i.nome} (${i.unidade})` })),
    ...(base?.itens ?? []).filter((b, n, todos) => !insumos.some((i) => i.id === b.insumoId) && todos.findIndex((x) => x.insumoId === b.insumoId) === n).map((b) => ({ valor: b.insumoId, texto: `${b.insumoNome} (excluído)` })),
  ]
  const quando = [{ valor: '', texto: 'Sempre' }, ...opcoesDoModelo(modelo).map((o) => ({ valor: o.valor, texto: `Só com ${o.texto}` }))]
  const consumos = [{ valor: '', texto: 'Quantidade fixa' }, ...Object.entries(formulas).map(([valor, texto]) => ({ valor, texto }))]

  const salvar = envio.salvar(
    (v, falha) => ({
      observacao: v.observacao,
      itens: v.itens.map((item, i) => {
        const quantidade = item.formula ? null : lerNumero(item.quantidade, 3)
        if (!item.insumoId) falha(`itens.${i}.insumoId`, 'Escolha o insumo.')
        if (quantidade === undefined) falha(`itens.${i}.quantidade`, avisoDeNumero(item.quantidade, '2,5'))
        return { insumoId: item.insumoId, origem: item.opcaoId ? 'opcao' : 'base', opcaoId: item.opcaoId || null, quantidade, formula: item.formula || null }
      }),
    }),
    async (t, corpo) => {
      const nova = await chamar<Ficha>(t, 'POST', `/api/v1/modelos/${modelo.id}/fichas`, corpo)
      salvou(`Ficha ${nova.numero} salva. Para valer, torne-a vigente.`)
    },
  )

  return (
    <>
      <h2>{base ? `Nova ficha a partir da ${base.numero}` : 'Nova ficha'}</h2>
      {insumos.length === 0 && <p>Nenhum insumo cadastrado. Cadastre os insumos antes de montar a ficha.</p>}
      <Gerais mensagens={envio.gerais} />
      <form onSubmit={(e) => void salvar(e)} noValidate>
        <Campo campo={{ nome: 'observacao', rotulo: 'Observação', tipo: 'area', maxLength: 500 }} registro={form.register('observacao')} erro={errors.observacao} />
        {itens.fields.map((campo, i) => (
          <fieldset key={campo.id} className="bloco">
            <legend>Item {i + 1}</legend>
            <Campo campo={{ nome: `itens.${i}.insumoId`, rotulo: 'Insumo', tipo: 'lista', opcoes: escolhas }} registro={form.register(`itens.${i}.insumoId`)} erro={errors.itens?.[i]?.insumoId} />
            <Campo campo={{ nome: `itens.${i}.opcaoId`, rotulo: 'Quando entra', tipo: 'lista', opcoes: quando }} registro={form.register(`itens.${i}.opcaoId`)} erro={errors.itens?.[i]?.opcaoId} />
            <Campo campo={{ nome: `itens.${i}.formula`, rotulo: 'Consumo', tipo: 'lista', opcoes: consumos }} registro={form.register(`itens.${i}.formula`)} erro={errors.itens?.[i]?.formula} />
            {!atuais[i]?.formula && (
              <Campo campo={{ nome: `itens.${i}.quantidade`, rotulo: 'Quantidade', inputMode: 'decimal' }} registro={form.register(`itens.${i}.quantidade`)} erro={errors.itens?.[i]?.quantidade} />
            )}
            <button type="button" className="perigo" aria-label={`Remover item ${i + 1}`} onClick={() => itens.remove(i)}>
              Remover
            </button>
          </fieldset>
        ))}
        <button type="button" className="secundario" onClick={() => itens.append(itemNovo)}>
          Adicionar item
        </button>
        <div className="acoes">
          <button type="submit" disabled={envio.enviando}>
            {envio.enviando ? 'Salvando...' : 'Salvar ficha'}
          </button>
          <button type="button" className="secundario" onClick={() => (isDirty ? setDesistindo(true) : cancelar())}>
            Cancelar
          </button>
        </div>
      </form>
      <Dialogo aberto={desistindo} titulo="Descartar a ficha nova?" aoFechar={() => setDesistindo(false)}>
        <p>O que você digitou será perdido.</p>
        <div className="acoes">
          <button type="button" className="secundario" autoFocus onClick={() => setDesistindo(false)}>
            Continuar editando
          </button>
          <button type="button" className="perigo" onClick={cancelar}>
            Descartar
          </button>
        </div>
      </Dialogo>
      <AvisoDeSaida sujo={isDirty} />
    </>
  )
}
