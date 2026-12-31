import type { ErroDaApi } from '../api/cliente'
import { Carregando, Falha } from './Estados'

/** Estado de carregando ou de erro, com "Tentar de novo". */
export function Espera({ erro, repetir }: { erro?: ErroDaApi; repetir: () => void }) {
  return erro ? <Falha mensagem={erro.message} repetir={repetir} /> : <Carregando />
}
