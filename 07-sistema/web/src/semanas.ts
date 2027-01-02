// Agrupar valores por semana, que começa na segunda, como nos relatórios (RN161). Dinheiro se soma em centavos inteiros.

export const centavos = (valor: number | string) => Math.round(Number(valor) * 100)

export const somar = (valores: (number | string)[]) => valores.reduce<number>((total, v) => total + centavos(v), 0)

export const somarDias = (data: string, dias: number) => new Date(Date.parse(`${data}T00:00:00Z`) + dias * 86_400_000).toISOString().slice(0, 10)

/** "2027-01-20" vira o primeiro e o último dia do mês. */
export function mesDe(data: string) {
  const [ano, mes] = data.split('-').map(Number)
  const ultimo = new Date(Date.UTC(ano, mes, 0)).getUTCDate()
  return { de: `${data.slice(0, 7)}-01`, ate: `${data.slice(0, 7)}-${ultimo}` }
}

export type Semana<T> = { de: string; ate: string; itens: T[] }

/** Só as semanas com itens, na ordem deles; as pontas são cortadas no período pedido. */
export function porSemana<T extends { data: string }>(itens: T[], de: string, ate: string): Semana<T>[] {
  const semanas = new Map<string, Semana<T>>()
  for (const item of itens) {
    const segunda = somarDias(item.data, -((new Date(`${item.data}T00:00:00Z`).getUTCDay() + 6) % 7))
    const domingo = somarDias(segunda, 6)
    const semana = semanas.get(segunda) ?? { de: segunda < de ? de : segunda, ate: domingo > ate ? ate : domingo, itens: [] }
    semana.itens.push(item)
    semanas.set(segunda, semana)
  }
  return [...semanas.values()]
}
