import { useEffect, useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useNavigate } from 'react-router'
import { chamar, ErroDaApi, type Modelo, type Papel } from '../../api/cliente'
import { AvisoDeSaida } from '../../componentes/Avisos'
import { Campo, type CampoConfig } from '../../componentes/Campo'
import { Dialogo } from '../../componentes/Dialogo'
import { Gerais } from '../../componentes/Gerais'
import { useEnvio } from '../../componentes/useEnvio'
import { avisoDeNumero, cmParaMm, lerNumero, mmParaCm, paraCampo } from '../../numeros'
import { useSessao } from '../../sessao'
import type { PropsDaSecao } from './comum'
import { ConflitoDoModelo } from './Conflito'

const medidasEmCm = [
  ['larguraCapaMm', 'Largura da capa (cm)'],
  ['alturaCapaMm', 'Altura da capa (cm)'],
  ['larguraMioloMm', 'Largura do miolo (cm)'],
  ['alturaMioloMm', 'Altura do miolo (cm)'],
  ['espessuraCapaMm', 'Espessura da capa (cm)'],
  ['ladoFuroMm', 'Lado do furo (cm)'],
  ['espacoFurosMm', 'Espaço entre furos (cm)'],
  ['margemVerticalMm', 'Margem de cima e de baixo (cm)'],
  ['margemFuroMm', 'Margem do furo até a borda (cm)'],
  ['comprimentoWireoMm', 'Comprimento do wire-o (cm)'],
  ['sobraDobraMm', 'Sobra da dobra (cm, pode ficar vazia)'],
] as const
const contagens = [
  ['folhas', 'Folhas do miolo'],
  ['maximoFuros', 'Máximo de furos'],
] as const

type NomeDaMedida = (typeof medidasEmCm)[number][0] | (typeof contagens)[number][0]
type Valores = { nome: string; descricao: string; papelId: string; precoBase: string; prazoDiasUteis: string; medidas: Record<NomeDaMedida, string> }

function valoresDe(m?: Modelo): Valores {
  const medida = (nome: NomeDaMedida) => (nome === 'folhas' || nome === 'maximoFuros' ? paraCampo(m?.medidas[nome]) : mmParaCm(m?.medidas[nome]))
  return {
    nome: m?.nome ?? '',
    descricao: m?.descricao ?? '',
    papelId: m?.papelId ?? '',
    precoBase: m ? paraCampo(m.precoBase, 2) : '',
    prazoDiasUteis: paraCampo(m?.prazoDiasUteis),
    medidas: Object.fromEntries([...medidasEmCm, ...contagens].map(([nome]) => [nome, medida(nome)])) as Valores['medidas'],
  }
}

type Props = { papeis: Papel[]; salvou: (m: Modelo, aviso: string) => void } & Partial<Omit<PropsDaSecao, 'salvou'>>

