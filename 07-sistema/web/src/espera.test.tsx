import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { rotas } from './rotas'
import { SessaoContexto, type Sessao } from './sessao'

const buscar = vi.fn<typeof fetch>()

beforeEach(() => {
  buscar.mockReset()
  vi.stubGlobal('fetch', buscar)
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} }))
})
afterEach(() => {
  cleanup()
  vi.useRealTimers()
  vi.unstubAllGlobals()
})

async function salvarCliente(status: number, retryAfter: string) {
  buscar.mockImplementation(async () => new Response('{"title":"x"}', { status, headers: { 'Retry-After': retryAfter } }))
  const sessao: Sessao = { eu: { nome: 'Pessoa de teste', email: 'teste@exemplo.test', papeis: ['papeleiro'] } as Sessao['eu'], token: async () => 'token-de-teste' }
  render(
    <SessaoContexto.Provider value={sessao}>
      <RouterProvider router={createMemoryRouter(rotas, { initialEntries: ['/clientes/novo'] })} />
    </SessaoContexto.Provider>,
  )
  fireEvent.change(screen.getByLabelText(/^Nome/), { target: { value: 'Ana de teste' } })
  fireEvent.change(screen.getByLabelText(/^Telefone/), { target: { value: '11999990000' } })
  fireEvent.click(screen.getByRole('button', { name: 'Salvar' }))
  return screen.findByRole('alert')
}

describe('CA226', () => {
  it.each([
    [429, '30', 'Muitas tentativas seguidas. Espere 30 segundos e tente de novo.'],
    [429, '600', 'Muitas tentativas seguidas. Espere 10 minutos e tente de novo.'],
    [503, '5', 'O sistema está ocupado. Espere 5 segundos e tente de novo.'],
  ])('espera_429_mostrada: %i com Retry-After %s', async (status, retryAfter, mensagem) => {
    expect((await salvarCliente(status, retryAfter)).textContent).toBe(mensagem)
  })

  it('digitado_preservado: mantém os campos, libera o botão e não repete sozinha', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    await salvarCliente(429, '1')
    await vi.advanceTimersByTimeAsync(60_000)
    expect(buscar).toHaveBeenCalledTimes(1)
    expect(screen.getByLabelText<HTMLInputElement>(/^Nome/).value).toBe('Ana de teste')
    expect(screen.getByLabelText<HTMLInputElement>(/^Telefone/).value).toBe('11999990000')
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Salvar' }).disabled).toBe(false)
  })
})
