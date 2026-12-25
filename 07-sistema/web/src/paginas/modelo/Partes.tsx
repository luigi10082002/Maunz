import { useFieldArray, useForm, useWatch, type FieldError, type FieldErrors, type UseFormReturn } from 'react-hook-form'
import { chamar, type Fonte, type Modelo } from '../../api/cliente'
import { AvisoDeSaida } from '../../componentes/Avisos'
import { Campo, type CampoConfig } from '../../componentes/Campo'
import { Espera } from '../../componentes/Consulta'
import { useConsulta } from '../../componentes/useConsulta'
import { Gerais } from '../../componentes/Gerais'
import { Ordem } from '../../componentes/Ordem'
import { useEnvio, type Falha } from '../../componentes/useEnvio'
import { avisoDeNumero, cmParaMm, lerNumero, mmParaCm, paraCampo } from '../../numeros'
import type { PropsDaSecao } from './comum'
import { ConflitoDoModelo } from './Conflito'

type OpcaoForm = { id?: string; nome: string; valor: string; acrescimo: string; padrao: boolean; ativo: boolean }
type AreaForm = {
  face: string
  tipo: string
  xMm: string
  yMm: string
  larguraMm: string
  alturaMm: string
  posicaoLivre: boolean
  corLivre: boolean
  quantidadeMaxima: string
  limiteCaracteres: string
  tamanhoMinMm: string
  tamanhoMaxMm: string
  fontes: string[]
}
type ParteForm = { id?: string; codigo: string; nome: string; permissao: string; obrigatoria: boolean; opcoes: OpcaoForm[]; temArea: boolean; area: AreaForm }
type Valores = { partes: ParteForm[] }

const areaNova: AreaForm = { face: 'frente', tipo: 'texto', xMm: '', yMm: '', larguraMm: '', alturaMm: '', posicaoLivre: false, corLivre: false, quantidadeMaxima: '', limiteCaracteres: '', tamanhoMinMm: '', tamanhoMaxMm: '', fontes: [] }
const parteNova: ParteForm = { codigo: '', nome: '', permissao: 'lista', obrigatoria: true, opcoes: [], temArea: false, area: areaNova }
const opcaoNova: OpcaoForm = { nome: '', valor: '', acrescimo: '', padrao: false, ativo: true }

// Os mesmos códigos que a API confere (ValorOpcao).
const CODIGOS_DO_3D = ['capa', 'cor', 'estampa', 'impressao', 'acabamento', 'glossy', 'miolo', 'pauta', 'wireo', 'wire-o', 'elastico', 'tag', 'tassel', 'ponteiras', 'letra']

// O valor é um JSON; texto simples aparece sem aspas.
function lerValor(texto: string): unknown {
  try {
    return JSON.parse(texto)
  } catch {
    return texto
  }
}
// Objeto com uma informação só aparece na forma curta, como a API aceita de volta.
const curto = (valor: unknown) => {
  const [unica, ...resto] = valor !== null && typeof valor === 'object' ? Object.entries(valor) : []
  if (!unica || resto.length > 0) return valor
  const [chave, v] = unica
  if (chave === 'presente' || chave === 'glossy') return v ? 'com' : 'sem'
  if (chave === 'diametroMm') return String(v).replace('.', ',')
  return ['cor', 'estampa', 'impressao', 'acabamento', 'pauta'].includes(chave) ? v : valor
}
const mostrarValor = (bruto: unknown) => {
  const valor = curto(bruto)
  return typeof valor === 'string' && (lerValor(valor) === valor || /^\d+,\d+$/.test(valor)) ? valor : JSON.stringify(valor)
}

const paraFormulario = (m: Modelo): Valores => ({
  partes: m.partes.map((p) => ({
    id: p.id,
    codigo: p.codigo,
    nome: p.nome,
    permissao: p.permissao,
    obrigatoria: p.obrigatoria,
    opcoes: p.opcoes.map((o) => ({ id: o.id, nome: o.nome, valor: mostrarValor(o.valor), acrescimo: paraCampo(o.acrescimo, 2), padrao: o.padrao, ativo: o.ativo })),
    temArea: p.area !== null,
    area: p.area
      ? {
          face: p.area.face,
          tipo: p.area.tipo,
          xMm: mmParaCm(p.area.xMm),
          yMm: mmParaCm(p.area.yMm),
          larguraMm: mmParaCm(p.area.larguraMm),
          alturaMm: mmParaCm(p.area.alturaMm),
          posicaoLivre: p.area.posicaoLivre,
          corLivre: p.area.corLivre,
          quantidadeMaxima: paraCampo(p.area.quantidadeMaxima),
          limiteCaracteres: paraCampo(p.area.limiteCaracteres),
          tamanhoMinMm: mmParaCm(p.area.tamanhoMinMm),
          tamanhoMaxMm: mmParaCm(p.area.tamanhoMaxMm),
          fontes: p.area.fontes,
        }
      : areaNova,
  })),
})

