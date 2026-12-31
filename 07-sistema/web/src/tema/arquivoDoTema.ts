import type { Tema } from './aplicarTema'

type Objeto = Record<string, unknown>
const ehObjeto = (v: unknown): v is Objeto => typeof v === 'object' && v !== null && !Array.isArray(v)

/**
 * Lê um tema.json. Sai o que o formato descreve mas o site não aplica (nome, arquivos de fonte, sombra...);
 * chave desconhecida segue, para o servidor recusar e apontar.
 */
export function lerArquivoDoTema(texto: string): { tema: Tema; ignorados: string[] } {
  const lido: unknown = JSON.parse(texto)
  if (!ehObjeto(lido)) throw new Error('Não é um tema.')
  const ignorados: string[] = []
  const sem = (objeto: Objeto, chaves: string[], onde = '') => {
    const resto = { ...objeto }
    for (const chave of chaves)
      if (chave in resto) {
        delete resto[chave]
        ignorados.push(onde + chave)
      }
    return resto
  }

  const tema = sem(lido, ['$descricao', 'nome', 'logo', 'tamanhos_px'])
  if (ehObjeto(tema.fontes)) {
    const fontes = sem(tema.fontes, ['rotulo'], 'fontes.')
    for (const papel of ['titulo', 'texto']) {
      const fonte = fontes[papel]
      if (ehObjeto(fonte)) fontes[papel] = sem(fonte, ['arquivo', 'peso', 'eixos'], `fontes.${papel}.`)
    }
    tema.fontes = fontes
  }
  if (ehObjeto(tema.forma)) tema.forma = sem(tema.forma, ['sombra'], 'forma.')
  return { tema: { versao_formato: 1, ...tema } as Tema, ignorados }
}
