import type { ComponentProps, ReactNode } from 'react'
import { Link } from 'react-router'

type Props = Omit<ComponentProps<'button'>, 'className'> & { variante?: 'principal' | 'secundario' | 'perigo'; para?: string; children: ReactNode }

/** Botão do tema (um principal por tela); com "para", é um link com a mesma cara. */
export function Botao({ variante = 'principal', para, type = 'button', children, ...resto }: Props) {
  const classe = variante === 'principal' ? undefined : variante
  if (para)
    return (
      <Link to={para} className={classe ? `botao ${classe}` : 'botao'}>
        {children}
      </Link>
    )
  return (
    <button type={type} className={classe} {...resto}>
      {children}
    </button>
  )
}