const semAcentos = (texto: string) => texto.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase()
const codigoDoNome = (nome: string) => semAcentos(nome).replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '').slice(0, 30)

function paraArea(a: AreaForm, caminho: string, falha: Falha) {
  const conferir = (nome: keyof AreaForm, valor: number | null | undefined) => {
    if (valor === undefined) falha(`${caminho}.${nome}`, avisoDeNumero(String(a[nome]), '2,5'))
    return valor
  }
  const cm = (nome: 'xMm' | 'yMm' | 'larguraMm' | 'alturaMm' | 'tamanhoMinMm' | 'tamanhoMaxMm') => conferir(nome, cmParaMm(a[nome]))
  const texto = a.tipo === 'texto'
  // Com uma caixa de marcar só, o react-hook-form devolve um texto ou falso no lugar da lista.
  const fontes = [a.fontes].flat().filter((f) => typeof f === 'string')
  return {
    face: a.face,
    tipo: a.tipo,
    xMm: cm('xMm'),
    yMm: cm('yMm'),
    larguraMm: cm('larguraMm'),
    alturaMm: cm('alturaMm'),
    posicaoLivre: a.posicaoLivre,
    corLivre: a.corLivre,
    quantidadeMaxima: conferir('quantidadeMaxima', lerNumero(a.quantidadeMaxima, 0)),
    limiteCaracteres: texto ? conferir('limiteCaracteres', lerNumero(a.limiteCaracteres, 0)) : null,
    tamanhoMinMm: texto ? cm('tamanhoMinMm') : null,
    tamanhoMaxMm: texto ? cm('tamanhoMaxMm') : null,
    fontes: texto ? fontes : [],
  }
}

export function Partes(props: PropsDaSecao) {
  const fontes = useConsulta('fontes', (t, sinal) => chamar<Fonte[]>(t, 'GET', '/api/v1/fontes', undefined, sinal))
  return fontes.dados ? <Editor {...props} fontes={fontes.dados} /> : <Espera erro={fontes.erro} repetir={fontes.repetir} />
}

function Editor({ modelo, salvou, atualizar, recarregar, fontes }: PropsDaSecao & { fontes: Fonte[] }) {
  const form = useForm<Valores>({ defaultValues: paraFormulario(modelo) })
  const partes = useFieldArray({ control: form.control, name: 'partes', keyName: 'chave' })
  const envio = useEnvio(form)

  const salvar = envio.salvar(
    (v, falha) => ({
      versao: Number(modelo.versao),
      partes: v.partes.map((p, i) => ({
        id: p.id,
        codigo: p.codigo.trim() || codigoDoNome(p.nome),
        nome: p.nome,
        permissao: p.permissao,
        obrigatoria: p.obrigatoria,
        opcoes: p.opcoes.map((o, j) => {
          const acrescimo = lerNumero(o.acrescimo, 2)
          if (acrescimo === undefined) falha(`partes.${i}.opcoes.${j}.acrescimo`, avisoDeNumero(o.acrescimo, '5,50', true))
          if (o.valor.trim() === '') falha(`partes.${i}.opcoes.${j}.valor`, `Falta dizer como ${o.nome.trim() ? `a opção "${o.nome.trim()}"` : 'esta opção'} aparece no 3D.`)
          return { id: o.id, nome: o.nome, valor: lerValor(o.valor.trim()), acrescimo, padrao: o.padrao, ativo: o.ativo }
        }),
        area: p.temArea ? paraArea(p.area, `partes.${i}.area`, falha) : null,
      })),
    }),
    async (t, corpo) => salvou(await chamar<Modelo>(t, 'PUT', `/api/v1/modelos/${modelo.id}/partes`, corpo), 'Partes salvas.'),
  )

  return (
    <>
      {envio.conflito && <ConflitoDoModelo modelo={modelo} atualizar={atualizar} recarregar={recarregar} aoResolver={() => envio.setConflito(false)} falhou={(m) => envio.setGerais([m])} />}
      <Gerais mensagens={envio.gerais} />
      <form onSubmit={(e) => void salvar(e)} noValidate>
        {partes.fields.length === 0 && <p>Nenhuma parte ainda. Exemplos de parte: capa, elástico, nome na frente.</p>}
        {partes.fields.map((campo, i) => (
          <fieldset key={campo.chave} className="bloco">
            <legend>Parte {i + 1}</legend>
            <UmaParte form={form} i={i} fontes={fontes} />
            <Ordem rotulo={`parte ${i + 1}`} indice={i} total={partes.fields.length} mover={partes.move} remover={partes.remove} />
          </fieldset>
        ))}
        <button type="button" className="secundario" onClick={() => partes.append(parteNova)}>
          Adicionar parte
        </button>
        <div className="acoes">
          <button type="submit" disabled={envio.enviando || envio.conflito}>
            {envio.enviando ? 'Salvando...' : 'Salvar partes'}
          </button>
        </div>
      </form>
      <AvisoDeSaida sujo={form.formState.isDirty} />
    </>
  )
}

