import { useCallback, useEffect, useState, type SyntheticEvent } from 'react'
import { useForm } from 'react-hook-form'
import { chamar, ErroDaApi, type FormaPagamento, type Papelaria } from '../api/cliente'
import { Aviso } from '../componentes/Aviso'
import { AvisoDeSaida } from '../componentes/Avisos'
import { Botao } from '../componentes/Botao'
import { Campo, type CampoConfig } from '../componentes/Campo'
import { Espera } from '../componentes/Consulta'
import { DialogoConfirmacao } from '../componentes/DialogoConfirmacao'
import { useConsulta } from '../componentes/useConsulta'
import { useEnvio, type Falha } from '../componentes/useEnvio'
import { avisoDeNumero, lerNumero, paraCampo } from '../numeros'
import { useSessao } from '../sessao'

const CONFLITO = 'Alguém alterou isto antes de você. Mantivemos o que você digitou e atualizamos o resto. Confira e salve de novo.'

export function Configuracoes() {
  const papelaria = useConsulta('papelaria', (token, sinal) => chamar<Papelaria>(token, 'GET', '/api/v1/papelaria', undefined, sinal))
  const formas = useConsulta('formas', (token, sinal) => chamar<FormaPagamento[]>(token, 'GET', '/api/v1/formas-pagamento', undefined, sinal))
  const [sujos, setSujos] = useState<Record<string, boolean>>({})
  const marcar = useCallback((chave: string, sujo: boolean) => setSujos((s) => (!!s[chave] === sujo ? s : { ...s, [chave]: sujo })), [])
  return (
    <>
      <h1>Configurações</h1>
      <AvisoDeSaida sujo={Object.values(sujos).some(Boolean)} />
      {papelaria.dados ? <DadosDaPapelaria inicial={papelaria.dados} marcar={marcar} /> : <Espera erro={papelaria.erro} repetir={papelaria.repetir} />}
      <section className="secao" aria-labelledby="titulo-formas">
        <h2 id="titulo-formas">Formas de pagamento</h2>
        {formas.dados ? (
          formas.dados.map((f) => <Forma key={f.forma} inicial={f} marcar={marcar} />)
        ) : (
          <Espera erro={formas.erro} repetir={formas.repetir} />
        )}
      </section>
    </>
  )
}

type Marcar = (chave: string, sujo: boolean) => void

type Valores = Record<
  'nome' | 'telefone' | 'fuso' | 'percentualSinal' | 'diasLembreteSinal' | 'diasRetencaoFoto' | 'anosRetencaoFinanceiro' | 'textoConfirmacao' | 'textoTermos' | 'textoPrivacidade',
  string
>

const deResposta = (p: Papelaria): Valores => ({
  nome: p.nome,
  telefone: p.telefone ?? '',
  fuso: p.fuso,
  percentualSinal: paraCampo(p.percentualSinal),
  diasLembreteSinal: paraCampo(p.diasLembreteSinal),
  diasRetencaoFoto: paraCampo(p.diasRetencaoFoto),
  anosRetencaoFinanceiro: paraCampo(p.anosRetencaoFinanceiro),
  textoConfirmacao: p.textoConfirmacao,
  textoTermos: p.textoTermos,
  textoPrivacidade: p.textoPrivacidade,
})

function montar(v: Valores, falha: Falha, termosSalvos: string) {
  const numero = (campo: keyof Valores, casas: number, exemplo: string) => {
    const lido = lerNumero(v[campo], casas)
    if (lido === undefined) falha(campo, avisoDeNumero(v[campo], exemplo))
    return lido
  }
  // Apagar faria o cliente aceitar uma versão vazia; nunca escritos, não travam o resto da tela.
  if (!v.textoTermos.trim() && comoNoServidor(termosSalvos)) falha('textoTermos', 'Escreva as regras de cancelamento.')
  return {
    ...v,
    percentualSinal: numero('percentualSinal', 2, '50 ou 37,5'),
    diasLembreteSinal: numero('diasLembreteSinal', 0, '3'),
    diasRetencaoFoto: numero('diasRetencaoFoto', 0, '90'),
    anosRetencaoFinanceiro: numero('anosRetencaoFinanceiro', 0, '5'),
  }
}

/** Como o servidor compara: só a quebra de linha diferente ou espaço nas pontas não sobe a versão. */
const comoNoServidor = (texto: string) => texto.replace(/\r\n?/g, '\n').trim()

const fusos = (atual: string) => [...new Set([atual, ...Intl.supportedValuesOf('timeZone')])].map((f) => ({ valor: f, texto: f }))

