import { useEffect, useMemo, useRef, useState, type CSSProperties } from 'react'
import { chamar, ErroDaApi } from '../api/cliente'
import { Aviso } from '../componentes/Aviso'
import { Botao } from '../componentes/Botao'
import { Espera } from '../componentes/Consulta'
import { DialogoConfirmacao } from '../componentes/DialogoConfirmacao'
import { classeDoSelo, situacoes } from '../componentes/situacoes'
import { useConsulta } from '../componentes/useConsulta'
import { config } from '../config'
import { useSessao } from '../sessao'
import { variaveis, type Tema } from '../tema/aplicarTema'
import { lerArquivoDoTema } from '../tema/arquivoDoTema'
import { avisosDeContraste } from '../tema/contraste'
import { aplicarResposta, type TemaResposta } from '../tema/marca'

export function Aparencia() {
  const consulta = useConsulta('tema', (token, sinal) => chamar<TemaResposta>(token, 'GET', '/api/v1/tema', undefined, sinal))
  return (
    <>
      <h1>Aparência</h1>
      {consulta.dados ? <Editor inicial={consulta.dados} /> : <Espera erro={consulta.erro} repetir={consulta.repetir} />}
    </>
  )
}

type Mensagem = { tipo: 'ok' | 'erro'; texto: string; detalhes?: string[] }

