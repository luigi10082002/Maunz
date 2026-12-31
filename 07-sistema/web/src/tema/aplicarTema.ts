/** Formato do tema.json. Só chaves conhecidas valem: nada de CSS livre. */
export type Tema = {
  versao_formato?: number
  cores?: Record<string, string>
  situacoes_do_pedido?: Record<string, { fundo?: string; texto?: string }>
  fontes?: { titulo?: { familia?: string }; texto?: { familia?: string } }
  forma?: Record<string, string>
}

const CHAVE = 'maunz:tema'

const cores = ['marca', 'marca_forte', 'marca_escura', 'marca_clara', 'marca_suave', 'acento', 'acento_forte', 'acento_claro', 'salvia', 'papel', 'creme', 'superficie', 'tinta', 'tinta_suave', 'borda', 'linha', 'sucesso', 'aviso', 'erro', 'info']
const situacoes = ['rascunho', 'enviado', 'aguardando_sinal', 'sinal_pago', 'em_producao', 'pronto', 'entregue', 'cancelado']
const reservas = { Fraunces: 'Georgia, serif', Nunito: 'system-ui, sans-serif' } as const
const medidas = { raio_campo: ['--raio-campo', 0, 32], raio_botao: ['--raio-botao', 0, 32], raio_cartao: ['--raio-cartao', 0, 48], raio_selo: ['--raio-selo', 0, 999], alvo_toque_min: ['--alvo-toque', 44, 64], espaco_base: ['--espaco', 4, 16] } as const

/** Variáveis CSS que o tema define; o que faltar ou for inválido fica com o neutro. */
export function variaveis(tema: Tema): [string, string | undefined][] {
  const cor = (valor?: string) => (valor && /^#[0-9a-f]{6}$/i.test(valor) ? valor : undefined)
  const medida = (valor: string | undefined, minimo: number, maximo: number) => {
    const px = /^(\d+)px$/.exec(valor ?? '')
    return px && Number(px[1]) >= minimo && Number(px[1]) <= maximo ? valor : undefined
  }
  const fonte = (familia?: string) => (familia && Object.hasOwn(reservas, familia) ? `'${familia}', ${reservas[familia as keyof typeof reservas]}` : undefined)
  return [
    ...cores.map((c): [string, string | undefined] => [`--cor-${c.replaceAll('_', '-')}`, cor(tema.cores?.[c])]),
    ...situacoes.flatMap((s): [string, string | undefined][] => [
      [`--situacao-${s}-fundo`, cor(tema.situacoes_do_pedido?.[s]?.fundo)],
      [`--situacao-${s}-texto`, cor(tema.situacoes_do_pedido?.[s]?.texto)],
    ]),
    ['--fonte-titulo', fonte(tema.fontes?.titulo?.familia)],
    ['--fonte-texto', fonte(tema.fontes?.texto?.familia)],
    ...Object.entries(medidas).map(([chave, [nome, minimo, maximo]]): [string, string | undefined] => [nome, medida(tema.forma?.[chave], minimo, maximo)]),
  ]
}

/** Troca as variáveis do tema e o guarda para a próxima abertura; null volta ao neutro. */
export function aplicarTema(tema: Tema | null) {
  const estilo = document.documentElement.style
  for (const [nome, valor] of variaveis(tema ?? {})) {
    if (valor) estilo.setProperty(nome, valor)
    else estilo.removeProperty(nome)
  }
  // Cor da barra do navegador e do app instalado. O manifesto é um arquivo fixo; esta marca vale por cima dele.
  const barra = variaveis(tema ?? {}).find(([nome]) => nome === '--cor-marca-forte')?.[1]
  document.querySelector('meta[name="theme-color"]')?.setAttribute('content', barra ?? '#2b4c7e')
  try {
    if (tema) localStorage.setItem(CHAVE, JSON.stringify(tema))
    else localStorage.removeItem(CHAVE)
  } catch {
    // Sem armazenamento (modo privado): o tema vale só nesta abertura.
  }
}

/** Aplica o último tema antes da primeira pintura, para a tela não piscar. */
export function restaurarTema() {
  try {
    const guardado = localStorage.getItem(CHAVE)
    if (guardado) aplicarTema(JSON.parse(guardado) as Tema)
  } catch {
    // Tema guardado ilegível: fica o neutro.
  }
}
