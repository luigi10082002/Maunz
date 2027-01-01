import { expect, test } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// CA228: importa um tema inventado, salva, confere na tela de entrada e volta ao neutro.
test('tema_aplicado_na_entrada', async ({ page, browser }) => {
  await entrar(page, 'papeleiro.dev', '/aparencia')
  const tema = { cores: { marca_forte: '#2e5d3b', marca_escura: '#1e3d27' }, forma: { raio_botao: '4px' } }
  try {
    await page.getByLabel('Importar tema (tema.json)').setInputFiles({ name: 'tema.json', mimeType: 'application/json', buffer: Buffer.from(JSON.stringify(tema)) })
    await page.getByLabel(/^Logotipo/).setInputFiles('public/icone-192.png')
    await page.getByRole('button', { name: 'Salvar' }).click()
    await expect(page.getByText('Aparência salva.')).toBeVisible()
    expect(await semRolagemLateral(page)).toBe(true)

    const visitante = await browser.newContext()
    const entrada = await visitante.newPage()
    await entrada.goto('/')
    // A entrada agora tem o principal em "Ver os modelos" (o "Entrar" virou secundário, S12 P5).
    await expect(entrada.getByRole('link', { name: 'Ver os modelos' })).toHaveCSS('background-color', 'rgb(46, 93, 59)')
    await expect.poll(() => entrada.locator('img.logotipo').evaluate((i: HTMLImageElement) => i.naturalWidth)).toBeGreaterThan(0)
    await visitante.close()
  } finally {
    const { corpo } = await api(page, 'GET', '/api/v1/tema')
    await api(page, 'DELETE', `/api/v1/tema?versao=${corpo.versao}`)
  }
})
