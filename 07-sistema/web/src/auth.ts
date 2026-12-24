import { ErrorResponse, UserManager, WebStorageStateStore, type User } from 'oidc-client-ts'
import { avisarSessaoAcabou, ErroDaApi } from './api/cliente'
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

/** Endereço que só a janela de "entrar de novo" usa: assim a tela de trás não perde o que foi digitado. */
export const CAMINHO_DA_JANELA = '/entrar-janela'

let renovacao: Promise<User | null> | null = null
function renovar(): Promise<User | null> {
  renovacao ??= gerenteDeLogin.signinSilent().finally(() => {
    renovacao = null
  })
  return renovacao
}

/** Token que ainda vale; se está para vencer (aba adormecida, por exemplo), renova antes. */
export async function tokenValido(): Promise<string> {
  const pessoa = await gerenteDeLogin.getUser()
  if (pessoa && (pessoa.expires_in ?? 0) > 30) return pessoa.access_token
  if (pessoa?.refresh_token) {
    try {
      const nova = await renovar()
      if (nova) return nova.access_token
    } catch (erro) {
      // Sem resposta do Keycloak não quer dizer que o login acabou.
      if (!(erro instanceof ErrorResponse)) throw new ErroDaApi(0, 'Não conseguimos renovar o seu acesso. Confira a internet e tente de novo.')
    }
  }
  avisarSessaoAcabou()
  throw new ErroDaApi(401, 'Sua sessão acabou. Entre de novo.')
}

// A renovação automática do oidc-client-ts age um minuto antes; se mesmo assim vencer, tenta e avisa.
gerenteDeLogin.events.addAccessTokenExpired(() => void tokenValido().catch(() => undefined))

/** Entra de novo numa janela à parte, sem sair da tela atual. */
export async function entrarNaJanela(): Promise<void> {
  const antes = (await gerenteDeLogin.getUser())?.profile.sub
  const pessoa = await gerenteDeLogin.signinPopup({ redirect_uri: window.location.origin + CAMINHO_DA_JANELA })
  // Se outra pessoa entrou, a tela que ficou aberta não é dela.
  if (antes && pessoa.profile.sub !== antes) window.location.assign('/')
}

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
