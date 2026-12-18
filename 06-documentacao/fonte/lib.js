const fs = require('fs');
const d = require('docx');
const { Paragraph, TextRun, Table, TableRow, TableCell, WidthType, ShadingType, AlignmentType, HeadingLevel, ImageRun, BorderStyle, LevelFormat, VerticalAlign, PageBreak } = d;
const COR = { t: '1F5560', tinta: '1C2B30', suave: '566A70', linha: 'C3CFD1', claro: 'E6EFEF' };
const W = 9400;
let lista = 0;
// **negrito** e `código`
function runs(t, o = {}) {
  return String(t).split(/(\*\*[^*]+\*\*|`[^`]+`)/).filter(Boolean).map((p) => p.startsWith('**') ? new TextRun({ ...o, text: p.slice(2, -2), bold: true })
    : p.startsWith('`') ? new TextRun({ ...o, text: p.slice(1, -1), font: 'Consolas', size: (o.size || 22) - 2 }) : new TextRun({ ...o, text: p }));
}
const h1 = (t) => new Paragraph({ heading: HeadingLevel.HEADING_1, pageBreakBefore: true, children: [new TextRun(t)] });
// novaPagina: começa o título em outra página, para uma tabela que cresce não empurrar a seguinte.
const h2 = (t, novaPagina = false) => new Paragraph({ heading: HeadingLevel.HEADING_2, pageBreakBefore: novaPagina, children: [new TextRun(t)] });
const h3 = (t) => new Paragraph({ heading: HeadingLevel.HEADING_3, children: [new TextRun(t)] });
const p = (t, o = {}) => new Paragraph({ spacing: { after: 130, line: 276 }, ...o, children: runs(t) });
const ul = (...l) => l.map((t, i) => new Paragraph({ numbering: { reference: 'pontos', level: 0 }, spacing: { after: i === l.length - 1 ? 140 : 60, line: 264 }, children: runs(t) }));
const ol = (...l) => { const instance = ++lista; return l.map((t, i) => new Paragraph({ numbering: { reference: 'passos', level: 0, instance }, spacing: { after: i === l.length - 1 ? 140 : 60, line: 264 }, children: runs(t) })); };
const b = { style: BorderStyle.SINGLE, size: 4, color: COR.linha };
const borders = { top: b, bottom: b, left: b, right: b };
const SIT = { Definido: 'DDEFE3', Proposto: 'F7EAD0', 'Em aberto': 'F3E2E2' };
function celula(c, w, o = {}) {
  const itens = Array.isArray(c) ? c : [c];
  const fill = o.head ? COR.t : o.rotulo ? COR.claro : SIT[c];
  return new TableCell({ width: { size: w, type: WidthType.DXA }, borders, verticalAlign: o.head ? VerticalAlign.CENTER : VerticalAlign.TOP,
    margins: { top: 60, bottom: 60, left: 100, right: 100 }, ...(fill ? { shading: { type: ShadingType.CLEAR, color: 'auto', fill } } : {}),
    children: itens.map((i) => (i instanceof Paragraph ? i : new Paragraph({ spacing: { after: 0, line: 252 }, keepNext: !!o.head || !!o.junto, children: runs(i, { size: 19, ...(o.head ? { bold: true, color: 'FFFFFF' } : o.rotulo ? { bold: true } : {}) }) }))) });
}
function tabela(larg, cab, linhas, o = {}) {
  const soma = larg.reduce((a, x) => a + x, 0); if (soma !== W) throw new Error(`larguras somam ${soma}: ${cab}`);
  for (const l of linhas) if (l.length !== larg.length) throw new Error('colunas: ' + l[0]);
  return [new Table({ width: { size: W, type: WidthType.DXA }, columnWidths: larg, rows: [
    ...(cab ? [new TableRow({ tableHeader: true, cantSplit: true, children: cab.map((c, i) => celula(c, larg[i], { head: true })) })] : []),
    ...linhas.map((l, n) => new TableRow({ cantSplit: true, children: l.map((c, i) => celula(c, larg[i], { rotulo: o.rotulo && i === 0, junto: n < linhas.length - 1 && (o.junto || linhas.length <= 9) })) }))] }),
  // Respiro curto depois da tabela, para não empurrar uma linha vazia para outra página.
  new Paragraph({ spacing: { after: 0, line: 220, lineRule: 'exact' }, children: [] })];
}
let nf = 0;
function imagem(arq, cm, legenda) {
  const buf = fs.readFileSync(arq); const w = buf.readUInt32BE(16), h = buf.readUInt32BE(20); const px = cm * 37.795;
  return new ImageRun({ type: 'png', data: buf, transformation: { width: Math.round(px), height: Math.round(px * h / w) }, altText: { title: legenda, description: legenda, name: arq } });
}
// arq pode ser uma lista, para pôr imagens lado a lado.
function figura(arq, cm, legenda) {
  const l = [arq].flat();
  return [new Paragraph({ alignment: AlignmentType.CENTER, keepNext: true, spacing: { before: 120, after: 60 }, children: l.flatMap((a, i) => [...(i ? [new TextRun('  ')] : []), imagem(a, cm, legenda)]) }),
    new Paragraph({ alignment: AlignmentType.CENTER, spacing: { after: 200 }, children: [new TextRun({ text: `Figura ${++nf}. ${legenda}`, size: 19, color: COR.suave })] })];
}
const codigo = (t, size = 16) => t.trimEnd().split('\n').map((l) => new Paragraph({ spacing: { after: 0, line: 240 }, shading: { type: ShadingType.CLEAR, color: 'auto', fill: 'F4F7F7' }, children: [new TextRun({ text: l || ' ', font: 'Consolas', size })] })).concat(new Paragraph({ spacing: { after: 120 }, children: [] }));
const passos = (l) => { const instance = ++lista; return l.map((t) => new Paragraph({ numbering: { reference: 'passosTabela', level: 0, instance }, spacing: { after: 20, line: 252 }, children: runs(t, { size: 19 }) })); };
const pontos = (l) => l.map((t) => new Paragraph({ numbering: { reference: 'pontosTabela', level: 0 }, spacing: { after: 20, line: 252 }, children: runs(t, { size: 19 }) }));
const uc = (cod, nome, o) => [h3(`${cod}. ${nome}`), ...tabela([1700, 7700], null, [['Ator', o.ator], ['Antes', o.antes], ['Passos', passos(o.passos)], ...(o.var ? [['Variações', pontos(o.var)]] : []), ['Resultado', o.fim], ['Regras', o.regras]], { rotulo: true, junto: true })];
module.exports = { d, COR, W, runs, h1, h2, h3, p, ul, ol, tabela, figura, codigo, uc };