function UmaParte({ form, i, fontes }: { form: UseFormReturn<Valores>; i: number; fontes: Fonte[] }) {
  const opcoes = useFieldArray({ control: form.control, name: `partes.${i}.opcoes`, keyName: 'chave' })
  const [temArea, tipo] = useWatch({ control: form.control, name: [`partes.${i}.temArea`, `partes.${i}.area.tipo`] })
  const erros = form.formState.errors.partes?.[i]
  const [codigo, nome] = useWatch({ control: form.control, name: [`partes.${i}.codigo`, `partes.${i}.nome`] })
  const codigoFinal = (codigo.trim() || codigoDoNome(nome)).toLowerCase()

  const daParte = (nome: 'codigo' | 'nome' | 'permissao', config: Omit<CampoConfig, 'nome'>) => (
    <Campo campo={{ nome: `partes.${i}.${nome}`, ...config }} registro={form.register(`partes.${i}.${nome}`)} erro={erros?.[nome]} />
  )
  const daArea = (nome: Exclude<keyof AreaForm, 'fontes' | 'posicaoLivre' | 'corLivre'>, config: Omit<CampoConfig, 'nome'>) => (
    <Campo campo={{ nome: `partes.${i}.area.${nome}`, ...config }} registro={form.register(`partes.${i}.area.${nome}`)} erro={(erros?.area as FieldErrors<AreaForm> | undefined)?.[nome]} />
  )
  // Só uma opção padrão por parte.
  const desmarcarOutras = (j: number) => opcoes.fields.forEach((_, k) => k !== j && form.setValue(`partes.${i}.opcoes.${k}.padrao`, false, { shouldDirty: true }))

  return (
    <>
      {daParte('nome', { rotulo: 'Nome da parte', obrigatorio: true, maxLength: 60 })}
      {daParte('codigo', { rotulo: 'Código', maxLength: 30, dica: 'Nome curto e único. Vazio, usamos o nome.' })}
      {codigoFinal && !CODIGOS_DO_3D.includes(codigoFinal) && <p className="dica">O código "{codigoFinal}" não aparece no 3D.</p>}
      {daParte('permissao', {
        rotulo: 'O que o cliente pode fazer',
        tipo: 'lista',
        opcoes: [
          { valor: 'fixa', texto: 'Nada, é fixa' },
          { valor: 'lista', texto: 'Escolher uma opção' },
          { valor: 'livre', texto: 'Personalizar livremente' },
        ],
      })}
      <label className="marca-linha">
        <input type="checkbox" {...form.register(`partes.${i}.obrigatoria`)} />
        Parte obrigatória
      </label>

      {opcoes.fields.map((campo, j) => {
        const e = erros?.opcoes?.[j]
        const caminho = `partes.${i}.opcoes.${j}` as const
        return (
          <fieldset key={campo.chave} className="bloco">
            <legend>Opção {j + 1}</legend>
            <Campo campo={{ nome: `${caminho}.nome`, rotulo: 'Nome da opção', maxLength: 80 }} registro={form.register(`${caminho}.nome`)} erro={e?.nome} />
            <CampoDaAparencia form={form} caminho={`${caminho}.valor`} rotuloDaCor={`Escolher a cor da opção ${j + 1} da parte ${i + 1}`} erro={e?.valor} />
            <Campo campo={{ nome: `${caminho}.acrescimo`, rotulo: 'Acréscimo no preço (R$)', inputMode: 'decimal' }} registro={form.register(`${caminho}.acrescimo`)} erro={e?.acrescimo} />
            <label className="marca-linha">
              <input type="checkbox" {...form.register(`${caminho}.padrao`, { onChange: (ev) => ev.target.checked && desmarcarOutras(j) })} />
              Opção padrão
            </label>
            <label className="marca-linha">
              <input type="checkbox" {...form.register(`${caminho}.ativo`)} />
              Ativa
            </label>
            <Ordem rotulo={`opção ${j + 1} da parte ${i + 1}`} indice={j} total={opcoes.fields.length} mover={opcoes.move} remover={opcoes.remove} />
          </fieldset>
        )
      })}
      <button type="button" className="secundario" aria-label={`Adicionar opção na parte ${i + 1}`} onClick={() => opcoes.append(opcaoNova)}>
        Adicionar opção
      </button>

      <label className="marca-linha">
        <input type="checkbox" {...form.register(`partes.${i}.temArea`)} />
        Tem área personalizável
      </label>
      {temArea && (
        <fieldset className="bloco medidas">
          <legend>Área</legend>
          {daArea('face', { rotulo: 'Lado', tipo: 'lista', opcoes: [{ valor: 'frente', texto: 'Frente' }, { valor: 'verso', texto: 'Verso' }] })}
          {daArea('tipo', { rotulo: 'Recebe', tipo: 'lista', opcoes: [{ valor: 'texto', texto: 'Texto' }, { valor: 'imagem', texto: 'Imagem' }] })}
          {daArea('xMm', { rotulo: 'Distância da esquerda (cm)', inputMode: 'decimal' })}
          {daArea('yMm', { rotulo: 'Distância do alto (cm)', inputMode: 'decimal' })}
          {daArea('larguraMm', { rotulo: 'Largura (cm)', inputMode: 'decimal' })}
          {daArea('alturaMm', { rotulo: 'Altura (cm)', inputMode: 'decimal' })}
          {daArea('quantidadeMaxima', { rotulo: 'Quantidade máxima', inputMode: 'numeric', dica: 'Vazio vale 10.' })}
          {tipo === 'texto' && (
            <>
              {daArea('limiteCaracteres', { rotulo: 'Limite de letras', inputMode: 'numeric' })}
              {daArea('tamanhoMinMm', { rotulo: 'Menor letra (cm)', inputMode: 'decimal' })}
              {daArea('tamanhoMaxMm', { rotulo: 'Maior letra (cm)', inputMode: 'decimal' })}
              <fieldset className="bloco">
                <legend>Fontes</legend>
                {fontes.length === 0 && <p>Nenhuma fonte cadastrada. Sem fonte, o modelo com área de texto não pode ser publicado.</p>}
                {fontes.map((f) => (
                  <label key={f.id} className="marca-linha">
                    <input type="checkbox" value={f.id} {...form.register(`partes.${i}.area.fontes`)} />
                    {f.nome}
                  </label>
                ))}
              </fieldset>
            </>
          )}
          <label className="marca-linha">
            <input type="checkbox" {...form.register(`partes.${i}.area.posicaoLivre`)} />
            Cliente escolhe a posição
          </label>
          <label className="marca-linha">
            <input type="checkbox" {...form.register(`partes.${i}.area.corLivre`)} />
            Cliente escolhe a cor
          </label>
        </fieldset>
      )}
    </>
  )
}

