import { useEffect, useRef, useState } from 'react'
import { baixar, chamar, ErroDaApi, type PedidoDeDados, type Privacidade } from '../api/cliente'
import { Aviso } from '../componentes/Aviso'
import { Botao } from '../componentes/Botao'
import { Espera } from '../componentes/Consulta'
import { DialogoConfirmacao } from '../componentes/DialogoConfirmacao'
import { useConsulta } from '../componentes/useConsulta'
import { config } from '../config'
import { useSessao } from '../sessao'

const quando = (instante: string) => new Date(instante).toLocaleDateString('pt-BR')

const situacaoDaExclusao: Record<string, string> = {
  pendente: 'Esperando a papelaria confirmar.',
  concluido: 'Concluída.',
  recusado: 'Recusada pela papelaria.',
}

/** Os dados do próprio cliente: cópia, exclusão e a política de privacidade (CA239). */
export function MinhaConta() {
  const { eu } = useSessao()
  useEffect(() => {
    document.title = 'Minha conta - Maunz'
  }, [])
  return (
    <>
      <h1>Minha conta e privacidade</h1>
      <section className="secao" aria-labelledby="titulo-dados">
        <h2 id="titulo-dados">Meus dados</h2>
        <dl>
          <dt>Nome</dt>
          <dd>{eu.nome}</dd>
          <dt>E-mail</dt>
          <dd>{eu.email}</dd>
        </dl>
        <p>
          Para mudar nome, e-mail ou senha, use a <a className="link-alvo" href={`${config.keycloakUrl}/account`} target="_blank" rel="noreferrer">página da sua conta</a>. A mudança aparece
          quando você entrar de novo.
        </p>
      </section>
      <PedidosDeDados />
      <Politica />
    </>
  )
}

function PedidosDeDados() {
  const { eu, token } = useSessao()
  const { dados, erro, repetir } = useConsulta('meus pedidos de dados', (t, sinal) => chamar<PedidoDeDados[]>(t, 'GET', '/api/v1/eu/dados', undefined, sinal))
  const emEnvio = useRef(false)
  const [ocupado, setOcupado] = useState(false)
  const [falha, setFalha] = useState('')
  const [confirmando, setConfirmando] = useState(false)
  // A lista vem da mais nova para a mais antiga: vale a última de cada tipo.
  const copia = dados?.find((p) => p.tipo === 'copia')
  const exclusao = dados?.find((p) => p.tipo === 'exclusao')

  /** Um pedido por vez; o clique repetido não faz nada. */
  async function fazer(acao: (t: string) => Promise<void>) {
    if (emEnvio.current) return
    emEnvio.current = true
    setOcupado(true)
    setFalha('')
    try {
      await acao(await token())
    } catch (e) {
      setFalha(e instanceof ErroDaApi ? e.message : 'Algo deu errado. Tente de novo.')
    } finally {
      emEnvio.current = false
      setOcupado(false)
    }
  }

  const pedir = (tipo: 'copia' | 'exclusao') =>
    fazer(async (t) => {
      try {
        await chamar(t, 'POST', '/api/v1/eu/dados', { tipo })
      } finally {
        repetir() // também no 409: já havia um pedido esperando
      }
    })

  const salvarCopia = (id: string) =>
    fazer(async (t) => {
      const endereco = URL.createObjectURL(await baixar(t, `/api/v1/eu/dados/${id}/copia`))
      const link = document.createElement('a')
      link.href = endereco
      link.download = 'meus-dados.zip'
      link.click()
      // Revogar na hora cancela o download em alguns navegadores.
      setTimeout(() => URL.revokeObjectURL(endereco), 60_000)
    })

  if (erro?.status === 403)
    return (
      <section className="secao" aria-labelledby="titulo-confirmar">
        <h2 id="titulo-confirmar">Confirme seu e-mail</h2>
        <p>Para pedir a cópia ou a exclusão dos dados, precisamos confirmar que {eu.email} é seu.</p>
        <ol>
          <li>
            Abra a mensagem de confirmação no seu e-mail. Se não achar, peça outra na{' '}
            <a className="link-alvo" href={`${config.keycloakUrl}/account`} target="_blank" rel="noreferrer">página da sua conta</a>.
          </li>
          <li>Clique no link da mensagem.</li>
          <li>Saia e entre de novo.</li>
        </ol>
        <p>Se não der certo, fale com a papelaria.</p>
      </section>
    )
  if (!dados) return <Espera erro={erro} repetir={repetir} />
  return (
    <>
      {falha && <Aviso tipo="erro">{falha}</Aviso>}
      <section className="secao" aria-labelledby="titulo-copia">
        <h2 id="titulo-copia">Cópia dos meus dados</h2>
        <p>Um arquivo ZIP com o seu cadastro, seus pedidos e as fotos ainda guardadas.</p>
        {copia ? (
          <>
            <p role="status">Pedida em {quando(copia.pedidoEm)}: pronta para baixar.</p>
            <div className="acoes">
              <Botao disabled={ocupado} onClick={() => void salvarCopia(copia.id)}>Baixar ZIP</Botao>
            </div>
          </>
        ) : (
          <div className="acoes">
            <Botao disabled={ocupado} onClick={() => void pedir('copia')}>Pedir cópia</Botao>
          </div>
        )}
      </section>
      <section className="secao" aria-labelledby="titulo-exclusao">
        <h2 id="titulo-exclusao">Excluir meus dados</h2>
        {exclusao && (
          <>
            <p role="status">
              Pedida em {quando(exclusao.pedidoEm)}. {situacaoDaExclusao[exclusao.status]}
            </p>
            {exclusao.motivo && <p className="texto-livre">Motivo: {exclusao.motivo}</p>}
          </>
        )}
        {exclusao?.status !== 'pendente' && (
          <div className="acoes">
            <Botao variante="perigo" disabled={ocupado} onClick={() => setConfirmando(true)}>Pedir exclusão</Botao>
          </div>
        )}
      </section>
      <DialogoConfirmacao
        aberto={confirmando}
        titulo="Pedir a exclusão dos seus dados?"
        confirmar="Pedir a exclusão"
        aoFechar={() => setConfirmando(false)}
        aoConfirmar={() => {
          setConfirmando(false)
          void pedir('exclusao')
        }}
      >
        <p>A papelaria confere e confirma. Depois disso, seu cadastro, textos e fotos são apagados e a conta deixa de existir. Não tem volta.</p>
        <p>Se quiser guardar uma cópia, baixe antes.</p>
      </DialogoConfirmacao>
    </>
  )
}

/** Também é a tela pública /privacidade, onde o título é o da página. */
export function Politica({ Titulo = 'h2' }: { Titulo?: 'h1' | 'h2' }) {
  const { dados, erro, repetir } = useConsulta('privacidade', (t, sinal) => chamar<Privacidade>(t, 'GET', '/api/v1/papelaria/privacidade', undefined, sinal))
  return (
    <section className="secao" aria-labelledby="titulo-politica">
      <Titulo id="titulo-politica">Política de privacidade</Titulo>
      {!dados ? <Espera erro={erro} repetir={repetir} /> : <p className={dados.texto ? 'texto-livre' : undefined}>{dados.texto || 'A papelaria ainda não publicou a política de privacidade.'}</p>}
    </section>
  )
}
