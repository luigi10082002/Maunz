// Content-Security-Policy do site: o `vite preview` envia, e o proxy de produção repete (ver o README do sistema).

export type Destinos = { api: string; keycloak: string; arquivos: string }

export const destinosPadrao: Destinos = { api: 'http://localhost:5080', keycloak: 'http://localhost:8080/realms/maunz', arquivos: 'http://localhost:9000' }

export function politicaDeSeguranca({ api, keycloak, arquivos }: Destinos): string {
  const origem = (url: string) => new URL(url).origin
  const regras = {
    'default-src': ["'self'"],
    'script-src': ["'self'"],
    // O AG Grid cria elementos <style> na hora. O nonce pediria um HTML diferente a cada resposta, que o servidor de arquivos não faz.
    'style-src': ["'self'", "'unsafe-inline'"],
    // data: são os ícones do AG Grid; blob:, a imagem ainda não enviada; api, o logotipo; arquivos, o link assinado do armazenamento.
    'img-src': ["'self'", 'data:', 'blob:', origem(api), origem(arquivos)],
    'font-src': ["'self'"],
    'connect-src': ["'self'", origem(api), origem(keycloak), origem(arquivos)],
    'object-src': ["'none'"],
    'base-uri': ["'self'"],
    'form-action': ["'self'"],
    'frame-ancestors': ["'none'"],
  }
  return Object.entries(regras)
    .map(([nome, valores]) => `${nome} ${valores.join(' ')}`)
    .join('; ')
}
