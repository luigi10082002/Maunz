import { expect, test } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// CA230: muda o telefone e os termos, confirma a versão nova, desliga o Pix e devolve tudo ao que era.
test('termos_confirma_nova_versao', async ({ page }) => {
  await entrar(page, 'papeleiro.dev', '/configuracoes')
  const { corpo: antes } = await api(page, 'GET', '/api/v1/papelaria')
  const { corpo: formasAntes } = await api(page, 'GET', '/api/v1/formas-pagamento')
  const pix = formasAntes.find((f: { forma: string }) => f.forma === 'pix')
  try {
    // Banco novo vem sem nome nem texto, que são obrigatórios.
    await page.getByLabel(/^Nome/).fill(antes.nome || 'Papelaria de teste')
    await page.getByLabel(/^Texto de confirmação/).fill(antes.textoConfirmacao || 'Confira o pedido antes de enviar.')
    await page.getByLabel(/^Telefone/).fill('11 0000-0000')
    await page.getByLabel(/^Regras de cancelamento/).fill(`Regras de teste <b>sem HTML</b> ${Date.now()}`)
    await page.getByRole('button', { name: 'Salvar', exact: true }).click()
    const dialogo = page.getByRole('dialog')
    await expect(dialogo).toContainText(`para a ${antes.versaoTermos + 1}`)
    await dialogo.getByRole('button', { name: 'Salvar a versão nova' }).click()
    await expect(page.getByText(`agora estão na versão ${antes.versaoTermos + 1}`)).toBeVisible()

    await page.getByLabel(/^Sinal/).fill('150')
    await page.getByRole('button', { name: 'Salvar', exact: true }).click()
    await expect(page.getByLabel(/^Sinal/)).toHaveAttribute('aria-invalid', 'true')

    await page.getByRole('group', { name: pix.nome }).getByLabel('Aceitar esta forma').setChecked(!pix.ativo)
    await page.getByRole('button', { name: `Salvar ${pix.nome}` }).click()
    await expect(page.getByText(`${pix.nome}: salvo.`)).toBeVisible()
    expect(await semRolagemLateral(page)).toBe(true)
  } finally {
    const { corpo: agora } = await api(page, 'GET', '/api/v1/papelaria')
    await api(page, 'PATCH', '/api/v1/papelaria', { ...antes, nome: antes.nome || agora.nome, textoConfirmacao: antes.textoConfirmacao || agora.textoConfirmacao, versao: agora.versao })
    const { corpo: formas } = await api(page, 'GET', '/api/v1/formas-pagamento')
    const atual = formas.find((f: { forma: string }) => f.forma === 'pix')
    await api(page, 'PATCH', '/api/v1/formas-pagamento/pix', { ativo: pix.ativo, maximoParcelas: pix.maximoParcelas, versao: atual.versao })
  }
})
