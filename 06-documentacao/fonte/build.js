const fs = require('fs'); const { d, COR, W } = require('./lib'); const corpo = require('./conteudo'); const s = require('./schema'); const [versao, data] = require('./historico').at(-1);
const { Document, Packer, Paragraph, TextRun, TableOfContents, Header, Footer, PageNumber, AlignmentType, LevelFormat, BorderStyle, TabStopType } = d;
const t = (text, size, o = {}, pr = {}) => new Paragraph({ ...pr, children: [new TextRun({ text, size, ...o })] });
const num = (reference, format, text, left, size = 22) => ({ reference, levels: [{ level: 0, format, text, alignment: AlignmentType.LEFT, style: { run: { size }, paragraph: { indent: { left, hanging: Math.min(left, 300) } } } }] });
const head = (size, before, after, color = COR.t) => ({ run: { font: 'Calibri', size, bold: true, color }, paragraph: { spacing: { before, after }, keepNext: true, keepLines: true } });
const page = { size: { width: 11906, height: 16838 }, margin: { top: 1300, bottom: 1200, left: 1253, right: 1253 } };
const doc = new Document({ title: 'Maunz: documento de desenvolvimento', description: 'Especificação do sistema Maunz', creator: 'Maunz', features: { updateFields: false },
  styles: { default: { document: { run: { font: 'Calibri', size: 22, color: COR.tinta, language: { value: 'pt-BR' } } }, heading1: head(34, 0, 220), heading2: head(26, 300, 110), heading3: head(23, 260, 100, COR.tinta) },
    // Sumário compacto, para caber em duas páginas sem sobrar uma página em branco.
    paragraphStyles: ['TOC1', 'TOC2'].map((id) => ({ id, name: `toc ${id.at(-1)}`, basedOn: 'Normal', next: 'Normal', paragraph: { spacing: { before: 0, after: 40 } } })) },
  numbering: { config: [num('pontos', LevelFormat.BULLET, '•', 500), num('passos', LevelFormat.DECIMAL, '%1.', 500), num('pontosTabela', LevelFormat.BULLET, '•', 260, 19), num('passosTabela', LevelFormat.DECIMAL, '%1.', 300, 19)] },
  sections: [
    { properties: { page }, children: [t('Maunz', 84, { bold: true, color: COR.t }, { spacing: { before: 3600, after: 120 } }), t('Documento de desenvolvimento', 40, { color: COR.tinta }, { spacing: { after: 200 } }), t('Sistema web para personalizar, visualizar em 3D e pedir produtos de papelaria', 26, { color: COR.suave }, { spacing: { after: 500 }, border: { bottom: { style: BorderStyle.SINGLE, size: 12, color: COR.t, space: 18 } } }), t(`Versão ${versao}`, 22, {}, { spacing: { after: 60 } }), t(data, 22, {}, {})] },
    { properties: { page, titlePage: false }, headers: { default: new Header({ children: [t('Maunz: documento de desenvolvimento', 18, { color: COR.suave })] }) },
      footers: { default: new Footer({ children: [new Paragraph({ alignment: AlignmentType.RIGHT, children: [new TextRun({ size: 18, color: COR.suave, children: ['Página ', PageNumber.CURRENT, ' de ', PageNumber.TOTAL_PAGES] })] })] }) },
      children: [t('Sumário', 34, { bold: true, color: COR.t }, { spacing: { after: 200 } }), new TableOfContents('Sumário', { hyperlink: true, headingStyleRange: '1-2' }), ...corpo] }] });
Packer.toBuffer(doc).then((b) => { fs.writeFileSync('saida/bruto.docx', b); fs.writeFileSync('saida/esquema.sql', s.ddl()); console.log('ok', b.length); });
