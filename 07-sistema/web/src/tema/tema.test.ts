import { afterEach, describe, expect, it } from 'vitest'
import { aplicarTema, restaurarTema } from './aplicarTema'
import tokens from './tokens.css?raw'

const valor = (nome: string) => {
  const achado = new RegExp(`${nome}: (#[0-9a-f]{6});`).exec(tokens)
  if (!achado) throw new Error(`Sem ${nome} em tokens.css`)
  return achado[1]
}

function contraste(a: string, b: string) {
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

describe('CA225: tema neutro', () => {
  const textos = ['tinta', 'tinta-suave', 'marca-forte', 'marca-escura', 'sucesso', 'aviso', 'erro', 'info']
  it.each(textos)('%s se lê sobre os fundos', (cor) => {
    for (const fundo of ['papel', 'creme', 'superficie']) expect(contraste(valor(`--cor-${cor}`), valor(`--cor-${fundo}`))).toBeGreaterThanOrEqual(4.5)
  })

  it('selos de situação têm contraste de texto', () => {
    for (const s of ['rascunho', 'enviado', 'aguardando_sinal', 'sinal_pago', 'em_producao', 'pronto', 'entregue', 'cancelado'])
      expect(contraste(valor(`--situacao-${s}-texto`), valor(`--situacao-${s}-fundo`))).toBeGreaterThanOrEqual(4.5)
  })

  it('borda de campo e foco chegam a 3:1', () => {
    for (const cor of ['borda', 'acento-forte'])
      for (const fundo of ['papel', 'superficie']) expect(contraste(valor(`--cor-${cor}`), valor(`--cor-${fundo}`))).toBeGreaterThanOrEqual(3)
  })
})

describe('aplicarTema', () => {
  const estilo = () => document.documentElement.style
  afterEach(() => aplicarTema(null))

  it('troca as variáveis, guarda e restaura', () => {
    aplicarTema({ cores: { marca_forte: '#123456' }, fontes: { titulo: { familia: 'Nunito' } }, forma: { raio_botao: '4px' } })
    expect(estilo().getPropertyValue('--cor-marca-forte')).toBe('#123456')
    expect(estilo().getPropertyValue('--fonte-titulo')).toBe("'Nunito', system-ui, sans-serif")
    expect(estilo().getPropertyValue('--raio-botao')).toBe('4px')
    estilo().cssText = ''
    restaurarTema()
    expect(estilo().getPropertyValue('--cor-marca-forte')).toBe('#123456')
  })

  it('ignora cor, fonte e medida inválidas e volta ao neutro com null', () => {
    aplicarTema({ cores: { marca: 'url(x)', outra: '#000000' }, fontes: { texto: { familia: 'Arial' } }, forma: { alvo_toque_min: '20px' } })
    expect(estilo().length).toBe(0)
    aplicarTema({ cores: { marca: '#000000' } })
    aplicarTema(null)
    expect(estilo().length).toBe(0)
    expect(localStorage.getItem('maunz:tema')).toBeNull()
  })
})
