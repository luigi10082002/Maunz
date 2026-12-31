import { ClientSideRowModelModule, ModuleRegistry, themeQuartz, type ColDef } from 'ag-grid-community'
import { AgGridReact } from 'ag-grid-react'
import { Link } from 'react-router'
import type { Coluna } from './ListaCadastro'

ModuleRegistry.registerModules([ClientSideRowModelModule])

const tema = themeQuartz.withParams({
  accentColor: 'var(--cor-marca-forte)',
  backgroundColor: 'var(--cor-superficie)',
  foregroundColor: 'var(--cor-tinta)',
  borderColor: 'var(--cor-linha)',
  headerBackgroundColor: 'var(--cor-creme)',
  wrapperBorderRadius: 'var(--raio-campo)',
  fontFamily: 'inherit',
  rowHeight: 48,
  headerHeight: 44,
})

type Props<T extends { id: string }> = { itens: T[]; colunas: Coluna<T>[]; rotaBase: string }

/** Grade do computador (AG Grid), carregada só quando a tela é larga. A primeira coluna é um link, para o teclado funcionar. */
export default function Grade<T extends { id: string }>({ itens, colunas, rotaBase }: Props<T>) {
  const definicoes: ColDef<T>[] = colunas.map((c, i) => ({
    headerName: c.titulo,
    valueGetter: (p) => (p.data ? c.valor(p.data) : ''),
    flex: i === 0 ? 2 : 1,
    minWidth: 120,
    sortable: false,
    suppressMovable: true,
    cellRenderer:
      i === 0
        ? (p: { data?: T; value: string }) => (p.data ? <Link to={`${rotaBase}/${p.data.id}`}>{p.value}</Link> : null)
        : c.classe && ((p: { data?: T; value: string }) => <span className={p.data && c.classe?.(p.data)}>{p.value}</span>),
  }))
  return (
    <div className="grade">
      <AgGridReact<T> theme={tema} rowData={itens} columnDefs={definicoes} domLayout="autoHeight" getRowId={(p) => p.data.id} suppressCellFocus={false} />
    </div>
  )
}
