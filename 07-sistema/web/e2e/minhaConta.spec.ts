import { execFileSync } from 'node:child_process'
import { expect, test } from '@playwright/test'
import { entrar, semRolagemLateral } from './apoio'

// CA239. A exclusão pendente é apagada do banco: nada aqui anonimiza o cliente de dev.
const limpar = () =>
  execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-c',
    `DELETE FROM pedido_titular WHERE cliente_id IN (SELECT id FROM cliente WHERE email = 'cliente.dev@maunz.local')`], { cwd: '..' })

test.beforeEach(limpar)
test.afterEach(limpar)

test('copia_baixa', async ({ page }) => {
  await entrar(page, 'cliente.dev', '/minha-conta')
  await page.goto('/minha-conta')
  const conta = await page.getByRole('link', { name: 'página da sua conta' }).boundingBox()
  expect(conta!.height).toBeGreaterThanOrEqual(44)
  await page.getByRole('button', { name: 'Pedir cópia' }).click()
  const [download] = await Promise.all([page.waitForEvent('download'), page.getByRole('button', { name: 'Baixar ZIP' }).click()])
  expect(download.suggestedFilename()).toBe('meus-dados.zip')
  expect(await semRolagemLateral(page)).toBe(true)
})

test('exclusao_pendente', async ({ page }) => {
  await entrar(page, 'cliente.dev', '/minha-conta')
  await page.goto('/minha-conta')
  await page.getByRole('button', { name: 'Pedir exclusão' }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Pedir a exclusão' }).click()
  await expect(page.getByText(/Esperando a papelaria confirmar/)).toBeVisible()
  await page.reload()
  await expect(page.getByText(/Esperando a papelaria confirmar/)).toBeVisible()
  await expect(page.getByRole('button', { name: 'Pedir exclusão' })).toHaveCount(0)
  expect(await semRolagemLateral(page)).toBe(true)
})
