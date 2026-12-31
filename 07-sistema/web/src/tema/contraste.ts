import { variaveis, type Tema } from './aplicarTema'
import tokens from './tokens.css?raw'

const neutro = Object.fromEntries([...tokens.matchAll(/(--[\w-]+): (#[0-9a-f]{6});/gi)].map((m) => [m[1], m[2]]))

export function contraste(a: string, b: string) {
  const luz = (hex: string) => {
    const [r, g, azul] = [1, 3, 5].map((i) => {
      const c = parseInt(hex.slice(i, i + 2), 16) / 255
      return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4
    })
    return 0.2126 * r + 0.7152 * g + 0.0722 * azul
  }
  const [claro, escuro] = [luz(a), luz(b)].sort((x, y) => y - x)
  return (claro + 0.05) / (escuro + 0.05)
}

const textos = ['tinta', 'tinta-suave', 'marca-forte', 'marca-escura', 'sucesso', 'aviso', 'erro', 'info']
const contornos = ['borda', 'acento-forte']
const situacoes = ['rascunho', 'enviado', 'aguardando_sinal', 'sinal_pago', 'em_producao', 'pronto', 'entregue', 'cancelado']

const pares: [string, string, number][] = [
  ...textos.flatMap((c) => ['papel', 'creme', 'superficie'].map((f): [string, string, number] => [`--cor-${c}`, `--cor-${f}`, 4.5])),
  ...contornos.flatMap((c) => ['papel', 'superficie'].map((f): [string, string, number] => [`--cor-${c}`, `--cor-${f}`, 3])),
  ...situacoes.map((s): [string, string, number] => [`--situacao-${s}-texto`, `--situacao-${s}-fundo`, 4.5]),
]

const nome = (variavel: string) => variavel.replace(/^--(cor|situacao)-/, '').replaceAll('-', ' ').replaceAll('_', ' ')
const razao = (n: number) => (Math.floor(n * 10) / 10).toLocaleString('pt-BR')

/** Avisos das combinações que o tema deixa abaixo do mínimo; o que ele não define vale o neutro. */
export function avisosDeContraste(tema: Tema): string[] {
  const cores = { ...neutro, ...Object.fromEntries(variaveis(tema).filter(([, v]) => v)) } as Record<string, string>
  return pares.flatMap(([frente, fundo, minimo]) => {
    const valor = contraste(cores[frente], cores[fundo])
    return valor >= minimo ? [] : [`${nome(frente)} sobre ${nome(fundo)}: ${razao(valor)}:1 (mínimo ${razao(minimo)}:1)`]
  })
}
