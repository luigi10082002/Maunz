import { UserManager, WebStorageStateStore } from 'oidc-client-ts'
import { config } from './config'

// Fluxo authorization code com PKCE (o oidc-client-ts usa S256 por padrão), sem segredo no navegador.
export const gerenteDeLogin = new UserManager({
  authority: config.keycloakUrl,
  client_id: config.keycloakClient,
  redirect_uri: window.location.origin + '/',
  post_logout_redirect_uri: window.location.origin + '/',
  response_type: 'code',
  scope: 'openid profile email',
  userStore: new WebStorageStateStore({ store: window.sessionStorage }),
})

const CHAVE_VOLTA = 'maunz:voltar'

/** Guarda a tela atual para voltar a ela depois do login. */
export function entrar(): Promise<void> {
  window.sessionStorage.setItem(CHAVE_VOLTA, window.location.pathname + window.location.search)
  return gerenteDeLogin.signinRedirect()
}

let conclusao: Promise<void> | undefined

/** Se a página voltou do Keycloak com ?code=, conclui o login e limpa o endereço. Só roda uma vez: o código não vale duas. */
export function concluirLoginSeHouver(): Promise<void> {
  conclusao ??= (async () => {
    const parametros = new URLSearchParams(window.location.search)
    if (!parametros.has('code') || !parametros.has('state')) return
    await gerenteDeLogin.signinRedirectCallback()
    const volta = window.sessionStorage.getItem(CHAVE_VOLTA)
    window.sessionStorage.removeItem(CHAVE_VOLTA)
    window.history.replaceState({}, document.title, volta?.startsWith('/') ? volta : window.location.pathname)
  })()
  return conclusao
}
