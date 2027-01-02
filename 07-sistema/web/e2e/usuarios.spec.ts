import { execFileSync } from 'node:child_process'
import { expect, test } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// CA250. Prefixo só destes testes: a limpeza apaga os pedidos de dados e os cadastros que sobrarem.
const PREFIXO = 'E2E Titular '

function limpar() {
  const clientes = `SELECT cliente_id FROM pedido_titular t JOIN cliente c ON c.id = t.cliente_id WHERE c.nome LIKE '${PREFIXO}%'`
  execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-c',
    `DELETE FROM pedido_titular WHERE cliente_id IN (${clientes}); DELETE FROM cliente WHERE nome LIKE '${PREFIXO}%';`], { cwd: '..' })
}

test.beforeEach(() => limpar())
test.afterEach(() => limpar())

test('usuarios_so_admin', async ({ page }) => {
  await entrar(page, 'admin.dev')
  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Usuários' }).click()
  await expect(page.getByRole('table', { name: 'Usuários' })).toContainText('admin.dev@maunz.local')
  await expect(page.getByRole('link', { name: 'abrir o Keycloak' })).toBeVisible()
  expect(await semRolagemLateral(page)).toBe(true)
})

test('usuarios_so_admin: o papeleiro não vê nem chama', async ({ page }) => {
  await entrar(page, 'papeleiro.dev')
  await expect(page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Usuários' })).toHaveCount(0)
  expect((await api(page, 'GET', '/api/v1/usuarios')).status).toBe(403)
  await page.goto('/auditoria')
  await expect(page.getByRole('alert')).toContainText('Você não tem acesso')
})

test('auditoria_filtra', async ({ page }) => {
  await entrar(page, 'admin.dev')
  const criado = await api(page, 'POST', '/api/v1/clientes', { nome: `${PREFIXO}Auditoria`, telefone: '11 98888-0000' })
  expect(criado.status).toBe(201)
  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Auditoria' }).click()
  await page.getByLabel('Entidade').selectOption('cliente')
  await page.getByLabel('Ação').selectOption('criou')
  await page.getByLabel('Usuário').selectOption({ label: 'Admin Dev' })
  const tabela = page.getByRole('table', { name: 'Auditoria' })
  await expect(tabela).toContainText(criado.corpo.id)
  expect(await semRolagemLateral(page)).toBe(true)
  await page.getByLabel('Até').fill('2000-01-01')
  await expect(page.getByText('Nenhum registro com este filtro.')).toBeVisible()
})

test('anonimizar_exige_confirmacao', async ({ page }) => {
  await entrar(page, 'papeleiro.dev')
  const nome = `${PREFIXO}${Date.now()}`
  const criado = await api(page, 'POST', '/api/v1/clientes', { nome, telefone: '11 98888-0000' })
  expect(criado.status).toBe(201)
  await page.goto(`/clientes/${criado.corpo.id}`)

  const [download] = await Promise.all([page.waitForEvent('download'), page.getByRole('button', { name: 'Baixar cópia dos dados' }).click()])
  expect(download.suggestedFilename()).toBe('dados-do-cliente.zip')

  await page.getByRole('button', { name: 'Anonimizar', exact: true }).click()
  const dialogo = page.getByRole('dialog')
  await expect(dialogo).toContainText('Perde-se:')
  await expect(dialogo).toContainText('Fica:')
  const confirmar = dialogo.getByRole('button', { name: 'Anonimizar de vez' })
  await expect(confirmar).toBeDisabled()
  await dialogo.getByLabel(/Digite o nome/).fill(PREFIXO)
  await expect(confirmar).toBeDisabled()
  await dialogo.getByLabel(/Digite o nome/).fill(nome)
  expect(await semRolagemLateral(page)).toBe(true)
  await confirmar.click()
  await expect(dialogo.getByRole('status')).toContainText('não tinha conta')
  // O cadastro anonimizado perde o nome: apaga por aqui, porque o prefixo não o acha mais.
  const id = criado.corpo.id
  await dialogo.getByRole('button', { name: 'Fechar' }).click()
  await expect(page).toHaveURL(/\/clientes$/)
  execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-c',
    `DELETE FROM pedido_titular WHERE cliente_id = '${id}'; DELETE FROM cliente WHERE id = '${id}';`], { cwd: '..' })
})
