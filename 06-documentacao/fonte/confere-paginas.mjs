// Lista as páginas com menos de 10 linhas de texto no PDF gerado (vazamentos de página).
// Uso: node confere-paginas.mjs [saida/final.pdf]
// Páginas curtas normais: capa, sumário, figuras de página inteira, fins de capítulo e o fim do apêndice SQL.
import fs from 'fs';
import path from 'path';
import { fileURLToPath } from 'url';
const aqui = path.dirname(fileURLToPath(import.meta.url));
const mupdf = await import(path.join(aqui, 'node_modules/mupdf/dist/mupdf.js'));
const pdf = process.argv[2] ?? path.join(aqui, 'saida/final.pdf');
const d = mupdf.Document.openDocument(fs.readFileSync(pdf), 'application/pdf');
const n = d.countPages();
console.log('páginas', n);
for (let i = 0; i < n; i++) {
  const linhas = d.loadPage(i).toStructuredText().asText().split('\n').filter(x => x.trim());
  if (linhas.length < 10) console.log('pág', i + 1, 'linhas', linhas.length, '·', linhas.filter(l => !/^Página|^Maunz: documento/.test(l)).slice(0, 2).join(' | ').slice(0, 90));
}
