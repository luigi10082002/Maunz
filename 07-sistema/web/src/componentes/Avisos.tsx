import { useEffect } from 'react'
import { useBlocker } from 'react-router'
import { Dialogo } from './Dialogo'

/** Aviso ao sair com alterações: troca de tela ou de seção pelo app e fechar a aba. Um por tela. */
export function AvisoDeSaida({ sujo }: { sujo: boolean }) {
  const bloqueio = useBlocker(({ currentLocation, nextLocation }) => sujo && (currentLocation.pathname !== nextLocation.pathname || currentLocation.search !== nextLocation.search))
  useEffect(() => {
    if (!sujo) return
    const aoSair = (e: BeforeUnloadEvent) => e.preventDefault()
    window.addEventListener('beforeunload', aoSair)
    return () => window.removeEventListener('beforeunload', aoSair)
  }, [sujo])

  const ficar = () => bloqueio.state === 'blocked' && bloqueio.reset()
  return (
    <Dialogo aberto={bloqueio.state === 'blocked'} titulo="Sair sem salvar?" aoFechar={ficar}>
      <p>O que você digitou será perdido.</p>
      <div className="acoes">
        <button type="button" className="secundario" autoFocus onClick={ficar}>
          Continuar editando
        </button>
        <button type="button" className="perigo" onClick={() => bloqueio.state === 'blocked' && bloqueio.proceed()}>
          Sair sem salvar
        </button>
      </div>
    </Dialogo>
  )
}

/** Alguém salvou antes: recarregar ou manter o digitado. "o" é como citar o cadastro ("este cliente"). */
export function AvisoDeConflito({ o, aoRecarregar, aoManter }: { o: string; aoRecarregar: () => void; aoManter: () => void }) {
  return (
    <div role="alert" className="caixa-erro">
      <p>Alguém alterou {o} antes de você. Se mantiver o que digitou e salvar, a alteração da outra pessoa será substituída.</p>
      <div className="acoes">
        <button type="button" onClick={aoRecarregar}>
          Recarregar e perder o que digitei
        </button>
        <button type="button" className="secundario" onClick={aoManter}>
          Manter o que digitei
        </button>
      </div>
    </div>
  )
}
