// Regras dos textos na tela (RN137 a RN139); o servidor confere de novo ao salvar.
import { describe, expect, test } from 'vitest'
import { areaSegura, avisoDeLeitura, DIRECOES, giroPelaAlca, tamanhoPelaAlca, blocos, corDaLetra, daApi, errosDosTextos, girada, mover, normalizarGiro, novoTexto, paraApi, type Area, type Medir, type Texto } from './personalizador/textos'

const frente: Area = { face: 'frente', x: 12, y: 6, largura: 127, altura: 203, posicaoLivre: true, corLivre: false, maximo: 3, limite: 60, tamanhoMin: 4, tamanhoMax: 60, fontes: [{ id: 'f1', nome: 'Moderna', url: '/fontes/capa/m.woff2' }] }
/** Cada letra com metade da altura, como medida de mentira. */
const medir: Medir = (_, trecho) => [...trecho].length * 50
const texto = (novo: Partial<Texto> = {}): Texto => ({ ...novoTexto(frente, 'a'), ...novo })
const segura = areaSegura(frente, 145, false)

describe('textos', () => {
  test('elastico_tira_21_mm_do_lado_oposto_ao_wireo', () => {
    expect(areaSegura(frente, 145, true)).toMatchObject({ x0: 12, x1: 124 })
    expect(areaSegura({ ...frente, face: 'verso', x: 6 }, 145, true)).toMatchObject({ x0: 21, x1: 133 })
    expect(segura).toMatchObject({ x0: 12, x1: 139 })
  })

  test('caixa_posicao_automatica_e_desvio', () => {
    const [a, b] = blocos([texto(), texto({ id: 'b' })], frente, segura, medir)
    // 5 letras x 0,5 + 0,9 de folga = 3,4 letras de 12 mm; 1,2 + 0,3 de altura.
    expect([a.w, a.h]).toEqual([expect.closeTo(40.8), expect.closeTo(18)])
    expect([a.x, a.y]).toEqual([75.5, 100])
    expect(Math.abs(b.y - a.y)).toBeGreaterThanOrEqual(a.h)
  })

  test('grade_encosta_e_texto_grande_encolhe', () => {
    const [canto] = blocos([texto({ posicao: { tipo: 'grade', coluna: 0, linha: 0 } })], frente, segura, medir)
    expect(canto.x - canto.w / 2).toBeCloseTo(12)
    expect(canto.y - canto.h / 2).toBeCloseTo(6)
    const [grande] = blocos([texto({ tamanho: 60, conteudo: 'um nome bem comprido' })], frente, segura, medir)
    expect(grande.reduzido).toBe(true)
    expect(grande.w).toBeLessThanOrEqual(127)
  })

  // CA03: arraste, botões e teclado passam por aqui.
  test('mover_para_no_limite_da_area_segura', () => {
    const [b] = blocos([texto({ giro: 90 })], frente, segura, medir)
    const p = mover(b, segura, 500, -500)
    const [cw, ch] = girada(b.w, b.h, 90)
    expect(p).toEqual({ tipo: 'livre', x: expect.closeTo(139 - cw / 2, 1), y: expect.closeTo(6 + ch / 2, 1) })
  })

  test('giro_fica_entre_menos_180_e_180', () => {
    expect([185, -185, 360].map(normalizarGiro)).toEqual([-175, 175, 0])
  })

  // CA89: o que vai volta igual, e a posição automática vai resolvida para a ficha.
  test('vai_e_volta_da_api', () => {
    const textos = [texto({ letra: '#24508f', negrito: true, opacidade: 0.8, espaco: 0.1 }), texto({ id: 'b', posicao: { tipo: 'grade', coluna: 2, linha: 1 } }), texto({ id: 'c', conteudo: '  ' })]
    const { itens, ids } = paraApi({ textos, areas: [frente], larguraCapa: 145, elastico: false }, medir)
    expect(ids).toEqual(['a', 'b'])
    expect(itens[0].posicao).toMatchObject({ tipo: 'auto', xMm: 75.5, yMm: 100 })
    expect(itens[0].caixa).toEqual({ larguraMm: expect.any(Number), alturaMm: 18 })
    expect(daApi(itens)).toEqual(textos.slice(0, 2))
  })

  test('erros_so_do_item', () => {
    const erros = { 'itens[1].personalizacao.itens[1].cores.letra': ['Cor.'], 'itens[1].personalizacao.itens[0]': ['Limite.'], 'itens[0].personalizacao.itens[0].fonte': ['Outro item.'], 'itens[1].quantidade': ['x'] }
    expect(errosDosTextos(erros, ['a', 'b'], 1)).toEqual([{ id: 'b', campo: 'cores.letra', mensagem: 'Cor.' }, { id: 'a', campo: '', mensagem: 'Limite.' }])
  })

  // RF36.
  test('alcas_redimensionam_e_giram', () => {
    expect(tamanhoPelaAlca(12, 40, 60, 4, 60)).toBe(18)
    expect(tamanhoPelaAlca(12, 40, 1, 4, 60)).toBe(4)
    expect(tamanhoPelaAlca(12, 40, 900, 4, 60)).toBe(60)
    expect(giroPelaAlca(0, 0, Math.PI / 6)).toBe(30)
    expect(giroPelaAlca(0, 0, (43 * Math.PI) / 180)).toBe(45)
    expect(giroPelaAlca(170, 0, Math.PI / 9)).toBe(-170)
  })

  // RF16.
  test('aviso_de_leitura', () => {
    const capa = { cor: '#1f5560', clara: '#fffdf8', viva: '#1f5560', estampa: 'lisa' }
    expect(avisoDeLeitura(texto(), capa)).toBe('')
    expect(avisoDeLeitura(texto({ opacidade: 0.4 }), capa)).toContain('transparente')
    expect(avisoDeLeitura(texto({ letra: '#1d1d20', fundo: '#1d1d20' }), capa)).toContain('no fundo')
    expect(avisoDeLeitura(texto({ letra: '#24508f' }), capa)).toContain('na capa')
    expect(avisoDeLeitura(texto(), { ...capa, estampa: 'poa' })).toContain('estampa')
    expect(avisoDeLeitura(texto({ letra: '#24508f', efeito: 'contorno' }), capa)).toBe('')
  })

  // RF15 e RF38.
  test('direcao_predefinida', () => {
    expect(DIRECOES.map((d) => d.giro)).toEqual([0, -90, 90, -12])
    for (const { giro } of DIRECOES) {
      const { itens } = paraApi({ textos: [texto({ giro })], areas: [frente], larguraCapa: 145, elastico: false }, medir)
      expect(itens[0].giro).toBe(giro)
    }
  })

  test('cor_automatica', () => {
    expect(corDaLetra(texto(), '#1f5560')).toBe('#fffdf8')
    expect(corDaLetra(texto({ fundo: '#fffdf8' }), '#1f5560')).toBe('#1f5560')
    expect(corDaLetra(texto({ fundo: '#1d1d20' }), '#1f5560')).toBe('#fffdf8')
  })
})
