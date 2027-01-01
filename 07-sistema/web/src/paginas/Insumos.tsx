import { useEffect, useState } from 'react'
import { useFieldArray, useForm, useWatch } from 'react-hook-form'
import { useParams } from 'react-router'
import { buscarTodos, chamar, type Fornecedor, type Insumo } from '../api/cliente'
import { AvisoDeConflito } from '../componentes/Avisos'
import { Campo, type CampoConfig } from '../componentes/Campo'
import { Espera } from '../componentes/Consulta'
import { useConsulta } from '../componentes/useConsulta'
import { FormularioCadastro, type Extra } from '../componentes/FormularioCadastro'
import { Gerais } from '../componentes/Gerais'
import { ListaCadastro, type Coluna } from '../componentes/ListaCadastro'
import { useEnvio } from '../componentes/useEnvio'
import { avisoDeNumero, emReais, lerNumero, paraCampo } from '../numeros'
import { useSessao } from '../sessao'

const unidades = [
  { valor: 'un', texto: 'Unidade' },
  { valor: 'folha', texto: 'Folha' },
  { valor: 'm', texto: 'Metro' },
  { valor: 'g', texto: 'Grama' },
  { valor: 'kg', texto: 'Quilo' },
]
const nomeDaUnidade = (u: string) => unidades.find((x) => x.valor === u)?.texto ?? u

const colunas: Coluna<Insumo>[] = [
  { titulo: 'Nome', valor: (i) => i.nome },
  { titulo: 'Unidade', valor: (i) => nomeDaUnidade(i.unidade) },
  { titulo: 'Custo', valor: (i) => emReais(i.custoUnitario) },
  { titulo: 'Estoque mínimo', valor: (i) => paraCampo(i.estoqueMinimo) },
]

const numero = (casas: number, exemplo: string, dinheiro = false) => (v: string) => (lerNumero(v, casas) === undefined ? avisoDeNumero(v, exemplo, dinheiro) : undefined)

const campos: CampoConfig[] = [
  { nome: 'nome', rotulo: 'Nome', obrigatorio: true, maxLength: 120 },
  { nome: 'unidade', rotulo: 'Unidade', obrigatorio: true, tipo: 'lista', opcoes: [{ valor: '', texto: 'Escolha' }, ...unidades] },
  { nome: 'custoUnitario', rotulo: 'Custo por unidade (R$)', inputMode: 'decimal', validar: numero(4, '2,50', true) },
  { nome: 'estoqueMinimo', rotulo: 'Estoque mínimo', inputMode: 'decimal', validar: numero(3, '2,5') },
]

export function ListaInsumos() {
  return (
    <ListaCadastro<Insumo>
      titulo="Insumos"
      recurso="/api/v1/insumos"
      rotaBase="/insumos"
      colunas={colunas}
      textoNovo="Cadastrar insumo"
      textoVazio="Nenhum insumo cadastrado"
      rotuloBusca="Buscar insumo"
    />
  )
}

export function FormularioInsumo() {
  const { id } = useParams()
  return (
    <FormularioCadastro<Insumo>
      key={id ?? 'novo'}
      recurso="/api/v1/insumos"
      rotaLista="/insumos"
      singular="insumo"
      artigo="o"
      campos={campos}
      vazio={{ nome: '', unidade: '', custoUnitario: '', estoqueMinimo: '' }}
      deResposta={(i) => ({ nome: i.nome, unidade: i.unidade, custoUnitario: paraCampo(i.custoUnitario, 2), estoqueMinimo: paraCampo(i.estoqueMinimo) })}
      paraCorpo={(v) => ({ nome: v.nome, unidade: v.unidade, custoUnitario: lerNumero(v.custoUnitario, 4), estoqueMinimo: lerNumero(v.estoqueMinimo, 3) })}
      telaAposCriar={(i) => `/insumos/${i.id}`}
      extra={(e) => <FornecedoresDoInsumo {...e} />}
    />
  )
}

type Ligacao = { fornecedorId: string; codigoFornecedor: string; ultimoCusto: string; quantidadePorEmbalagem: string; preferido: boolean }
type Ligacoes = { fornecedores: Ligacao[] }

const paraLigacoes = (i: Insumo): Ligacoes => ({
  fornecedores: i.fornecedores.map((f) => ({ fornecedorId: f.fornecedorId, codigoFornecedor: f.codigoFornecedor ?? '', ultimoCusto: paraCampo(f.ultimoCusto, 2), quantidadePorEmbalagem: paraCampo(f.quantidadePorEmbalagem), preferido: f.preferido })),
})

function FornecedoresDoInsumo(props: Extra<Insumo>) {
  const todos = useConsulta('fornecedores', (t, sinal) => buscarTodos<Fornecedor>(t, '/api/v1/fornecedores', sinal))
  return (
    <section aria-labelledby="titulo-fornecedores" className="secao">
      <h2 id="titulo-fornecedores">Fornecedores deste insumo</h2>
      {todos.dados ? <Ligar {...props} todos={todos.dados} /> : <Espera erro={todos.erro} repetir={todos.repetir} />}
    </section>
  )
}

