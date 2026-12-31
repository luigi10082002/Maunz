import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import axe from 'axe-core'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { Configuracoes } from './paginas/Configuracoes'
import { SessaoContexto, type Sessao } from './sessao'

const papelaria = (dados: object = {}) => ({
  nome: 'Papelaria de teste', telefone: null, percentualSinal: 50, diasRetencaoFoto: null, anosRetencaoFinanceiro: 5, diasLembreteSinal: 3,
  versaoTermos: 2, textoConfirmacao: 'Confere?', fuso: 'America/Sao_Paulo', versao: 7, textoTermos: 'Regras antigas', ...dados,
})
const formas = [
  { forma: 'pix', nome: 'Pix', ativo: true, maximoParcelas: 1, versao: 3 },
  { forma: 'cartao_credito', nome: 'Cartão de crédito', ativo: true, maximoParcelas: 3, versao: 4 },
]
const enviados: { metodo: string; caminho: string; corpo?: Record<string, unknown> }[] = []
let respostas: Response[] = []
const json = (corpo: object, status = 200) => new Response(JSON.stringify(corpo), { status })

beforeEach(() => {
  enviados.length = 0
  respostas = []
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    const caminho = new URL(url).pathname
    enviados.push({ metodo: opcoes.method!, caminho, corpo: opcoes.body ? JSON.parse(opcoes.body as string) : undefined })
    if (opcoes.method === 'GET' && respostas.length === 0) return json(caminho.includes('formas') ? formas : papelaria())
    return respostas.shift()!
  })
  HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
    this.open = true
  }
  HTMLDialogElement.prototype.close ??= function (this: HTMLDialogElement) {
    this.open = false
  }
})
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

async function abrir(dados: object = {}) {
  if (Object.keys(dados).length > 0) respostas = [json(papelaria(dados)), json(formas)]
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: ['papeleiro'] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <main>
        <RouterProvider router={createMemoryRouter([{ path: '/', element: <Configuracoes /> }])} />
      </main>
    </SessaoContexto.Provider>,
  )
  await screen.findByLabelText(/^Nome/)
  await screen.findByRole('button', { name: 'Salvar Pix' })
}

const campo = (rotulo: RegExp) => screen.getByLabelText(rotulo) as HTMLInputElement
const digitar = (rotulo: RegExp, valor: string) => fireEvent.change(campo(rotulo), { target: { value: valor } })
const salvar = () => fireEvent.click(screen.getByRole('button', { name: 'Salvar' }))
const patches = () => enviados.filter((e) => e.metodo === 'PATCH')