/** Dados e medidas; sem modelo, cadastra um novo. */
export function Dados({ modelo, papeis, salvou, atualizar, recarregar }: Props) {
  const { token } = useSessao()
  const navegar = useNavigate()
  const form = useForm<Valores>({ defaultValues: valoresDe(modelo) })
  const envio = useEnvio(form)
  const { isDirty, errors } = form.formState
  const [criado, setCriado] = useState<Modelo | null>(null)
  const [excluindo, setExcluindo] = useState(false)
  const [excluido, setExcluido] = useState(false)

  // Só navega depois de o aviso de "sair sem salvar" estar desligado.
  useEffect(() => {
    if (criado) salvou(criado, 'Modelo cadastrado.')
  }, [criado]) // eslint-disable-line react-hooks/exhaustive-deps
  useEffect(() => {
    if (excluido) navegar('/modelos', { state: { aviso: 'Modelo excluído.' } })
  }, [excluido, navegar])

  const salvar = envio.salvar(
    (v, falha) => {
      const conferir = (nome: string, texto: string, valor: number | null | undefined, exemplo: string, dinheiro = false) => {
        if (valor === undefined) falha(nome, avisoDeNumero(texto, exemplo, dinheiro))
        return valor
      }
      const medidas = Object.fromEntries([
        ...medidasEmCm.map(([n]) => [n, conferir(`medidas.${n}`, v.medidas[n], cmParaMm(v.medidas[n]), '14,8')]),
        ...contagens.map(([n]) => [n, conferir(`medidas.${n}`, v.medidas[n], lerNumero(v.medidas[n], 0), '96')]),
      ])
      return {
        nome: v.nome,
        descricao: v.descricao,
        papelId: v.papelId || null,
        precoBase: conferir('precoBase', v.precoBase, lerNumero(v.precoBase, 2), '49,90', true),
        prazoDiasUteis: conferir('prazoDiasUteis', v.prazoDiasUteis, lerNumero(v.prazoDiasUteis, 0), '7'),
        tipoPeca: modelo?.tipoPeca,
        encadernacao: modelo?.encadernacao,
        medidas,
        versao: modelo && Number(modelo.versao),
      }
    },
    async (t, corpo) => {
      if (!modelo) return setCriado(await chamar<Modelo>(t, 'POST', '/api/v1/modelos', corpo))
      salvou(await chamar<Modelo>(t, 'PATCH', `/api/v1/modelos/${modelo.id}`, corpo), 'Modelo salvo.')
    },
  )

  async function excluir() {
    try {
      await chamar(await token(), 'DELETE', `/api/v1/modelos/${modelo!.id}`)
      setExcluido(true)
    } catch (erro) {
      envio.setGerais([erro instanceof ErroDaApi ? erro.message : 'Algo deu errado. Tente de novo.'])
    }
    setExcluindo(false)
  }

  const campo = (nome: Exclude<keyof Valores, 'medidas'> | `medidas.${NomeDaMedida}`, config: Omit<CampoConfig, 'nome'>) => {
    const erro = nome.startsWith('medidas.') ? errors.medidas?.[nome.slice(8) as NomeDaMedida] : errors[nome as Exclude<keyof Valores, 'medidas'>]
    return <Campo key={nome} campo={{ nome, ...config }} registro={form.register(nome)} erro={erro} />
  }

  return (
    <>
      {envio.conflito && modelo && <ConflitoDoModelo modelo={modelo} atualizar={atualizar!} recarregar={recarregar!} aoResolver={() => envio.setConflito(false)} falhou={(m) => envio.setGerais([m])} />}
      <Gerais mensagens={envio.gerais} />
      {papeis.length === 0 && (
        <p role="status" className="caixa-erro">
          Nenhum papel cadastrado. O modelo precisa do papel do miolo. <Link to="/papeis/novo">Cadastrar papel</Link>
        </p>
      )}
      <form onSubmit={(e) => void salvar(e)} noValidate>
        {campo('nome', { rotulo: 'Nome', obrigatorio: true, maxLength: 120 })}
        {campo('descricao', { rotulo: 'Descrição', tipo: 'area' })}
        {campo('papelId', {
          rotulo: 'Papel do miolo',
          obrigatorio: true,
          tipo: 'lista',
          opcoes: [{ valor: '', texto: 'Escolha' }, ...papeis.map((p) => ({ valor: p.id, texto: `${p.nome} (${p.gramatura} g)` }))],
        })}
        {campo('precoBase', { rotulo: 'Preço base (R$)', obrigatorio: true, inputMode: 'decimal' })}
        {campo('prazoDiasUteis', { rotulo: 'Prazo (dias úteis)', inputMode: 'numeric' })}
        <fieldset className="bloco medidas">
          <legend>Medidas</legend>
          {medidasEmCm.map(([n, rotulo]) => campo(`medidas.${n}`, { rotulo, inputMode: 'decimal' }))}
          {contagens.map(([n, rotulo]) => campo(`medidas.${n}`, { rotulo, inputMode: 'numeric' }))}
        </fieldset>
        <div className="acoes">
          <button type="submit" disabled={envio.enviando || envio.conflito || papeis.length === 0}>
            {envio.enviando ? 'Salvando...' : 'Salvar'}
          </button>
          {modelo && (
            <button type="button" className="perigo" onClick={() => setExcluindo(true)}>
              Excluir modelo
            </button>
          )}
        </div>
      </form>
      <Dialogo aberto={excluindo} titulo="Excluir este modelo?" aoFechar={() => setExcluindo(false)}>
        <p>Ele sai da lista e do catálogo.</p>
        <div className="acoes">
          <button type="button" className="perigo" onClick={() => void excluir()}>
            Excluir
          </button>
          <button type="button" className="secundario" autoFocus onClick={() => setExcluindo(false)}>
            Cancelar
          </button>
        </div>
      </Dialogo>
      <AvisoDeSaida sujo={isDirty && !criado && !excluido} />
    </>
  )
}
