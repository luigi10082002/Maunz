import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import axe from 'axe-core'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { Aparencia } from './paginas/Aparencia'
import { SessaoContexto, type Sessao } from './sessao'
import { aplicarTema } from './tema/aplicarTema'
import { lerArquivoDoTema } from './tema/arquivoDoTema'
import { avisosDeContraste } from './tema/contraste'

const resposta = (dados: object = {}) => ({ tema: { versao_formato: 1 }, nome: 'Papelaria de teste', logotipo: null, versao: 7, ...dados })
const enviados: { metodo: string; caminho: string; corpo?: FormData }[] = []
let respostas: Response[] = []

const json = (corpo: object, status = 200) => new Response(JSON.stringify(corpo), { status })

beforeEach(() => {
  enviados.length = 0
  respostas = []
  vi.stubGlobal('fetch', async (url: string, opcoes: RequestInit) => {
    enviados.push({ metodo: opcoes.method!, caminho: new URL(url).pathname + new URL(url).search, corpo: opcoes.body as FormData })
    return respostas.shift() ?? json(resposta())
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
  aplicarTema(null)
  localStorage.clear()
  vi.unstubAllGlobals()
})

async function abrir() {
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: ['papeleiro'] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <main>
        <Aparencia />
      </main>
    </SessaoContexto.Provider>,
  )
  await screen.findByRole('button', { name: 'Salvar' })
}

const importar = (conteudo: string) =>
  fireEvent.change(screen.getByLabelText('Importar tema (tema.json)'), { target: { files: [new File([conteudo], 'tema.json')] } })

const inventado = { nome: 'Inventado', cores: { marca_forte: '#2e7d5b' }, fontes: { titulo: { familia: 'Nunito', arquivo: 'x.woff2' } }, forma: { sombra: 'none', raio_botao: '4px' } }

describe('tela Aparência', () => {
  it('importa, mostra a prévia e só salva no botão, aplicando o tema', async () => {
    await abrir()
    importar(JSON.stringify(inventado))
    await screen.findByText(/Tema importado/)
    expect(screen.getByText(/ficaram de fora: nome, fontes.titulo.arquivo, forma.sombra/)).toBeTruthy()
    expect(screen.getByRole('region', { name: 'Prévia' }).style.getPropertyValue('--cor-marca-forte')).toBe('#2e7d5b')
    expect(document.documentElement.style.getPropertyValue('--cor-marca-forte')).toBe('')

    const tema = { versao_formato: 1, cores: { marca_forte: '#2e7d5b' }, fontes: { titulo: { familia: 'Nunito' } }, forma: { raio_botao: '4px' } }
    respostas = [json(resposta({ tema, versao: 8 }))]
    fireEvent.click(screen.getByRole('button', { name: 'Salvar' }))
    await screen.findByText('Aparência salva.')
    const put = enviados.find((e) => e.metodo === 'PUT')!
    expect(JSON.parse(put.corpo!.get('tema') as string)).toEqual(tema)
    expect(put.corpo!.get('versao')).toBe('7')
    expect(document.documentElement.style.getPropertyValue('--cor-marca-forte')).toBe('#2e7d5b')
    expect(JSON.parse(localStorage.getItem('maunz:tema')!)).toEqual(tema)
  })

  it('422 lista o campo e nada muda; 409 busca a versão e mantém o importado', async () => {
    await abrir()
    importar(JSON.stringify(inventado))
    await screen.findByText(/Tema importado/)
    respostas = [json({ title: 'Há campos inválidos.', errors: { 'tema.cores.x': ['Chave desconhecida.'] } }, 422)]
    fireEvent.click(screen.getByRole('button', { name: 'Salvar' }))
    await screen.findByText('tema.cores.x: Chave desconhecida.')

    respostas = [json({ title: 'Mudou.' }, 409), json(resposta({ versao: 9 }))]
    fireEvent.click(screen.getByRole('button', { name: 'Salvar' }))
    await screen.findByText(/Confira e salve de novo/)
    fireEvent.click(screen.getByRole('button', { name: 'Salvar' }))
    await screen.findByText('Aparência salva.')
    const ultimo = enviados.at(-1)!.corpo!
    expect(ultimo.get('versao')).toBe('9')
    expect(ultimo.get('tema')).toContain('#2e7d5b')
  })

  it('restaurar pede confirmação', async () => {
    await abrir()
    fireEvent.click(screen.getByRole('button', { name: 'Restaurar o neutro' }))
    expect(enviados.some((e) => e.metodo === 'DELETE')).toBe(false)
    fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Restaurar' }))
    await waitFor(() => expect(enviados.at(-1)).toMatchObject({ metodo: 'DELETE', caminho: '/api/v1/tema?versao=7' }))
  })

  it('arquivo ilegível é avisado; sem violação no axe', async () => {
    await abrir()
    importar('nada')
    await screen.findByText(/Não deu para ler/)
    const { violations } = await axe.run(document.body, { rules: { 'color-contrast': { enabled: false } } })
    expect(violations.map((v) => `${v.id}: ${v.nodes[0]?.html}`)).toEqual([])
  })
})

describe('tema importado', () => {
  it('chave desconhecida segue para o servidor recusar', () => {
    expect(lerArquivoDoTema('{"css":"x"}').tema).toEqual({ versao_formato: 1, css: 'x' })
  })

  it('avisa contraste de texto abaixo de 4,5:1 e de borda abaixo de 3:1', () => {
    expect(avisosDeContraste({})).toEqual([])
    const avisos = avisosDeContraste({ cores: { tinta: '#999999', borda: '#dddddd' } })
    expect(avisos.some((a) => a.startsWith('tinta sobre papel') && a.includes('4,5:1'))).toBe(true)
    expect(avisos.some((a) => a.startsWith('borda sobre superficie') && a.includes('3:1'))).toBe(true)
  })
})