function Editor({ inicial }: { inicial: TemaResposta }) {
  const { token } = useSessao()
  const [salvo, setSalvo] = useState(inicial)
  const [tema, setTema] = useState(inicial.tema as Tema)
  const [logotipo, setLogotipo] = useState<File | null>(null)
  const [mensagem, setMensagem] = useState<Mensagem>()
  const [confirmando, setConfirmando] = useState(false)
  const [enviando, setEnviando] = useState(false)
  const emEnvio = useRef(false)
  const campoDoLogotipo = useRef<HTMLInputElement>(null)

  const novo = useMemo(() => (logotipo ? URL.createObjectURL(logotipo) : null), [logotipo])
  useEffect(() => () => void (novo && URL.revokeObjectURL(novo)), [novo])
  const avisos = useMemo(() => avisosDeContraste(tema), [tema])

  async function importar(arquivo: File | undefined) {
    if (!arquivo) return
    try {
      const { tema: lido, ignorados } = lerArquivoDoTema(await arquivo.text())
      setTema(lido)
      setMensagem({
        tipo: 'ok',
        texto: 'Tema importado. Confira a prévia e salve.',
        detalhes: ignorados.length > 0 ? [`Não mudam o site e ficaram de fora: ${ignorados.join(', ')}.`] : undefined,
      })
    } catch {
      setMensagem({ tipo: 'erro', texto: 'Não deu para ler o arquivo. Escolha um tema.json.' })
    }
  }

  async function mandar(metodo: 'PUT' | 'DELETE', feito: string) {
    if (emEnvio.current) return
    emEnvio.current = true
    setEnviando(true)
    setMensagem(undefined)
    try {
      const corpo = new FormData()
      corpo.set('tema', JSON.stringify(tema))
      corpo.set('versao', String(salvo.versao))
      if (logotipo) corpo.set('logotipo', logotipo)
      const resposta =
        metodo === 'PUT'
          ? await chamar<TemaResposta>(await token(), 'PUT', '/api/v1/tema', corpo)
          : await chamar<TemaResposta>(await token(), 'DELETE', `/api/v1/tema?versao=${salvo.versao}`)
      aplicarResposta(resposta)
      setSalvo(resposta)
      setTema(resposta.tema as Tema)
      setLogotipo(null)
      if (campoDoLogotipo.current) campoDoLogotipo.current.value = ''
      setMensagem({ tipo: 'ok', texto: feito })
    } catch (erro) {
      await falhou(erro)
    } finally {
      emEnvio.current = false
      setEnviando(false)
    }
  }

  async function falhou(erro: unknown) {
    if (!(erro instanceof ErroDaApi)) return setMensagem({ tipo: 'erro', texto: 'Algo deu errado. Tente de novo.' })
    if (erro.status === 409) {
      // Pega a versão nova sem perder o que está na tela.
      try {
        setSalvo(await chamar<TemaResposta>(await token(), 'GET', '/api/v1/tema'))
      } catch {
        return setMensagem({ tipo: 'erro', texto: erro.message })
      }
      return setMensagem({ tipo: 'erro', texto: 'A papelaria mudou desde que você abriu a tela. Confira e salve de novo.' })
    }
    const detalhes = Object.entries(erro.erros).flatMap(([campo, textos]) => textos.map((t) => `${campo}: ${t}`))
    setMensagem({ tipo: 'erro', texto: detalhes.length > 0 ? 'Nada foi salvo.' : erro.message, detalhes })
  }

  return (
    <>
      <div className="campo">
        <label htmlFor="arquivo-tema">Importar tema (tema.json)</label>
        <input id="arquivo-tema" type="file" accept=".json,application/json" onChange={(e) => void importar(e.target.files?.[0]).then(() => (e.target.value = ''))} />
      </div>
      <div className="campo">
        <label htmlFor="logotipo">Logotipo (PNG, JPEG ou WebP, até 2 MB)</label>
        <input id="logotipo" ref={campoDoLogotipo} type="file" accept="image/png,image/jpeg,image/webp" onChange={(e) => setLogotipo(e.target.files?.[0] ?? null)} />
      </div>

      <Previa tema={tema} nome={salvo.nome} logotipo={novo ?? (salvo.logotipo && `${config.apiUrl}${salvo.logotipo}`)} />

      {avisos.length > 0 && (
        <section aria-label="Contraste" className="contraste">
          <p>
            <strong>Difícil de ler:</strong> ajuste as cores no arquivo e importe de novo.
          </p>
          <ul>
            {avisos.map((a) => (
              <li key={a}>{a}</li>
            ))}
          </ul>
        </section>
      )}
      {mensagem && (
        <Aviso tipo={mensagem.tipo}>
          <p>{mensagem.texto}</p>
          {mensagem.detalhes?.map((d) => <p key={d}>{d}</p>)}
        </Aviso>
      )}

      <div className="acoes">
        <Botao disabled={enviando} onClick={() => void mandar('PUT', 'Aparência salva.')}>
          Salvar
        </Botao>
        <Botao variante="secundario" disabled={enviando} onClick={() => setConfirmando(true)}>
          Restaurar o neutro
        </Botao>
      </div>
      <DialogoConfirmacao
        aberto={confirmando}
        titulo="Restaurar o neutro?"
        confirmar="Restaurar"
        aoFechar={() => setConfirmando(false)}
        aoConfirmar={() => {
          setConfirmando(false)
          void mandar('DELETE', 'Aparência neutra restaurada.')
        }}
      >
        <p>As cores, as fontes e o logotipo salvos serão apagados.</p>
      </DialogoConfirmacao>
    </>
  )
}

/** Amostra com as variáveis do tema só aqui dentro; "tema-neutro" repõe o que ele não define. */
function Previa({ tema, nome, logotipo }: { tema: Tema; nome: string; logotipo: string | null }) {
  const estilo = Object.fromEntries(variaveis(tema).filter(([, v]) => v)) as CSSProperties
  return (
    <section aria-label="Prévia" className="tema-neutro previa" style={estilo}>
      {logotipo ? <img className="logotipo" src={logotipo} alt={nome || 'Logotipo'} /> : <p className="previa-titulo">Maunz</p>}
      <p className="previa-titulo">Caderno personalizado</p>
      <p>Texto comum da tela, como o cliente vai ler.</p>
      <p className="acoes">
        <span className="botao">Botão principal</span>
        <span className="botao secundario">Botão secundário</span>
      </p>
      <p className="previa-selos">
        {Object.entries(situacoes).map(([chave, texto]) => (
          <span key={chave} className={classeDoSelo(chave)}>
            {texto}
          </span>
        ))}
      </p>
    </section>
  )
}
