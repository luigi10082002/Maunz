import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './tema/tokens.css'
import './index.css'
import App from './App.tsx'
import { CAMINHO_DA_JANELA, gerenteDeLogin } from './auth'
import { restaurarTema } from './tema/aplicarTema'
import { carregarTema } from './tema/marca'

restaurarTema()
const raiz = createRoot(document.getElementById('root')!)

if (window.location.pathname === CAMINHO_DA_JANELA) {
  // Janela de "entrar de novo": entrega o resultado para a tela que a abriu e fecha.
  raiz.render(<p role="status">Pode fechar esta janela.</p>)
  void gerenteDeLogin.signinPopupCallback()
} else {
  void carregarTema()
  raiz.render(
    <StrictMode>
      <App />
    </StrictMode>,
  )
}
