import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { rotas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

const json = (corpo: unknown, status = 200) => new Response(JSON.stringify(corpo), { status })

const vendas = {
  de: '2027-01-01', ate: '2027-01-31', agrupar: 'dia', pedidos: 3, pecas: 5, total: 1354.5, custo: 100, margem: 1254.5,
  linhas: [
    { periodo: '2027-01-05', modeloId: null, modelo: null, pedidos: 2, pecas: 4, total: 1234.5, custo: 90, margem: 1144.5 },
    { periodo: '2027-01-06', modeloId: null, modelo: null, pedidos: 1, pecas: 1, total: 120, custo: 10, margem: 110 },
  ],
}
const csv = '﻿Período;Pedidos;Peças;Total;Custo;Margem\r\n05/01/2027;2;4;1234,50;90,00;1144,50\r\n06/01/2027;1;1;120,00;10,00;110,00\r\n'

const chamadas: string[] = []
let responder: (url: string) => Response

function abrir(caminho: string, papel = 'financeiro') {
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: [papel] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: [caminho] })} />
    </SessaoContexto.Provider>,
  )
}
const campo = (rotulo: string) => screen.getByLabelText(rotulo) as HTMLInputElement
const preencher = (rotulo: string, valor: string) => fireEvent.change(campo(rotulo), { target: { value: valor } })

beforeEach(() => {
  chamadas.length = 0
  responder = (url) => (url.includes('formato=csv') ? new Response(csv) : json(vendas))
  vi.stubGlobal('fetch', async (url: string) => {
    chamadas.push(url)
    return responder(url)
  })
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} }))
})
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

describe('CA249', () => {
  it('periodo_invalido', async () => {
    abrir('/relatorios?de=2027-01-01&ate=2027-01-31')
    await screen.findByRole('table', { name: 'Vendas' })
    const antes = chamadas.length
    for (const [de, ate, aviso] of [
      ['2027-02-01', '2027-01-31', 'O fim é antes do começo.'],
      ['2026-01-01', '2027-01-02', 'O período passa de 366 dias.'],
      ['', '2027-01-02', 'Informe a data.'],
    ]) {
      // Uma data de cada vez pode passar por um período válido; só o final importa.
      preencher('De', de)
      preencher('Até', ate)
      expect(screen.getByRole('alert').textContent).toBe(aviso)
      expect(campo(de ? 'Até' : 'De').getAttribute('aria-invalid')).toBe('true')
      expect(screen.queryByRole('table')).toBeNull()
      expect(screen.queryByRole('button', { name: 'Baixar CSV' })).toBeNull()
    }
    expect(chamadas.slice(antes).filter((u) => /de=2027-02-01&ate=2027-01-31|de=2026-01-01&ate=2027-01-02|de=&/.test(u))).toEqual([])
  })

  it('periodo_invalido: o 422 do servidor também marca o campo', async () => {
    responder = () => json({ title: 'Dados inválidos.', errors: { ate: ['O período passa de 366 dias.'] } }, 422)
    abrir('/relatorios?de=2027-01-01&ate=2027-01-31')
    await screen.findByRole('alert')
    expect(campo('Até').getAttribute('aria-invalid')).toBe('true')
    expect(screen.getByRole('alert').textContent).toBe('O período passa de 366 dias.')
  })

  it('periodo_invalido: sem endereço, vale o mês atual', async () => {
    abrir('/relatorios')
    await screen.findByRole('table', { name: 'Vendas' })
    const mes = new Date().toLocaleDateString('en-CA').slice(0, 7)
    expect(campo('De').value).toBe(`${mes}-01`)
    expect(campo('Até').value.slice(0, 7)).toBe(mes)
    expect(screen.queryByRole('navigation', { name: 'Relatório' })).toBeNull()
  })

  it('csv_confere_com_tela', async () => {
    let arquivo: Blob | undefined
    let nome = ''
    URL.createObjectURL = (b: Blob | MediaSource) => {
      arquivo = b as Blob
      return 'blob:csv'
    }
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      nome = this.download
    })
    abrir('/relatorios?de=2027-01-01&ate=2027-01-31')
    const tabela = await screen.findByRole('table', { name: 'Vendas' })
    fireEvent.click(screen.getByRole('button', { name: 'Baixar CSV' }))
    await waitFor(() => expect(arquivo).toBeDefined())
    expect(chamadas.at(-1)).toContain('/api/v1/relatorios/vendas?de=2027-01-01&ate=2027-01-31&formato=csv')
    expect(nome).toBe('vendas_2027-01-01_2027-01-31.csv')
    const doCsv = (await arquivo!.text()).trim().split('\r\n').slice(1).map((l) => l.split(';'))
    const daTela = within(tabela).getAllByRole('row').slice(1)
      .map((tr) => within(tr).getAllByRole('cell').map((c) => c.textContent!.replace(/R\$\s/, '').replace('.', '')))
    expect(daTela).toEqual(doCsv)
  })

  it.each([
    ['papeleiro', ['Vendas', 'Pedidos', 'Consumo'], 'Vendas'],
    ['financeiro', null, 'Vendas'],
    ['estoque', null, 'Consumo'],
  ])('cada papel vê os seus relatórios: %s', (papel, abas, primeiro) => {
    responder = () => json({ ...vendas, linhas: [] })
    abrir('/relatorios?relatorio=inexistente', papel)
    const nav = screen.queryByRole('navigation', { name: 'Relatório' })
    expect(nav && within(nav).getAllByRole('link').map((l) => l.textContent)).toEqual(abas)
    expect(screen.getByRole('heading', { level: 2, name: primeiro })).toBeTruthy()
  })
})
