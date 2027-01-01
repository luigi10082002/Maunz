import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { buscarTodos, chamar, ErroDaApi, type Inventario, type Saldo, type SaldoMudado } from '../api/cliente'
import { Aviso } from '../componentes/Aviso'
import { Botao } from '../componentes/Botao'
import { Espera } from '../componentes/Consulta'
import { Gerais } from '../componentes/Gerais'
import { useConsulta } from '../componentes/useConsulta'
import { avisoDeNumero, lerNumero, quantidade } from '../numeros'
import { useSessao } from '../sessao'

/** `saldoVisto` é o saldo na tela quando se contou; `antes` marca o item que o 409 mandou reconferir. */
type Contado = { contado: string; saldoVisto: number; antes?: number }
/** `envio` repete a chave e o instante enquanto nada muda: a resposta perdida não grava duas contagens. */
type Rascunho = { itens: Record<string, Contado>; observacao: string; envio?: { chave: string; contadoEm: string } }

const vazio = (): Rascunho => ({ itens: {}, observacao: '' })

function ler(chave: string): Rascunho {
  try {
    return JSON.parse(localStorage.getItem(chave) ?? 'null') ?? vazio()
  } catch {
    return vazio()
  }
}

export function Contagem() {
  useEffect(() => {
    document.title = 'Contagem - Maunz'
  }, [])
  const { eu, token } = useSessao()
  // Por usuário: outro login no mesmo aparelho não vê a contagem.
  const onde = `maunz:contagem:${eu.id}`
  const [rascunho, setRascunho] = useState(() => ler(onde))
  const { dados, erro, repetir } = useConsulta('contagem', (t, sinal) => buscarTodos<Saldo>(t, '/api/v1/estoque', sinal))
  const [erros, setErros] = useState<Record<string, string>>({})
  const [gerais, setGerais] = useState<string[]>([])
  const [feito, setFeito] = useState<Inventario | null>(null)
  const [enviando, setEnviando] = useState(false)
  const emEnvio = useRef(false)

  function guardar(novo: Rascunho) {
    if (Object.keys(novo.itens).length === 0 && !novo.observacao) localStorage.removeItem(onde)
    else localStorage.setItem(onde, JSON.stringify(novo))
    setRascunho(novo)
  }

  function contar(s: Saldo, contado: string) {
    const itens = { ...rascunho.itens }
    if (contado) itens[s.insumoId] = { contado, saldoVisto: Number(s.saldo) }
    else delete itens[s.insumoId]
    setFeito(null)
    guardar({ itens, observacao: rascunho.observacao })
  }

  const contados = dados?.filter((s) => rascunho.itens[s.insumoId]?.contado.trim()) ?? []
  const reconferir = contados.filter((s) => rascunho.itens[s.insumoId].antes !== undefined)

  async function enviar(e: FormEvent) {
    e.preventDefault()
    if (emEnvio.current) return
    const falhas: Record<string, string> = {}
    const itens = contados.map((s) => {
      const { contado, saldoVisto } = rascunho.itens[s.insumoId]
      const n = lerNumero(contado, 3)
      if (n == null) falhas[s.insumoId] = avisoDeNumero(contado, '2,5')
      else if (n < 0) falhas[s.insumoId] = 'O contado não pode ser negativo.'
      return { insumoId: s.insumoId, contado: n, saldoVisto }
    })
    setErros(falhas)
    setGerais([])
    const primeiro = Object.keys(falhas)[0]
    if (primeiro) return document.getElementById(`contado-${primeiro}`)?.focus()
    if (itens.length === 0) return setGerais(['Conte ao menos um item.'])
    if (reconferir.length > 0) return setGerais(['Reconfira os itens marcados antes de enviar.'])

    const envio = rascunho.envio ?? { chave: crypto.randomUUID(), contadoEm: new Date().toISOString() }
    guardar({ ...rascunho, envio })
    emEnvio.current = true
    setEnviando(true)
    try {
      const corpo = { contadoEm: envio.contadoEm, observacao: rascunho.observacao.trim() || null, itens }
      const inventario = await chamar<Inventario>(await token(), 'POST', '/api/v1/estoque/inventarios', corpo, undefined, envio.chave)
      guardar(vazio())
      setFeito(inventario)
      repetir()
    } catch (falha) {
      if (!(falha instanceof ErroDaApi)) return setGerais(['Algo deu errado. Tente de novo.'])
      if (falha.status === 409) {
        const marcados = { ...rascunho.itens }
        for (const m of (falha.dados?.itens ?? []) as SaldoMudado[])
          marcados[m.insumoId] = { ...marcados[m.insumoId], saldoVisto: Number(m.saldoAtual), antes: Number(m.saldoVisto) }
        guardar({ itens: marcados, observacao: rascunho.observacao })
        setGerais([`${falha.message} Nada foi gravado.`])
        repetir()
      } else {
        const campos = Object.entries(falha.erros).flatMap(([campo, mensagens]) => {
          const n = /^itens\[(\d+)\]/.exec(campo)?.[1]
          return mensagens.map((m) => (n ? `${contados[Number(n)]?.nome}: ${m}` : m))
        })
        setGerais(campos.length > 0 ? campos : [falha.message])
      }
    } finally {
      emEnvio.current = false
      setEnviando(false)
    }
  }

  const ajustados = feito?.itens.filter((i) => Number(i.diferenca) !== 0) ?? []
  return (
    <>
      <Link className="voltar" to="/estoque">Voltar para o estoque</Link>
      <h1>Contagem do estoque</h1>
      <p className="proximo-passo">Digite o que há de cada item. O que ficar em branco não entra. O digitado fica guardado neste aparelho.</p>
      {feito && (
        <Aviso tipo="ok">
          <p>Contagem registrada: {feito.itens.length} contados, {ajustados.length} ajustados.</p>
          {ajustados.map((i) => (
            <p key={i.insumoId}>{i.nome}: {Number(i.diferenca) > 0 && '+'}{quantidade(i.diferenca)} {i.unidade}</p>
          ))}
        </Aviso>
      )}
      <Gerais mensagens={gerais} />
      {!dados && <Espera erro={erro} repetir={repetir} />}
      {dados && (
        <form onSubmit={enviar} noValidate aria-label="Contagem">
          {reconferir.length > 0 && (
            <section aria-labelledby="titulo-reconferir">
              <h2 id="titulo-reconferir">Reconferir</h2>
              <ul>
                {reconferir.map((s) => (
                  <li key={s.insumoId}>
                    <a className="link-alvo" href={`#contado-${s.insumoId}`}>{s.nome}</a>: o saldo era {quantidade(rascunho.itens[s.insumoId].antes!)} e agora é {quantidade(s.saldo)} {s.unidade}
                  </li>
                ))}
              </ul>
            </section>
          )}
          <ul className="cartoes" aria-label="Itens">
            {dados.map((s) => {
              const item = rascunho.itens[s.insumoId]
              const id = `contado-${s.insumoId}`
              return (
                <li key={s.insumoId} className="cartao">
                  <div className="campo">
                    <label htmlFor={id}>{s.nome} ({s.unidade})</label>
                    <p className="dica">Saldo no sistema: {quantidade(s.saldo)}</p>
                    <input
                      id={id} inputMode="decimal" autoComplete="off" value={item?.contado ?? ''} onChange={(e) => contar(s, e.target.value)}
                      aria-invalid={erros[s.insumoId] ? true : undefined} aria-describedby={erros[s.insumoId] ? `${id}-erro` : undefined}
                    />
                    {erros[s.insumoId] && <p id={`${id}-erro`} className="erro">{erros[s.insumoId]}</p>}
                  </div>
                  {item?.antes !== undefined && (
                    <>
                      <p className="erro">O saldo mudou: confira a contagem.</p>
                      <Botao variante="secundario" aria-label={`Conferi ${s.nome}`} onClick={() => contar(s, item.contado)}>Conferi, está certo</Botao>
                    </>
                  )}
                </li>
              )
            })}
          </ul>
          <div className="campo">
            <label htmlFor="observacao">Observação (opcional)</label>
            <textarea id="observacao" rows={3} maxLength={1000} value={rascunho.observacao} onChange={(e) => guardar({ itens: rascunho.itens, observacao: e.target.value })} />
          </div>
          <p role="status">{contados.length} {contados.length === 1 ? 'item contado' : 'itens contados'}</p>
          <div className="acoes">
            <button type="submit" disabled={enviando}>Enviar contagem</button>
          </div>
        </form>
      )}
    </>
  )
}
