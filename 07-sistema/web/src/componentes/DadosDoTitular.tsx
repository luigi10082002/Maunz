import { useRef, useState, type FormEvent } from 'react'
import { baixar, chamar, ErroDaApi, type Anonimizado } from '../api/cliente'
import { useSessao } from '../sessao'
import { Aviso } from './Aviso'
import { Botao } from './Botao'
import { Dialogo } from './Dialogo'

type Cadastro = { nome: string; versao: number }

type Props = Cadastro & {
  clienteId: string
  /** Busca de novo o nome e a versão, depois de um 409. */
  reler: (token: string) => Promise<Cadastro>
  /** Chamada quando a pessoa fecha o aviso de que a anonimização foi feita. */
  aoMudar: () => void
}

const aContaDeLogin: Record<string, string> = {
  removida: 'A conta de login foi removida.',
  sem_conta: 'O cliente não tinha conta de login.',
  mantida: 'A conta de login é de alguém da equipe e foi mantida.',
  pendente: 'A conta de login ainda não foi removida do Keycloak. Tente de novo.',
}

const igual = (a: string, b: string) => a.trim().toLocaleLowerCase('pt-BR') === b.trim().toLocaleLowerCase('pt-BR')

/** Cópia dos dados e anonimização de um cliente (CA250). */
export function DadosDoTitular({ clienteId, reler, aoMudar, ...props }: Props) {
  const { token } = useSessao()
  const emEnvio = useRef(false)
  const [ocupado, setOcupado] = useState(false)
  const [falha, setFalha] = useState('')
  const [aberto, setAberto] = useState(false)
  const [relido, setRelido] = useState<Cadastro | null>(null)
  const [digitado, setDigitado] = useState('')
  const [feito, setFeito] = useState<Anonimizado | null>(null)
  const atual = relido ?? props
  const confere = igual(digitado, atual.nome)
  const id = `confirmar-${clienteId}`

  async function fazer(acao: (t: string) => Promise<void>) {
    if (emEnvio.current) return
    emEnvio.current = true
    setOcupado(true)
    setFalha('')
    try {
      await acao(await token())
    } catch (erro) {
      setFalha(erro instanceof ErroDaApi ? erro.message : 'Algo deu errado. Tente de novo.')
    } finally {
      emEnvio.current = false
      setOcupado(false)
    }
  }

  const copiar = () =>
    fazer(async (t) => {
      const endereco = URL.createObjectURL(await baixar(t, `/api/v1/clientes/${clienteId}/copia`, 'POST'))
      const link = document.createElement('a')
      link.href = endereco
      link.download = 'dados-do-cliente.zip'
      link.click()
      // Revogar na hora cancela o download em alguns navegadores.
      setTimeout(() => URL.revokeObjectURL(endereco), 60_000)
    })

  // Repetir depois de feita só insiste na conta do Keycloak.
  const anonimizar = () =>
    fazer(async (t) => {
      try {
        setFeito(await chamar<Anonimizado>(t, 'POST', `/api/v1/clientes/${clienteId}/anonimizacao`, { versao: atual.versao, confirmacao: true }))
      } catch (erro) {
        if (erro instanceof ErroDaApi && erro.status === 409) setRelido(await reler(t))
        throw erro
      }
    })

  function confirmar(e: FormEvent) {
    e.preventDefault()
    if (confere) void anonimizar()
  }

  const fechar = () => setAberto(false)

  /** Todo fechamento passa pelo evento do diálogo: botão, Esc ou depois de feito. */
  function aoFechar() {
    setAberto(false)
    setDigitado('')
    setFalha('')
    if (feito) aoMudar()
  }

  return (
    <>
      {falha && !aberto && <Aviso tipo="erro">{falha}</Aviso>}
      <div className="acoes">
        <Botao variante="secundario" disabled={ocupado} onClick={() => void copiar()}>Baixar cópia dos dados</Botao>
        <Botao variante="perigo" disabled={ocupado} onClick={() => setAberto(true)}>Anonimizar</Botao>
      </div>
      <Dialogo aberto={aberto} titulo={feito ? 'Dados anonimizados' : `Anonimizar ${atual.nome}?`} aoFechar={aoFechar}>
        {falha && <Aviso tipo="erro">{falha}</Aviso>}
        {feito ? (
          <>
            <p role="status">Os dados foram anonimizados. {aContaDeLogin[feito.conta]}</p>
            <div className="acoes">
              {feito.conta === 'pendente' && (
                <Botao variante="secundario" disabled={ocupado} onClick={() => void anonimizar()}>Tentar remover a conta</Botao>
              )}
              <Botao onClick={fechar}>Fechar</Botao>
            </div>
          </>
        ) : (
          <form onSubmit={confirmar}>
            <p><strong>Não tem volta.</strong></p>
            <p>Perde-se: nome, contato e CPF do cadastro, textos das peças e dos pedidos, fotos e referências e a conta de login do cliente.</p>
            <p>Fica: pedidos, cobranças, recebimentos e a auditoria, sem dados pessoais, pelo prazo legal.</p>
            <p>Com pedido aberto, é recusado: entregue ou cancele antes.</p>
            <div className="campo">
              <label htmlFor={id}>Digite o nome do cliente para confirmar: {atual.nome}</label>
              <input id={id} value={digitado} autoComplete="off" onChange={(e) => setDigitado(e.target.value)} />
            </div>
            <div className="acoes">
              <Botao variante="secundario" onClick={fechar}>Cancelar</Botao>
              <Botao variante="perigo" type="submit" disabled={!confere || ocupado}>Anonimizar de vez</Botao>
            </div>
          </form>
        )}
      </Dialogo>
    </>
  )
}
