// Arquivos que o cliente envia e fontes dos textos.
import pacifico from '@fontsource/pacifico/files/pacifico-latin-400-normal.woff2';
import playfair from '@fontsource/playfair-display/files/playfair-display-latin-600-normal.woff2';
import baloo from '@fontsource/baloo-2/files/baloo-2-latin-600-normal.woff2';
import montserrat from '@fontsource/montserrat/files/montserrat-latin-600-normal.woff2';
import bebas from '@fontsource/bebas-neue/files/bebas-neue-latin-400-normal.woff2';
import dancing from '@fontsource/dancing-script/files/dancing-script-latin-600-normal.woff2';
import vibes from '@fontsource/great-vibes/files/great-vibes-latin-400-normal.woff2';
import caveat from '@fontsource/caveat/files/caveat-latin-600-normal.woff2';
import elite from '@fontsource/special-elite/files/special-elite-latin-400-normal.woff2';
import { familia } from './textos.js';

const arquivos = {
  manuscrita: pacifico, classica: playfair, divertida: baloo, moderna: montserrat, titulo: bebas,
  delicada: dancing, convite: vibes, caderno: caveat, maquina: elite,
};

// Cada fonte tem um arquivo só. Negrito e itálico são simulados pelo navegador.
export const carregarFontes = () => Promise.all(Object.entries(arquivos).map(async ([id, url]) => {
  document.fonts.add(await new FontFace(familia(id), `url(${url})`).load());
}));

const LADO_MAXIMO_PREVIA = 1600;

export async function abrirFoto(arquivo) {
  const original = await createImageBitmap(arquivo);
  const { width: w, height: h } = original;
  // A prévia usa uma cópia menor; a qualidade é medida pelo tamanho original.
  const r = Math.min(1, LADO_MAXIMO_PREVIA / Math.max(w, h));
  const fonte = document.createElement('canvas');
  fonte.width = Math.max(1, Math.round(w * r)); fonte.height = Math.max(1, Math.round(h * r));
  fonte.getContext('2d').drawImage(original, 0, 0, fonte.width, fonte.height);
  original.close();
  return { fonte, w, h };
}
