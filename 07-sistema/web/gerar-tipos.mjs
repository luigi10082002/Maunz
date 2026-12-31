// Gera src/api/esquema.d.ts a partir do OpenAPI da API no ar, sem as rotas que só existem nos testes (/teste/...).
import { writeFile } from 'node:fs/promises'
import openapiTS, { astToString, COMMENT_HEADER } from 'openapi-typescript'
import { semRotasDeTeste } from './rotasDeTeste.mjs'

const base = process.env.VITE_API_URL ?? 'http://localhost:5080'
const resposta = await fetch(`${base}/openapi/v1.json`)
if (!resposta.ok) throw new Error(`OpenAPI: ${resposta.status}`)
const arvore = await openapiTS(semRotasDeTeste(await resposta.json()))
await writeFile(new URL('./src/api/esquema.d.ts', import.meta.url), COMMENT_HEADER + astToString(arvore))