describe('tela Configurações', () => {
  it('termos_confirma_nova_versao', async () => {
    await abrir()
    digitar(/^Regras de cancelamento/, 'Regras <b>novas</b>')
    salvar()
    const dialogo = await screen.findByRole('dialog')
    expect(dialogo.textContent).toContain('da versão 2 para a 3')
    expect(patches()).toEqual([])

    respostas = [json(papelaria({ textoTermos: 'Regras <b>novas</b>', versaoTermos: 3, versao: 8 }))]
    fireEvent.click(within(dialogo).getByRole('button', { name: 'Salvar a versão nova' }))
    await screen.findByText(/agora estão na versão 3/)
    expect(patches()[0].corpo).toMatchObject({ textoTermos: 'Regras <b>novas</b>', versao: 7, percentualSinal: 50, diasRetencaoFoto: null })
    expect(document.querySelector('b')).toBeNull()

    // Sem mexer no texto, salva direto.
    respostas = [json(papelaria({ textoTermos: 'Regras <b>novas</b>', versaoTermos: 3, versao: 9 }))]
    salvar()
    await screen.findByText('Configurações salvas.')
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('config_409_recarrega: busca a versão nova, avisa e mantém o digitado', async () => {
    await abrir()
    digitar(/^Nome/, 'Nome que digitei')
    respostas = [json({ title: 'Mudou.' }, 409), json(papelaria({ telefone: '1199', versao: 9 }))]
    salvar()
    await screen.findByText(/Alguém alterou isto antes de você/)
    expect(campo(/^Nome/).value).toBe('Nome que digitei')
    expect(campo(/^Telefone/).value).toBe('1199')

    respostas = [json(papelaria({ nome: 'Nome que digitei', versao: 10 }))]
    salvar()
    await screen.findByText('Configurações salvas.')
    expect(patches()[1].corpo).toMatchObject({ nome: 'Nome que digitei', telefone: '1199', versao: 9 })
  })

  it('config_409_termos_alheios_mostrados', async () => {
    await abrir()
    digitar(/^Regras de cancelamento/, 'Meu texto')
    const conflito = async () => {
      respostas = [json({ title: 'Mudou.' }, 409), json(papelaria({ textoTermos: 'Texto <i>alheio</i>', versaoTermos: 3, versao: 9 }))]
      salvar()
      fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Salvar a versão nova' }))
      await screen.findByText(/Outra pessoa mudou os termos/)
    }
    await conflito()
    expect(screen.getByText('Texto <i>alheio</i>').tagName).toBe('BLOCKQUOTE')
    expect(campo(/^Regras de cancelamento/).value).toBe('Meu texto')
    expect((screen.getByRole('button', { name: 'Salvar' }) as HTMLButtonElement).disabled).toBe(true)
    fireEvent.click(screen.getByRole('button', { name: 'Usar o do servidor' }))
    expect(campo(/^Regras de cancelamento/).value).toBe('Texto <i>alheio</i>')
    expect(screen.queryByText(/Outra pessoa mudou os termos/)).toBeNull()
  })

  it('termos_vazios_recusados', async () => {
    await abrir()
    digitar(/^Regras de cancelamento/, '  \n ')
    salvar()
    await screen.findByText('Escreva as regras de cancelamento.')
    expect(campo(/^Regras de cancelamento/).getAttribute('aria-invalid')).toBe('true')
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(patches()).toEqual([])
  })

  it('salva_dados_com_termos_ainda_vazios', async () => {
    await abrir({ textoTermos: '', versaoTermos: 1 })
    expect(screen.getByText(/ainda não foram escritas/)).toBeTruthy()
    digitar(/^Telefone/, '1199')
    respostas = [json(papelaria({ textoTermos: '', versaoTermos: 1, telefone: '1199', versao: 8 }))]
    salvar()
    await screen.findByText('Configurações salvas.')
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(patches()[0].corpo).toMatchObject({ telefone: '1199', textoTermos: '' })
  })

  it('422 marca o campo, número ilegível não é enviado e o digitado fica', async () => {
    await abrir()
    digitar(/^Sinal/, 'meio')
    salvar()
    await screen.findByText(/Use um número como/)
    expect(patches()).toEqual([])

    digitar(/^Sinal/, '150')
    respostas = [json({ title: 'Há campos inválidos.', errors: { percentualSinal: ['O sinal vai de 0 a 100%.'] } }, 422)]
    salvar()
    await screen.findByText('O sinal vai de 0 a 100%.')
    expect(campo(/^Sinal/).getAttribute('aria-invalid')).toBe('true')
    expect(campo(/^Sinal/).value).toBe('150')
  })

  it('forma de pagamento: parcelas só no crédito e 409 mantém a escolha', async () => {
    await abrir()
    expect(screen.getAllByLabelText(/^Máximo de parcelas/)).toHaveLength(1)
    digitar(/^Máximo de parcelas/, '6')
    respostas = [json({ title: 'Mudou.' }, 409), json([formas[0], { ...formas[1], versao: 12 }])]
    fireEvent.click(screen.getByRole('button', { name: 'Salvar Cartão de crédito' }))
    await screen.findByText(/Alguém alterou isto antes de você/)
    expect(campo(/^Máximo de parcelas/).value).toBe('6')

    respostas = [json({ ...formas[1], maximoParcelas: 6, versao: 13 })]
    fireEvent.click(screen.getByRole('button', { name: 'Salvar Cartão de crédito' }))
    await screen.findByText('Cartão de crédito: salvo.')
    await waitFor(() => expect(patches()[1]).toMatchObject({ caminho: '/api/v1/formas-pagamento/cartao_credito', corpo: { ativo: true, maximoParcelas: 6, versao: 12 } }))
  })

  it('sem violação no axe', async () => {
    await abrir()
    const { violations } = await axe.run(document.body, { rules: { 'color-contrast': { enabled: false } } })
    expect(violations.map((v) => `${v.id}: ${v.nodes[0]?.html}`)).toEqual([])
  })
})
