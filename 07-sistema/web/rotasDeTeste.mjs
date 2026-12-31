/** Tira do documento OpenAPI as rotas que começam por /teste/. */
export const semRotasDeTeste = (documento) => ({
  ...documento,
  paths: Object.fromEntries(Object.entries(documento.paths).filter(([caminho]) => !caminho.startsWith('/teste/'))),
})