function Ligar({ registro, versao, setVersao, setSujo, aoRecarregar, todos }: Extra<Insumo> & { todos: Fornecedor[] }) {
  const { token } = useSessao()
  const form = useForm<Ligacoes>({ defaultValues: paraLigacoes(registro) })
  const { fields, append, remove } = useFieldArray({ control: form.control, name: 'fornecedores', keyName: 'chave' })
  const atuais = useWatch({ control: form.control, name: 'fornecedores' })
  const envio = useEnvio(form)
  const [salvo, setSalvo] = useState(false)
  const { isDirty, errors } = form.formState
  useEffect(() => setSujo(isDirty), [isDirty, setSujo])

  // Fornecedor excluído continua aparecendo enquanto estiver ligado.
  const escolhas = [
    { valor: '', texto: 'Escolha' },
    ...todos.map((f) => ({ valor: f.id, texto: f.nome })),
    ...registro.fornecedores.filter((l) => !todos.some((f) => f.id === l.fornecedorId)).map((l) => ({ valor: l.fornecedorId, texto: `${l.nome} (excluído)` })),
  ]

  // O principal é um só; remover o principal passa a marca para o primeiro que sobrar.
  const marcar = (indice: number) => atuais.forEach((_, i) => form.setValue(`fornecedores.${i}.preferido`, i === indice, { shouldDirty: true }))
  function tirar(i: number) {
    const eraPrincipal = atuais[i].preferido
    remove(i)
    if (eraPrincipal && atuais.length > 1) form.setValue('fornecedores.0.preferido', true, { shouldDirty: true })
  }

  const salvar = envio.salvar(
    (v, falha) => ({
      versao,
      fornecedores: v.fornecedores.map((f, i) => {
        const custo = lerNumero(f.ultimoCusto, 4)
        if (!f.fornecedorId) falha(`fornecedores.${i}.fornecedorId`, 'Escolha o fornecedor.')
        if (custo === undefined) falha(`fornecedores.${i}.ultimoCusto`, avisoDeNumero(f.ultimoCusto, '2,50', true))
        const embalagem = lerNumero(f.quantidadePorEmbalagem, 3)
        if (embalagem === undefined) falha(`fornecedores.${i}.quantidadePorEmbalagem`, avisoDeNumero(f.quantidadePorEmbalagem, '2,5'))
        else if (embalagem !== null && embalagem <= 0) falha(`fornecedores.${i}.quantidadePorEmbalagem`, 'Informe um número maior que zero.')
        // Vazia não vai: o servidor mantém a gravada (ou 1, no vínculo novo).
        return { fornecedorId: f.fornecedorId, codigoFornecedor: f.codigoFornecedor, ultimoCusto: custo, quantidadePorEmbalagem: embalagem ?? undefined, preferido: f.preferido }
      }),
    }),
    async (t, corpo) => {
      const novo = await chamar<Insumo>(t, 'PUT', `/api/v1/insumos/${registro.id}/fornecedores`, corpo)
      setVersao(Number(novo.versao))
      form.reset(paraLigacoes(novo))
      setSalvo(true)
    },
  )

  async function manter() {
    try {
      const atual = await chamar<Insumo>(await token(), 'GET', `/api/v1/insumos/${registro.id}`)
      setVersao(Number(atual.versao))
      envio.setConflito(false)
    } catch {
      envio.setGerais(['Não conseguimos buscar a versão nova. Tente de novo.'])
    }
  }

  return (
    <form onSubmit={(e) => { setSalvo(false); void salvar(e) }} noValidate>
      {salvo && !isDirty && <p role="status" className="aviso-ok">Fornecedores salvos.</p>}
      {envio.conflito && <AvisoDeConflito o="este insumo" aoRecarregar={aoRecarregar} aoManter={() => void manter()} />}
      <Gerais mensagens={envio.gerais} />
      {todos.length === 0 && <p>Nenhum fornecedor cadastrado ainda.</p>}
      {fields.map((campo, i) => (
        <fieldset key={campo.chave} className="bloco">
          <legend>Fornecedor {i + 1}</legend>
          <Campo campo={{ nome: `fornecedores.${i}.fornecedorId`, rotulo: 'Fornecedor', tipo: 'lista', opcoes: escolhas }} registro={form.register(`fornecedores.${i}.fornecedorId`)} erro={errors.fornecedores?.[i]?.fornecedorId} />
          <Campo campo={{ nome: `fornecedores.${i}.codigoFornecedor`, rotulo: 'Código no fornecedor', maxLength: 40 }} registro={form.register(`fornecedores.${i}.codigoFornecedor`)} erro={errors.fornecedores?.[i]?.codigoFornecedor} />
          <Campo campo={{ nome: `fornecedores.${i}.ultimoCusto`, rotulo: 'Último custo (R$)', inputMode: 'decimal' }} registro={form.register(`fornecedores.${i}.ultimoCusto`)} erro={errors.fornecedores?.[i]?.ultimoCusto} />
          <Campo campo={{ nome: `fornecedores.${i}.quantidadePorEmbalagem`, rotulo: 'Quantidade por embalagem', inputMode: 'decimal', dica: 'Quanto vem na embalagem comprada, na unidade do insumo. Em branco vale 1.' }} registro={form.register(`fornecedores.${i}.quantidadePorEmbalagem`)} erro={errors.fornecedores?.[i]?.quantidadePorEmbalagem} />
          <label className="marca-linha">
            <input type="radio" name="principal" checked={atuais[i]?.preferido ?? false} onChange={() => marcar(i)} />
            Principal
          </label>
          <button type="button" className="perigo" aria-label={`Remover fornecedor ${i + 1}`} onClick={() => tirar(i)}>
            Remover
          </button>
        </fieldset>
      ))}
      <div className="acoes">
        <button type="button" className="secundario" onClick={() => append({ fornecedorId: '', codigoFornecedor: '', ultimoCusto: '', quantidadePorEmbalagem: '', preferido: fields.length === 0 })}>
          Adicionar fornecedor
        </button>
        <button type="submit" disabled={envio.enviando || envio.conflito || !isDirty}>
          {envio.enviando ? 'Salvando...' : 'Salvar fornecedores'}
        </button>
      </div>
    </form>
  )
}
