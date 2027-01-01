import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { FotoDeFundo } from './personalizador/FotoDeFundo'
import { qualidade, SEM_FUNDOS, type AreaDaFoto } from './personalizador/fotos'

// Os mesmos números do servidor (QualidadeDaFotoTestes): numa área de 254 mm (10 polegadas), 2000 px são 200 dpi.
const area = { largura: 254, altura: 254 }
const foto = (largura: number, altura = largura) => ({ largura, altura })

describe('CA234', () => {
  it('dpi_bordas_199_9_e_200', () => {
    expect(qualidade(foto(1999), area, 1)).toEqual({ dpi: 199.9, nivel: 'borrada' })
    expect(qualidade(foto(2000), area, 1)).toEqual({ dpi: 200, nivel: 'atencao' })
    expect(qualidade(foto(2000, 1999), area, 1).nivel).toBe('borrada') // vale o lado pior
    expect(qualidade(foto(3000), area, 1)).toEqual({ dpi: 300, nivel: 'boa' })
    // Área quebrada, em que a conta com ponto flutuante poderia cair do outro lado.
    expect(qualidade(foto(1142), { largura: 145.04, altura: 100 }, 1).nivel).toBe('borrada')
    expect(qualidade(foto(1000), { largura: 127, altura: 127 }, 1)).toEqual({ dpi: 200, nivel: 'atencao' })
  })

  it('dpi_com_zoom: ampliar divide', () => {
    expect(qualidade(foto(4000), area, 2)).toEqual({ dpi: 200, nivel: 'atencao' })
    expect(qualidade(foto(3999), area, 2)).toEqual({ dpi: 199.9, nivel: 'borrada' })
    expect(qualidade(foto(2500), area, 1.25).nivel).toBe('atencao')
    expect(qualidade(foto(2500), area, 1.251).nivel).toBe('borrada')
    expect(qualidade(foto(1600), area, 0.8).nivel).toBe('atencao') // sem ocupar a área, reduzir aumenta o dpi
  })
})

describe('CA235', () => {
  const buscar = vi.fn<typeof fetch>()
  const AREAS: AreaDaFoto[] = [{ face: 'frente', x: 0, y: 0, largura: 145, altura: 215 }]
  const envios = () => buscar.mock.calls.filter(([, opcoes]) => opcoes?.method === 'POST')

  beforeEach(() => {
    buscar.mockReset()
    buscar.mockImplementation(async (_, opcoes) =>
      opcoes?.method === 'POST' ? new Response('{}', { status: 429, headers: { 'Retry-After': '45' } }) : Response.json({ diasRetencaoFoto: 90 }),
    )
    vi.stubGlobal('fetch', buscar)
  })
  afterEach(() => {
    cleanup()
    vi.unstubAllGlobals()
  })

  async function escolher() {
    render(<FotoDeFundo areas={AREAS} fundos={SEM_FUNDOS} erros={{}} token={async () => 'token-de-teste'} aoMudar={() => {}} />)
    const arquivo = new File([new Uint8Array([0xff, 0xd8, 0xff])], 'teste.jpg', { type: 'image/jpeg' })
    fireEvent.change(screen.getByLabelText(/^Escolher foto/), { target: { files: [arquivo] } })
    await screen.findByText('A papelaria guarda as fotos por 90 dias depois da entrega e então as apaga.')
  }

  it('aviso_de_prazo: aparece antes do envio', async () => {
    await escolher()
    expect(envios()).toHaveLength(0)
    expect(screen.getByRole('button', { name: 'Enviar foto' })).toBeTruthy()
  })

  it('envio_429: mostra a espera e deixa tentar de novo, sem repetir sozinho', async () => {
    await escolher()
    fireEvent.click(screen.getByRole('button', { name: 'Enviar foto' }))
    expect((await screen.findByRole('alert')).textContent).toBe('Muitas tentativas seguidas. Espere 45 segundos e tente de novo.')
    expect(envios()).toHaveLength(1)
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Enviar foto' }).disabled).toBe(false)
  })
})
