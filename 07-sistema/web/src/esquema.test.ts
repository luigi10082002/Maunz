import { expect, it } from 'vitest'
import { semRotasDeTeste } from '../rotasDeTeste.mjs'
import esquema from './api/esquema.d.ts?raw'

it('esquema_sem_rotas_de_teste', () => {
  expect(esquema).not.toMatch(/"\/teste\//)
  expect(Object.keys(semRotasDeTeste({ paths: { '/api/v1/eu': {}, '/teste/papeleiro': {} } }).paths)).toEqual(['/api/v1/eu'])
})