function DadosDaPapelaria({ inicial, marcar }: { inicial: Papelaria; marcar: Marcar }) {
  const { token } = useSessao()
  const [salvo, setSalvo] = useState(inicial)
  const [ok, setOk] = useState<string>()
  const [confirmando, setConfirmando] = useState(false)
  const form = useForm<Valores>({ defaultValues: deResposta(inicial) })
  const [termosAlheios, setTermosAlheios] = useState<string>()
  const { isDirty, errors } = form.formState
  // Ler dirtyFields liga o acompanhamento que o keepDirtyValues usa no conflito.
  void form.formState.dirtyFields
  const { enviando, gerais, setGerais, salvar } = useEnvio(form)
  useEffect(() => marcar('papelaria', isDirty), [isDirty, marcar])

  const enviar = salvar((v: Valores, falha) => montar(v, falha, salvo.textoTermos), async (t, corpo) => {
    try {
      const resposta = await chamar<Papelaria>(t, 'PATCH', '/api/v1/papelaria', { ...corpo, versao: salvo.versao })
      const subiu = resposta.versaoTermos !== salvo.versaoTermos
      setSalvo(resposta)
      form.reset(deResposta(resposta))
      setOk(subiu ? `Configurações salvas. As regras de cancelamento agora estão na versão ${resposta.versaoTermos}.` : 'Configurações salvas.')
    } catch (erro) {
      if (!(erro instanceof ErroDaApi) || erro.status !== 409) throw erro
      const atual = await chamar<Papelaria>(await token(), 'GET', '/api/v1/papelaria')
      const meus = comoNoServidor(form.getValues('textoTermos'))
      const lidos = comoNoServidor(salvo.textoTermos)
      const deles = comoNoServidor(atual.textoTermos)
      if (deles !== lidos && meus !== lidos && meus !== deles) setTermosAlheios(atual.textoTermos)
      setSalvo(atual)
      form.reset(deResposta(atual), { keepDirtyValues: true })
      setGerais([CONFLITO])
    }
  })

  function aoEnviar(e: SyntheticEvent) {
    e.preventDefault()
    setOk(undefined)
    const termos = comoNoServidor(form.getValues('textoTermos'))
    if (termos && termos !== comoNoServidor(salvo.textoTermos)) setConfirmando(true)
    else void enviar()
  }

  const campo = (config: CampoConfig) => (
    <Campo campo={config} registro={form.register(config.nome as keyof Valores)} erro={errors[config.nome as keyof Valores]} />
  )
  const nova = Number(salvo.versaoTermos) + 1

  return (
    <form noValidate onSubmit={aoEnviar}>
      <fieldset className="bloco">
        <legend>Dados da papelaria</legend>
        {campo({ nome: 'nome', rotulo: 'Nome', obrigatorio: true, maxLength: 120 })}
        {campo({ nome: 'telefone', rotulo: 'Telefone', tipo: 'tel', maxLength: 20 })}
        {campo({ nome: 'fuso', rotulo: 'Fuso horário', tipo: 'lista', opcoes: fusos(salvo.fuso), dica: 'É nele que se contam os dias de prazo e vencimento.' })}
      </fieldset>
      <fieldset className="bloco">
        <legend>Sinal e prazos</legend>
        {campo({ nome: 'percentualSinal', rotulo: 'Sinal (% do total)', obrigatorio: true, inputMode: 'decimal', dica: 'De 0 a 100. Com 0, o pedido não pede sinal.' })}
        {campo({ nome: 'diasLembreteSinal', rotulo: 'Lembrar do sinal depois de (dias)', obrigatorio: true, inputMode: 'numeric' })}
        {campo({ nome: 'diasRetencaoFoto', rotulo: 'Guardar as fotos por (dias)', inputMode: 'numeric', dica: 'Vazio: sem prazo definido.' })}
        {campo({ nome: 'anosRetencaoFinanceiro', rotulo: 'Guardar o financeiro por (anos)', obrigatorio: true, inputMode: 'numeric' })}
      </fieldset>
      <fieldset className="bloco">
        <legend>Textos</legend>
        {campo({ nome: 'textoConfirmacao', rotulo: 'Texto de confirmação do pedido', tipo: 'area', obrigatorio: true, maxLength: 1000 })}
        {campo({
          nome: 'textoTermos',
          rotulo: 'Regras de cancelamento (termos)',
          tipo: 'area',
          maxLength: 10_000,
          dica: `Versão ${salvo.versaoTermos}. O cliente aceita este texto antes do sinal; mudar o texto cria a versão ${nova}.`,
        })}
        {campo({
          nome: 'textoPrivacidade',
          rotulo: 'Política de privacidade',
          tipo: 'area',
          maxLength: 20_000,
          dica: 'O cliente lê em "Minha conta". Vazio: aparece como não publicada.',
        })}
        {!comoNoServidor(salvo.textoTermos) && (
          <p role="status" className="aviso-escolha">
            As regras de cancelamento ainda não foram escritas.
          </p>
        )}
        {termosAlheios !== undefined && (
          <div role="alert" className="aviso-escolha">
            <p>Outra pessoa mudou os termos. O texto do servidor agora é:</p>
            <blockquote className="texto-alheio">{termosAlheios || '(em branco)'}</blockquote>
            <div className="acoes">
              <Botao variante="secundario" onClick={() => setTermosAlheios(undefined)}>
                Manter o meu
              </Botao>
              <Botao
                variante="secundario"
                onClick={() => {
                  form.setValue('textoTermos', termosAlheios, { shouldDirty: true })
                  setTermosAlheios(undefined)
                }}
              >
                Usar o do servidor
              </Botao>
            </div>
          </div>
        )}
      </fieldset>

      {ok && <Aviso tipo="ok">{ok}</Aviso>}
      {gerais.length > 0 && (
        <Aviso tipo="erro">
          {gerais.map((g) => (
            <p key={g}>{g}</p>
          ))}
        </Aviso>
      )}
      <div className="acoes">
        <Botao type="submit" disabled={enviando || termosAlheios !== undefined}>
          Salvar
        </Botao>
      </div>
      <DialogoConfirmacao
        aberto={confirmando}
        titulo="Criar uma versão nova das regras?"
        confirmar="Salvar a versão nova"
        aoFechar={() => setConfirmando(false)}
        aoConfirmar={() => {
          setConfirmando(false)
          void enviar()
        }}
      >
        <p>
          As regras de cancelamento passam da versão {salvo.versaoTermos} para a {nova}. Os próximos aceites usam a nova. Não dá para voltar ao número
          anterior.
        </p>
      </DialogoConfirmacao>
    </form>
  )
}

