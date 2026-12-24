import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'
import App from './App.tsx'
import { CAMINHO_DA_JANELA, gerenteDeLogin } from './auth'

const raiz = createRoot(document.getElementById('root')!)

if (window.location.pathname === CAMINHO_DA_JANELA) {
  // Janela de "entrar de novo": entrega o resultado para a tela que a abriu e fecha.
  raiz.render(<p role="status">Pode fechar esta janela.</p>)
  void gerenteDeLogin.signinPopupCallback()
} else {
  raiz.render(
    <StrictMode>
      <App />
    </StrictMode>,
  )
}
