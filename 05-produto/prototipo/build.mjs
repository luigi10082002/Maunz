// Gera um único HTML, que abre sem servidor e sem internet.
import { build } from 'esbuild';
import { readFile, writeFile } from 'node:fs/promises';

const r = await build({ entryPoints: ['src/main.js'], bundle: true, minify: true, format: 'esm', write: false, charset: 'utf8', legalComments: 'inline', loader: { '.woff2': 'dataurl' } });
const js = r.outputFiles[0].text.replaceAll('</script', '<\\/script');
const html = await readFile('src/index.html', 'utf8');
await writeFile('caderno-3d.html', html.replace('/*CODIGO*/', () => js));
console.log(`caderno-3d.html: ${Math.round(js.length / 1024)} KB`);
