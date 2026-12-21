import { expect, test, type Page } from '@playwright/test'

const PREFIXO = 'E2E '
const CAPTURAS = process.env.CAPTURAS

async function entrar(page: Page, usuario: string, caminho = '/') {
  await page.goto(caminho)
  await page.getByRole('button', { name: 'Entrar' }).click()
  await page.locator('#username').fill(usuario)
  await page.locator('#password').fill('dev123')
  await page.locator('#kc-login').click()
  await expect(page.getByRole('banner')).toBeVisible()
}

/** Chama a API com o token da sessão, para preparar e limpar dados. */
async function api(page: Page, metodo: string, caminho: string, corpo?: unknown) {
  return page.evaluate(
    async ([m, c, b]) => {
      const chave = Object.keys(sessionStorage).find((k) => k.startsWith('oidc.user:'))!
      const token = JSON.parse(sessionStorage.getItem(chave)!).access_token
      const r = await fetch(`http://localhost:5080${c}`, { method: m, headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' }, body: b ? JSON.stringify(b) : undefined })
      return { status: r.status, corpo: r.status === 204 ? null : await r.json() }
    },
    [metodo, caminho, corpo] as const,
  )
}

async function limpar(page: Page) {
  for (const recurso of ['clientes', 'fornecedores']) {
    const { corpo } = await api(page, 'GET', `/api/v1/${recurso}?q=${encodeURIComponent(PREFIXO)}&tamanho=100`)
    for (const item of corpo.itens) await api(page, 'DELETE', `/api/v1/${recurso}/${item.id}`)
  }
}

const semRolagemLateral = (page: Page) => page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)

test.describe('papeleiro', () => {
  test.afterEach(async ({ page }) => limpar(page))

  test('CA78: cadastra cliente e vê na lista, sem rolagem lateral', async ({ page }, info) => {
    await entrar(page, 'papeleiro.dev', '/clientes')
    await expect(page.getByRole('heading', { name: 'Clientes' })).toBeVisible()
    // cartões no celular, grade no computador
    const celular = info.project.name === 'celular'
    await page.getByRole('link', { name: 'Cadastrar cliente' }).first().click()
    await page.getByLabel('Nome').fill(`${PREFIXO}Cliente ${info.project.name}`)
    await page.getByLabel('Telefone').fill('11999990000')
    await page.getByRole('button', { name: 'Salvar' }).click()
    await expect(page.getByRole('status').filter({ hasText: 'Cliente cadastrado.' })).toBeVisible()
    await page.getByLabel('Buscar cliente').fill(PREFIXO)
    await expect(page.getByRole('link', { name: `${PREFIXO}Cliente ${info.project.name}` })).toBeVisible()
    await expect(page.locator(celular ? '.cartoes' : '.ag-root')).toBeVisible()
    expect(await semRolagemLateral(page)).toBe(true)
  })

  test('CA79: erro 422 aparece junto ao campo e leva o foco', async ({ page }) => {
    await entrar(page, 'papeleiro.dev', '/clientes/novo')
    await page.getByLabel('Nome').fill(`${PREFIXO}Sem contato`)
    await page.getByRole('button', { name: 'Salvar' }).click()
    const telefone = page.getByLabel('Telefone')
    await expect(telefone).toBeFocused()
    await expect(telefone).toHaveAttribute('aria-invalid', 'true')
    const descricao = await telefone.getAttribute('aria-describedby')
    await expect(page.locator(`#${descricao!.split(' ').pop()}`)).toContainText('Informe o telefone ou o e-mail')
  })

  test('CA80: versão antiga avisa e oferece recarregar, sem perder o digitado', async ({ page }) => {
    await entrar(page, 'papeleiro.dev')
    const criado = await api(page, 'POST', '/api/v1/clientes', { nome: `${PREFIXO}Conflito`, telefone: '11988887777' })
    await page.goto(`/clientes/${criado.corpo.id}`)
    await page.getByLabel('Nome').fill(`${PREFIXO}Conflito meu`)
    await api(page, 'PATCH', `/api/v1/clientes/${criado.corpo.id}`, { nome: `${PREFIXO}Conflito deles`, telefone: '11988887777', versao: 1 })
    await page.getByRole('button', { name: 'Salvar' }).click()
    await expect(page.getByRole('alert').filter({ hasText: 'Alguém alterou' })).toBeVisible()
    await expect(page.getByLabel('Nome')).toHaveValue(`${PREFIXO}Conflito meu`)
    await page.getByRole('button', { name: 'Manter o que digitei' }).click()
    await page.getByRole('button', { name: 'Salvar' }).click()
    await expect(page.getByRole('status').filter({ hasText: 'Cliente salvo.' })).toBeVisible()
  })

  test('e-mail repetido de cliente aparece junto ao campo', async ({ page }) => {
    await entrar(page, 'papeleiro.dev')
    await api(page, 'POST', '/api/v1/clientes', { nome: `${PREFIXO}Dono do e-mail`, email: 'e2e.repetido@exemplo.com' })
    await page.goto('/clientes/novo')
    await page.getByLabel('Nome').fill(`${PREFIXO}Outro`)
    await page.getByLabel('E-mail').fill('E2E.Repetido@exemplo.com')
    await page.getByRole('button', { name: 'Salvar' }).click()
    await expect(page.getByLabel('E-mail')).toBeFocused()
    await expect(page.getByLabel('E-mail')).toHaveAttribute('aria-describedby', /erro/)
  })

  test('prazo que não é número inteiro avisa junto ao campo, sem chamar a API', async ({ page }) => {
    await entrar(page, 'papeleiro.dev', '/fornecedores/novo')
    let envios = 0
    page.on('request', (r) => { if (r.method() === 'POST' && r.url().includes('/fornecedores')) envios++ })
    await page.getByLabel('Nome').fill(`${PREFIXO}Prazo`)
    const prazo = page.getByLabel('Prazo de entrega')
    for (const valor of ['2,5', 'dois', '-3', '99999999999']) {
      await prazo.fill(valor)
      await page.getByRole('button', { name: 'Salvar' }).click()
      await expect(prazo).toHaveAttribute('aria-invalid', 'true')
      await expect(page.getByText('Use um número inteiro de dias')).toBeVisible()
      await expect(prazo).toHaveValue(valor)
    }
    expect(envios).toBe(0)
  })

  test('dois cliques seguidos em Salvar criam um cadastro só', async ({ page }) => {
    await entrar(page, 'papeleiro.dev', '/fornecedores/novo')
    let envios = 0
    page.on('request', (r) => { if (r.method() === 'POST' && r.url().includes('/fornecedores')) envios++ })
    await page.getByLabel('Nome').fill(`${PREFIXO}Clique duplo`)
    await page.getByRole('button', { name: 'Salvar' }).evaluate((b: HTMLButtonElement) => { b.click(); b.click() })
    await expect(page.getByRole('status').filter({ hasText: 'Fornecedor cadastrado.' })).toBeVisible()
    expect(envios).toBe(1)
  })

  test('página que não existe oferece voltar à primeira', async ({ page }) => {
    await entrar(page, 'papeleiro.dev', '/fornecedores')
    await api(page, 'POST', '/api/v1/fornecedores', { nome: `${PREFIXO}Página` })
    await page.goto('/fornecedores?pagina=999')
    await expect(page.getByText('Esta página não existe.')).toBeVisible()
    await page.getByRole('button', { name: 'Ir para a primeira página' }).click()
    await expect(page.getByText(/Página 1 de/)).toBeVisible()
  })

  test('servidor fora do ar na abertura não derruba o login', async ({ page }) => {
    await entrar(page, 'papeleiro.dev', '/fornecedores')
    await page.route('**/api/v1/eu', (r) => r.abort())
    await page.reload()
    const tentar = page.getByRole('button', { name: 'Tentar de novo' })
    await expect(tentar).toBeVisible()
    await page.unroute('**/api/v1/eu')
    await tentar.click()
    await expect(page.getByRole('heading', { name: 'Fornecedores' })).toBeVisible()
  })

  test('fornecedor: lista, formulário, aviso de saída e exclusão com confirmação', async ({ page }, info) => {
    await entrar(page, 'papeleiro.dev', '/fornecedores')
    await expect(page.getByRole('heading', { name: 'Fornecedores' })).toBeVisible()
    await page.getByLabel('Buscar fornecedor').fill(PREFIXO)
    await expect(page.getByText(/Nada encontrado|Nenhum fornecedor/)).toBeVisible()
    await page.getByRole('link', { name: 'Cadastrar fornecedor' }).first().click()
    await page.getByLabel('Nome').fill(`${PREFIXO}Papelaria Forn`)
    await page.getByLabel('Pessoa de contato').fill('Dona Rita')
    await page.getByLabel('Prazo de entrega').fill('5')
    await page.getByLabel('Condição de pagamento').fill('30 dias')
    if (CAPTURAS) await page.screenshot({ path: `${CAPTURAS}/fornecedor-form-${info.project.name}.png`, fullPage: true })
    // sair com alterações pede confirmação
    await page.getByRole('link', { name: 'Cancelar' }).click()
    const saida = page.getByRole('dialog', { name: 'Sair sem salvar?' })
    await expect(saida).toBeVisible()
    await page.keyboard.press('Escape')
    await expect(saida).toBeHidden()
    await expect(page.getByLabel('Nome')).toHaveValue(`${PREFIXO}Papelaria Forn`)
    await page.getByRole('button', { name: 'Salvar' }).click()
    await expect(page.getByRole('status').filter({ hasText: 'Fornecedor cadastrado.' })).toBeVisible()
    await page.getByLabel('Buscar fornecedor').fill(PREFIXO)
    const link = page.getByRole('link', { name: `${PREFIXO}Papelaria Forn` })
    await expect(link).toBeVisible()
    if (CAPTURAS) await page.screenshot({ path: `${CAPTURAS}/fornecedor-lista-${info.project.name}.png`, fullPage: true })
    await link.click()
    const excluir = page.getByRole('button', { name: 'Excluir' })
    await excluir.click()
    const dialogo = page.getByRole('dialog', { name: 'Excluir este fornecedor?' })
    await expect(dialogo).toContainText('continua aparecendo nos insumos')
    await page.keyboard.press('Escape')
    await expect(dialogo).toBeHidden()
    await expect(excluir).toBeFocused()
    await excluir.click()
    await dialogo.getByRole('button', { name: 'Excluir' }).click()
    await expect(page.getByRole('status').filter({ hasText: 'Fornecedor excluído.' })).toBeVisible()
  })
})

test('CA81: papel cliente não vê o menu e a URL direta não chama a API', async ({ page }) => {
  const chamadas: string[] = []
  await entrar(page, 'cliente.dev')
  page.on('request', (r) => r.url().includes(':5080/api/v1/clientes') && chamadas.push(r.url()))
  await expect(page.getByRole('navigation', { name: 'Principal' })).toHaveCount(0)
  await page.goto('/clientes')
  await expect(page.getByRole('alert')).toContainText('Você não tem acesso')
  expect(chamadas).toEqual([])
})

test('CA82: papel estoque vê só fornecedores', async ({ page }) => {
  await entrar(page, 'estoque.dev')
  const menu = page.getByRole('navigation', { name: 'Principal' })
  await expect(menu.getByRole('link')).toHaveText(['Fornecedores'])
  await menu.getByRole('link', { name: 'Fornecedores' }).click()
  await expect(page.getByRole('heading', { name: 'Fornecedores' })).toBeVisible()
  await page.goto('/clientes')
  await expect(page.getByRole('alert')).toContainText('Você não tem acesso')
})
