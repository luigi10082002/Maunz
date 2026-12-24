import type { Modelo } from '../../api/cliente'
import { AvisoDeConflito } from '../../componentes/Avisos'
import { useSessao } from '../../sessao'
import { buscarModelo, type PropsDaSecao } from './comum'

type Props = Pick<PropsDaSecao, 'modelo' | 'atualizar' | 'recarregar'> & { aoResolver: () => void; falhou: (mensagem: string) => void }

export function ConflitoDoModelo({ modelo, atualizar, recarregar, aoResolver, falhou }: Props) {
  const { token } = useSessao()
  async function manter() {
    let atual: Modelo
    try {
      atual = await buscarModelo(await token(), modelo.id)
    } catch {
      return falhou('Não conseguimos buscar a versão nova. Tente de novo.')
    }
    atualizar(atual)
    aoResolver()
  }
  return <AvisoDeConflito o="este modelo" aoRecarregar={recarregar} aoManter={() => void manter()} />
}