type PropsAparencia = { form: UseFormReturn<Valores>; caminho: `partes.${number}.opcoes.${number}.valor`; rotuloDaCor: string; erro?: FieldError }

/** O que o 3D usa para mostrar a opção: texto livre, com um seletor para quando é uma cor. */
function CampoDaAparencia({ form, caminho, rotuloDaCor, erro }: PropsAparencia) {
  const texto = useWatch({ control: form.control, name: caminho }) ?? ''
  return (
    <Campo
      campo={{ nome: caminho, rotulo: 'Como aparece no 3D', dica: 'Para o 3D, depende do código da parte: cor, capa, elastico, tag, tassel, ponteiras, letra (cor); estampa (ramos, flores, poa, listras, lisa); impressao (colorida, pb); acabamento (brilho, fosco); glossy (com, sem); pauta ou miolo (pautado, liso); wireo (milímetros).' }}
      registro={form.register(caminho)}
      erro={erro}
      aoLado={
        <input
          type="color"
          aria-label={rotuloDaCor}
          value={/^#[0-9a-f]{6}$/i.test(texto) ? texto : '#000000'}
          onChange={(e) => {
            form.setValue(caminho, e.target.value, { shouldDirty: true })
            form.clearErrors(caminho)
          }}
        />
      }
    />
  )
}