type ValoresDaForma = { ativo: boolean; maximoParcelas: string }

const daForma = (f: FormaPagamento): ValoresDaForma => ({ ativo: f.ativo, maximoParcelas: String(f.maximoParcelas) })

function Forma({ inicial, marcar }: { inicial: FormaPagamento; marcar: Marcar }) {
  const { token } = useSessao()
  const [salva, setSalva] = useState(inicial)
  const [ok, setOk] = useState(false)
  const form = useForm<ValoresDaForma>({ defaultValues: daForma(inicial) })
  const { isDirty, errors } = form.formState
  void form.formState.dirtyFields
  const { enviando, gerais, setGerais, salvar } = useEnvio(form)
  useEffect(() => marcar(inicial.forma, isDirty), [inicial.forma, isDirty, marcar])

  const caminho = `/api/v1/formas-pagamento/${inicial.forma}`
  // Só o cartão de crédito aceita parcelas.
  const parcela = inicial.forma === 'cartao_credito'
  const enviar = salvar(
    (v, falha) => {
      const maximo = parcela ? lerNumero(v.maximoParcelas, 0) : 1
      if (maximo === undefined) falha('maximoParcelas', avisoDeNumero(v.maximoParcelas, '6'))
      return { ativo: v.ativo, maximoParcelas: maximo }
    },
    async (t, corpo) => {
      try {
        const resposta = await chamar<FormaPagamento>(t, 'PATCH', caminho, { ...corpo, versao: salva.versao })
        setSalva(resposta)
        form.reset(daForma(resposta))
        setOk(true)
      } catch (erro) {
        if (!(erro instanceof ErroDaApi) || erro.status !== 409) throw erro
        const todas = await chamar<FormaPagamento[]>(await token(), 'GET', '/api/v1/formas-pagamento')
        const atual = todas.find((f) => f.forma === inicial.forma)!
        setSalva(atual)
        form.reset(daForma(atual), { keepDirtyValues: true })
        setGerais([CONFLITO])
      }
    },
  )

  return (
    <form
      noValidate
      onSubmit={(e) => {
        setOk(false)
        void enviar(e)
      }}
    >
      <fieldset className="bloco">
        <legend>{salva.nome}</legend>
        <label className="marca-linha">
          <input type="checkbox" {...form.register('ativo')} />
          Aceitar esta forma
        </label>
        {parcela && (
          <Campo
            campo={{ nome: 'maximoParcelas', rotulo: 'Máximo de parcelas (1 a 24)', inputMode: 'numeric' }}
            registro={form.register('maximoParcelas')}
            erro={errors.maximoParcelas}
          />
        )}
        {ok && <Aviso tipo="ok">{salva.nome}: salvo.</Aviso>}
        {gerais.map((g) => (
          <Aviso key={g} tipo="erro">
            <p>{g}</p>
          </Aviso>
        ))}
        <div className="acoes">
          <Botao type="submit" variante="secundario" disabled={enviando} aria-label={`Salvar ${salva.nome}`}>
            Salvar
          </Botao>
        </div>
      </fieldset>
    </form>
  )
}
