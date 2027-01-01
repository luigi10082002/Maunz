// Números como a pessoa digita no Brasil: vírgula nas casas decimais, ponto só separando milhares.

/** Nulo quando vazio; indefinido quando não dá para ler. */
export function lerNumero(texto: string, casas: number): number | null | undefined {
  const t = texto.trim()
  if (t === '') return null
  const forma = new RegExp(`^-?(\\d+|[1-9]\\d{0,2}(\\.\\d{3})+)${casas > 0 ? `(,\\d{1,${casas}})?` : ''}$`)
  return forma.test(t) ? Number(t.replace(/\./g, '').replace(',', '.')) : undefined
}

/** O que dizer quando não dá para ler; o ponto no lugar da vírgula é o engano mais comum. */
export function avisoDeNumero(texto: string, exemplo: string, dinheiro = false): string {
  if (!/^\s*-?\d+\.\d+\s*$/.test(texto)) return `Use um número como ${exemplo}.`
  return `O ponto não separa os decimais. Use vírgula${dinheiro ? ' para os centavos' : ''}, como ${exemplo}.`
}

export const paraCampo = (valor: number | string | null | undefined, minimo = 0) =>
  valor == null ? '' : Number(valor).toLocaleString('pt-BR', { useGrouping: false, minimumFractionDigits: minimo, maximumFractionDigits: 4 })

export const emReais = (valor: number | string) => Number(valor).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL', maximumFractionDigits: 4 })

/** Quantidade de estoque, que vai até 3 casas. */
export const quantidade = (valor: number | string) => Number(valor).toLocaleString('pt-BR', { maximumFractionDigits: 3 })

/** A data sem hora ("2027-01-20"), sem passar pelo fuso do aparelho. */
export const dia = (data: string) => data.split('-').reverse().join('/')

/** A data do aparelho, só para o calendário; quem decide o que é futuro é o servidor. */
export const hoje = () => new Date().toLocaleDateString('en-CA')

// O banco guarda milímetros com 2 casas, ou seja, centímetros com até 3.
export function cmParaMm(texto: string): number | null | undefined {
  const cm = lerNumero(texto, 3)
  return cm == null ? cm : Math.round(cm * 1000) / 100
}

export const mmParaCm = (mm: number | string | null | undefined) => (mm == null ? '' : paraCampo(Math.round(Number(mm) * 100) / 1000))
