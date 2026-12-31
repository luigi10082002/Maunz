import { Suspense, useEffect, useState } from 'react'
import { Outlet, useLocation } from 'react-router'
import { SESSAO_ACABOU } from '../api/cliente'
import { entrarNaJanela, gerenteDeLogin } from '../auth'
import { BarraNavegacao } from '../componentes/BarraNavegacao'
import { Botao } from '../componentes/Botao'
import { Dialogo } from '../componentes/Dialogo'
import { Carregando } from '../componentes/Estados'
import { menuDe, useSessao } from '../sessao'

/** Barra de cima com o menu do papel; o conteúdo da tela vai em <main>. */
export function Quadro() {
  const { eu } = useSessao()
  const { pathname } = useLocation()
  // As telas de pedido põem o próprio título na aba; nas outras, volta o do site.
  useEffect(() => {
    if (!pathname.startsWith('/pedidos')) document.title = 'Maunz'
  }, [pathname])
  return (
    <>
      <BarraNavegacao itens={menuDe(eu.papeis)} aoSair={() => void gerenteDeLogin.signoutRedirect()} />
      <main>
        <Suspense fallback={<Carregando />}>
          <Outlet />
        </Suspense>
      </main>
      <SessaoAcabou />
    </>
  )
}

/** O login não pôde ser renovado: avisa sem tirar a pessoa da tela, para nada digitado se perder. */
function SessaoAcabou() {
  const [aberto, setAberto] = useState(false)
  const [falha, setFalha] = useState(false)
  useEffect(() => {
    const abrir = () => setAberto(true)
    window.addEventListener(SESSAO_ACABOU, abrir)
    return () => window.removeEventListener(SESSAO_ACABOU, abrir)
  }, [])

  async function entrarDeNovo() {
    setFalha(false)
    try {
      await entrarNaJanela()
      setAberto(false)
    } catch {
      setFalha(true)
    }
  }

  return (
    <Dialogo aberto={aberto} titulo="Sua sessão acabou" aoFechar={() => setAberto(false)}>
      <p>Entre de novo para continuar. O que você digitou continua na tela.</p>
      {falha && <p role="alert" className="erro">Não deu para entrar. Se o navegador bloqueou a janela, permita e tente de novo.</p>}
      <div className="acoes">
        <Botao autoFocus onClick={() => void entrarDeNovo()}>
          Entrar de novo
        </Botao>
        <Botao variante="secundario" onClick={() => setAberto(false)}>
          Agora não
        </Botao>
      </div>
    </Dialogo>
  )
}

