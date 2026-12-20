// Valores de desenvolvimento por padrão; em outro ambiente, defina as variáveis VITE_* na hora do build.
export const config = {
  apiUrl: import.meta.env.VITE_API_URL ?? 'http://localhost:5080',
  keycloakUrl: import.meta.env.VITE_KEYCLOAK_URL ?? 'http://localhost:8080/realms/maunz',
  keycloakClient: import.meta.env.VITE_KEYCLOAK_CLIENT ?? 'maunz-web',
}
