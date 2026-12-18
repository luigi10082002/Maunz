import { modelo, escolhaInicial, medidas, FACES } from './modelo.js';
import { miniatura } from './estampas.js';
import { criarCena } from './caderno.js';
import { comporCapa, telaCapa, desenharFundo, zoomMinimo } from './arte.js';
import { textoEm, imagens } from './textos.js';
import { criarEditor } from './editor2d.js';
import { carregarFontes, abrirFoto } from './personalizacao.js';

const $ = (s) => document.querySelector(s);
const escolha = structuredClone(escolhaInicial);
const achar = (grupo, id) => modelo.opcoes[grupo].find((o) => o.id === id);
// Lista do painel: em cada face, os botões de adicionar e um botão para cada item.
// Os de adicionar vêm antes, para não saírem do lugar quando a lista cresce.
const listas = {}, botoes = new Map();
for (const [face, nome] of Object.entries(FACES)) {
  const titulo = Object.assign(document.createElement('p'), { className: 'sub', textContent: nome });
  const grupo = Object.assign(document.createElement('div'), { className: 'acoes' });
  for (const tipo of ['texto']) { // imagens só como fundo, na etapa Capa
    const b = Object.assign(document.createElement('button'), { type: 'button', className: 'botao', textContent: `Adicionar ${tipo}` });
    Object.assign(b.dataset, { novo: tipo, para: face });
    b.setAttribute('aria-label', `Adicionar ${tipo}: ${nome.toLowerCase()}`);
    b.addEventListener('click', () => { if (modo !== '2d') trocarModo('2d'); editor2d.adicionar(tipo, face); });
    grupo.append(b);
  }
  listas[face] = Object.assign(document.createElement('div'), { className: 'itens' });
  $('#textos').append(titulo, grupo, listas[face]);
}
const br = (n, casas = 0) => n.toLocaleString('pt-BR', { maximumFractionDigits: casas });

let cena = null;
try {
  cena = criarCena($('#cena'), {
    aoTocarCapa: (x, y) => { const b = textoEm(escolha, x, y); if (b) editar(b.id); },
    haAlgoEm: (x, y) => textoEm(escolha, x, y),
  });
} catch (erro) {
  console.error(erro);
  $('#motivo').textContent = `Detalhe técnico: ${erro.message}`;
  $('#sem3d').hidden = false;
}

function criarOpcoes(grupo, desenhar, aoEscolher) {
  const alvo = $(`#${grupo}`);
  for (const item of modelo.opcoes[grupo]) {
    const id = typeof item === 'object' ? item.id : item;
    const rotulo = document.createElement('label');
    const entrada = document.createElement('input');
    Object.assign(entrada, { type: 'radio', name: grupo, value: id, checked: escolha[grupo] === id });
    entrada.addEventListener('change', () => {
      if (aoEscolher) aoEscolher(item);
      else { escolha[grupo] = id; atualizar(grupo); }
    });
    rotulo.append(entrada, ...desenhar(item));
    alvo.append(rotulo);
  }
}
const texto = (t) => Object.assign(document.createElement('span'), { textContent: t });
const bolinha = (hex) => {
  const i = document.createElement('i');
  if (hex) i.style.background = hex; else i.className = 'vazia';
  return i;
};

const miniaturas = [];
criarOpcoes('estampa', (o) => {
  const canvas = document.createElement('canvas');
  miniaturas.push([canvas, o.id]);
  return [canvas, texto(o.nome)];
});
criarOpcoes('cor', (o) => [bolinha(o.base), texto(o.nome)]);
for (const grupo of ['impressao', 'gramatura', 'pauta', 'wireo']) criarOpcoes(grupo, (o) => [texto(o.nome)]);
// Nomes curtos: o título do grupo já diz o que é.
criarOpcoes('acabamento', (o) => [texto({ brilho: 'Brilhante', fosco: 'Fosco' }[o.id])]);
criarOpcoes('glossy', (o) => [texto({ com: 'Com', sem: 'Sem' }[o.id])]);

// Imagem de fundo: uma por face. Cobre a face inteira, no lugar da estampa e da cor.
// Com imagem nas duas faces, estampa e cor não são usadas e ficam sem escolha.
const fundos = {};
let faceDoArquivo = 'frente', fotosDeFundo = 0;
for (const [face, nome] of Object.entries(FACES)) {
  const linha = Object.assign(document.createElement('div'), { className: 'fundo' });
  const tela = Object.assign(document.createElement('canvas'), { width: 88, height: 130 });
  tela.setAttribute('aria-hidden', 'true');
  const titulo = Object.assign(document.createElement('strong'), { textContent: nome });
  const escolher = Object.assign(document.createElement('button'), { type: 'button', className: 'botao' });
  const tirar = Object.assign(document.createElement('button'), { type: 'button', className: 'botao', textContent: 'Tirar' });
  tirar.setAttribute('aria-label', `Tirar a imagem de fundo: ${nome.toLowerCase()}`);
  escolher.addEventListener('click', () => { faceDoArquivo = face; $('#arquivoFundo').click(); });
  tirar.addEventListener('click', () => { escolha.fundos = { ...escolha.fundos, [face]: null }; atualizar('fundo'); escolher.focus(); });
  linha.append(tela, titulo, escolher, tirar);
  // Ajuste: zoom e posição. "Ocupar a capa toda" impede que sobre borda sem imagem.
  const ajuste = Object.assign(document.createElement('details'), { className: 'ajuste' });
  const resumo = Object.assign(document.createElement('summary'), { textContent: 'Ajustar zoom e posição' });
  const cobrir = Object.assign(document.createElement('input'), { type: 'checkbox' });
  const rotuloCobrir = Object.assign(document.createElement('label'), { className: 'cobrir' });
  rotuloCobrir.append(cobrir, ' Ocupar a capa toda');
  const faixa = (texto, min, max) => {
    const entrada = Object.assign(document.createElement('input'), { type: 'range', min, max, step: 0.01 });
    const rotulo = Object.assign(document.createElement('label'), { className: 'faixa' });
    rotulo.append(Object.assign(document.createElement('span'), { textContent: texto }), entrada);
    return [rotulo, entrada];
  };
  const [rZoom, zoom] = faixa('Zoom', 1, 3), [rX, x] = faixa('Para os lados', -1, 1), [rY, y] = faixa('Para cima e para baixo', -1, 1);
  const centralizar = Object.assign(document.createElement('button'), { type: 'button', className: 'botao', textContent: 'Centralizar' });
  ajuste.append(resumo, rotuloCobrir, rZoom, rX, rY, centralizar);
  const mudar = (campos) => { Object.assign(escolha.fundos[face], campos); agendarFundo(); };
  zoom.addEventListener('input', () => mudar({ zoom: Number(zoom.value) }));
  x.addEventListener('input', () => mudar({ x: Number(x.value) }));
  y.addEventListener('input', () => mudar({ y: Number(y.value) }));
  cobrir.addEventListener('change', () => mudar({ cobrir: cobrir.checked, zoom: cobrir.checked ? Math.max(1, escolha.fundos[face].zoom) : escolha.fundos[face].zoom }));
  centralizar.addEventListener('click', () => mudar({ x: 0, y: 0 }));
  $('#fundos').append(linha, ajuste);
  fundos[face] = { tela, escolher, tirar, nome, ajuste, cobrir, zoom, x, y };
}
// Um redesenho por quadro enquanto a pessoa arrasta os controles.
let fundoPendente = false;
function agendarFundo() {
  if (fundoPendente) return;
  fundoPendente = true;
  requestAnimationFrame(() => { fundoPendente = false; atualizar('fundo'); });
}
$('#arquivoFundo').addEventListener('change', async (e) => {
  const [arquivo] = e.target.files, face = faceDoArquivo;
  e.target.value = '';
  if (!arquivo) return;
  try {
    const chave = `fundo-${++fotosDeFundo}`;
    imagens.set(chave, await abrirFoto(arquivo));
    escolha.fundos = { ...escolha.fundos, [face]: { imagem: chave, zoom: 1, x: 0, y: 0, cobrir: true } };
    atualizar('fundo');
    fundos[face].ajuste.open = true; // mostra logo os controles de zoom e posição
    if (modo === '3d') vista(face);
  } catch (erro) {
    console.warn(erro);
    $('#avisoFundo').textContent = 'Não foi possível abrir essa imagem. Tente uma foto em JPG ou PNG.';
    $('#avisoFundo').hidden = false;
  }
});
// Resolução da imagem esticada até cobrir a face: a mesma régua das imagens da capa.
function avisoDoFundo(face) {
  const fundo = escolha.fundos[face], imagem = fundo && imagens.get(fundo.imagem);
  if (!imagem) return '';
  const m = medidas(escolha), dpi = 25.4 * fundo.zoom / Math.max(m.larguraCapa / imagem.w, m.alturaCapa / imagem.h);
  const { dpiMinimo, dpiIdeal } = modelo.areas.imagem;
  if (dpi < dpiMinimo) return `A imagem ${face === 'frente' ? 'da frente' : 'do verso'} vai sair borrada na impressão. Escolha uma maior.`;
  return dpi < dpiIdeal ? `A imagem ${face === 'frente' ? 'da frente' : 'do verso'} pode perder um pouco de nitidez na impressão.` : '';
}
function mostrarFundos() {
  const { frente, verso } = escolha.fundos, ambas = Boolean(frente && verso);
  for (const [face, f] of Object.entries(fundos)) {
    const tem = Boolean(escolha.fundos[face]);
    f.escolher.textContent = tem ? 'Trocar' : 'Escolher imagem';
    f.escolher.setAttribute('aria-label', `${tem ? 'Trocar' : 'Escolher'} a imagem de fundo: ${f.nome.toLowerCase()}`);
    f.tirar.hidden = !tem;
    f.ajuste.hidden = !tem;
    if (tem) {
      const fundo = escolha.fundos[face];
      f.cobrir.checked = fundo.cobrir;
      f.zoom.min = zoomMinimo(escolha, face);
      for (const campo of ['zoom', 'x', 'y']) f[campo].value = fundo[campo];
    }
    desenharFundo(f.tela, escolha, face);
    f.tela.style.filter = escolha.impressao === 'pb' ? 'grayscale(1)' : '';
  }
  for (const grupo of ['estampa', 'cor']) {
    $(`#${grupo}`).closest('fieldset').classList.toggle('dispensado', ambas);
    for (const entrada of document.querySelectorAll(`input[name=${grupo}]`)) {
      entrada.disabled = ambas;
      entrada.checked = !ambas && entrada.value === escolha[grupo];
    }
  }
  const avisos = ['frente', 'verso'].map(avisoDoFundo).filter(Boolean);
  $('#avisoFundo').textContent = avisos.join(' ');
  $('#avisoFundo').hidden = !avisos.length;
  $('#notaFundo').textContent = (ambas ? 'Com imagem na frente e no verso, não precisa escolher estampa nem cor.'
    : frente ? 'A estampa e a cor abaixo ficam só para o verso.'
    : verso ? 'A estampa e a cor abaixo ficam só para a frente.'
    : 'Use uma foto ou arte sua no lugar da estampa. Ela cobre a face inteira, por baixo dos textos.');
}

// Adicionais: caixas de marcar. Um adicional que depende de outro fica indisponível sem ele.
const EXPLICA = {
  elastico: 'Mantém o caderno fechado.', tag: 'Placa dourada espelhada no elástico.', tassel: 'Pingente de franja preso ao wire-o.',
  letra: 'Inicial dourada presa ao tassel.', ponteiras: 'Cantos de metal dourado.', saco: 'Embalagem individual.',
};
const marcas = {};
for (const a of modelo.opcoes.adicionais) {
  const rotulo = document.createElement('label');
  const entrada = Object.assign(document.createElement('input'), { type: 'checkbox', name: 'adicional', value: a.id });
  entrada.addEventListener('change', () => {
    escolha.adicionais = { ...escolha.adicionais, [a.id]: entrada.checked };
    // Tirar um adicional tira também os que dependem dele.
    for (const d of modelo.opcoes.adicionais) if (d.precisa && !escolha.adicionais[d.precisa]) escolha.adicionais[d.id] = false;
    atualizar('adicionais', a.id);
  });
  const caixinha = Object.assign(document.createElement('i'), { className: 'caixinha' });
  const nome = Object.assign(document.createElement('strong'), { textContent: a.nome });
  const precisa = a.precisa ? ` Precisa ${a.precisa === 'elastico' ? 'do elástico' : 'do tassel'}.` : '';
  const explica = Object.assign(document.createElement('small'), { textContent: EXPLICA[a.id] + precisa });
  rotulo.append(entrada, caixinha, nome, explica);
  marcas[a.id] = entrada;
  $('#adicionais').append(rotulo);
}
$('#letra').value = escolha.letra;
$('#letra').addEventListener('input', (e) => {
  escolha.letra = e.target.value.trim().toLocaleUpperCase('pt-BR').slice(0, 1);
  atualizar('adicionais', 'letra');
});

// A capa é editada em 2D. O 3D fica parado e só recebe a arte pronta quando volta a aparecer.
let modo = '3d';
function trocarModo(novo) {
  modo = novo;
  $('.palco').dataset.modo = novo;
  $('#editor2d').hidden = $('#acoes2d').hidden = novo !== '2d';
  $('#cena').hidden = $('#vistas3d').hidden = novo === '2d';
  $('#sem3d').hidden = novo === '2d' || Boolean(cena);
}
function editar(id) {
  // Abre na face que estava à vista.
  if (modo !== '2d' && !id) editor2d.trocarFace(FACES[vistaAtual] ? vistaAtual : 'frente');
  if (modo !== '2d') trocarModo('2d');
  editor2d.abrir(id);
}
function ver3D() {
  if (modo === '3d') return;
  editor2d.fechar();
  trocarModo('3d');
  atualizar();
  vista(editor2d.face());
}
$('#abrir2d').addEventListener('click', () => editar());
$('#editarCapa').addEventListener('click', () => editar());
$('#ver3d').addEventListener('click', () => { ver3D(); $('#abrir2d').focus(); });

let vistaAtual = 'frente';
function vista(nome) {
  vistaAtual = nome;
  for (const b of document.querySelectorAll('[data-vista]')) b.setAttribute('aria-pressed', b.dataset.vista === nome);
  cena?.irPara(nome);
}
for (const b of document.querySelectorAll('[data-vista]')) b.addEventListener('click', () => vista(b.dataset.vista));
$('#caneta').addEventListener('change', (e) => cena?.mostrarCaneta(e.target.checked));

// Onde cada escolha aparece melhor no 3D.
const ONDE = {
  fundo: ['frente', 'verso'], estampa: ['frente', 'verso'], cor: ['frente', 'verso'], impressao: ['frente', 'verso'], acabamento: ['frente', 'verso'], glossy: ['frente', 'verso'],
  pauta: ['aberto'], gramatura: ['lateral'], wireo: ['lateral'],
  elastico: ['frente', 'verso'], tag: ['frente'], tassel: ['lateral', 'frente'], letra: ['frente', 'lateral'], ponteiras: ['frente', 'verso'],
};
function atualizar(grupo, adicional) {
  const cor = achar('cor', escolha.cor);
  if (!grupo || grupo === 'cor') for (const [canvas, id] of miniaturas) miniatura(canvas, id, cor);
  for (const a of modelo.opcoes.adicionais) {
    marcas[a.id].checked = escolha.adicionais[a.id];
    marcas[a.id].disabled = Boolean(a.precisa && !escolha.adicionais[a.precisa]);
  }
  $('#campoLetra').hidden = !escolha.adicionais.letra;
  const semCor = Boolean(escolha.fundos.frente && escolha.fundos.verso);
  $('#nomeCor').textContent = semCor ? 'não precisa' : cor.nome;
  mostrarFundos();
  // Miolo, wire-o e adicionais em volta da capa não aparecem na capa plana.
  const lugar = ONDE[adicional ?? grupo];
  if (lugar && !lugar.some((v) => FACES[v])) ver3D();
  if (modo === '2d') editor2d.desenhar();
  else if (cena) cena.atualizar(escolha, telaCapa, comporCapa(escolha));
  // Leva a câmera até a parte que a pessoa acabou de mudar.
  if (modo === '3d' && lugar && !lugar.includes(vistaAtual) && !(adicional && !escolha.adicionais[adicional])) vista(lugar[0]);
  resumir();
}

function resumir() {
  const cor = achar('cor', escolha.cor);
  const m = medidas(escolha), cmBr = (mm) => br(mm / 10, 1);
  $('#medida').textContent = `${modelo.miolo.folhas} folhas. Grossura do caderno: ${br(m.grossura, 1)} mm.`;
  $('#corte').textContent = `Corte do elástico: cerca de ${cmBr(m.corteElastico)} cm.`;
  $('#corte').hidden = !escolha.adicionais.elastico;
  const adicionais = modelo.opcoes.adicionais.filter((a) => escolha.adicionais[a.id])
    .map((a) => (a.id === 'letra' ? `letra “${escolha.letra}”` : a.nome.toLowerCase())).map((t, i) => (i ? t : t[0].toUpperCase() + t.slice(1)));
  const itensDe = (face) => {
    const daFace = Object.values(escolha.itens).filter((t) => t.face === face);
    const textos = daFace.filter((t) => t.tipo === 'texto' && t.conteudo.trim()).map((t) => `“${emLinha(t)}”`);
    const fotos = daFace.filter((t) => t.tipo === 'imagem').length;
    return [...textos, fotos && (fotos > 1 ? `${fotos} imagens` : '1 imagem')].filter(Boolean).join(', ') || 'Nada';
  };
  const linhas = [
    ['Capa', capaNoResumo(cor)],
    ['Impressão', achar('impressao', escolha.impressao).nome],
    ['Acabamento', `${achar('acabamento', escolha.acabamento).nome}, ${escolha.glossy === 'com' ? 'com' : 'sem'} folha glossy`],
    ['Frente', itensDe('frente')],
    ['Verso', itensDe('verso')],
    ['Miolo', `${modelo.miolo.folhas} folhas de ${achar('gramatura', escolha.gramatura).nome}, ${achar('pauta', escolha.pauta).nome.toLowerCase()}`],
    ['Wire-o', `${achar('wireo', escolha.wireo).nome} branco`],
    ['Adicionais', adicionais.length ? adicionais.join(', ') : 'Nenhum'],
  ];
  $('#resumo').replaceChildren(...linhas.flatMap(([t, d]) => [
    Object.assign(document.createElement('dt'), { textContent: t }), Object.assign(document.createElement('dd'), { textContent: d })]));
  listar();
}
function capaNoResumo(cor) {
  const { frente, verso } = escolha.fundos;
  if (frente && verso) return 'Imagem própria na frente e no verso';
  const base = `${escolha.estampa === 'lisa' ? 'Cor única' : `Estampa ${achar('estampa', escolha.estampa).nome.toLowerCase()}`}, ${cor.nome.toLowerCase()}`;
  return frente ? `Imagem própria na frente; ${base.toLowerCase()} no verso` : verso ? `${base} na frente; imagem própria no verso` : base;
}
const emLinha = (t) => t.conteudo.trim().replace(/\s+/g, ' ');

// Aproveita os botões que já existem: recriar durante um clique faria o clique se perder.
function listar() {
  for (const [id, b] of botoes) if (!escolha.itens[id]) { b.remove(); botoes.delete(id); }
  for (const [id, t] of Object.entries(escolha.itens)) {
    if (botoes.has(id)) continue;
    const b = Object.assign(document.createElement('button'), { type: 'button' });
    b.addEventListener('click', () => editar(id));
    botoes.set(id, b);
    listas[t.face].append(b);
  }
  // A numeração segue a lista, e não as camadas: mudar a camada não troca o nome da imagem.
  const numero = { frente: 0, verso: 0 };
  for (const [id, b] of botoes) {
    const t = escolha.itens[id];
    b.textContent = t.tipo === 'imagem' ? `Imagem ${++numero[t.face]}` : emLinha(t) || 'Texto novo';
    b.setAttribute('aria-label', `Editar ${t.tipo === 'imagem' ? b.textContent : `texto: ${b.textContent}`}`);
  }
}

const editor2d = criarEditor({
  escolha, criarOpcoes,
  aoMudar: () => { escolha.versaoArte++; resumir(); },
});
// Redesenha quando as letras chegam, para medir os textos certo.
carregarFontes().then(() => { escolha.versaoArte++; atualizar(); }, (erro) => console.warn(erro));

// Etapas: o painel mostra uma parte do caderno de cada vez, e a câmera vai até ela.
const ETAPAS = [
  { id: 'capa', nome: 'Capa', vista: 'frente', ajuda: 'Escolha estampa e cor, ou ponha uma imagem sua, e o acabamento. Arraste o caderno para girar.' },
  { id: 'textos', nome: 'Textos', vista: 'frente', ajuda: 'Ponha nomes e frases na frente e no verso. Fotos entram como imagem de fundo, na etapa Capa.' },
  { id: 'miolo', nome: 'Miolo e wire-o', vista: 'aberto', ajuda: 'Escolha o papel, as folhas e o wire-o.' },
  { id: 'extras', nome: 'Adicionais', vista: 'frente', ajuda: 'Tudo aqui é opcional.' },
  { id: 'resumo', nome: 'Resumo', vista: 'frente', ajuda: 'Confira tudo o que você escolheu.' },
];
let etapa = 0;
const abas = [...document.querySelectorAll('[data-etapa]')];
function irEtapa(n, focar = false) {
  etapa = n;
  const atual = ETAPAS[n];
  abas.forEach((b, i) => {
    b.setAttribute('aria-selected', i === n);
    b.tabIndex = i === n ? 0 : -1;
    if (focar && i === n) b.focus();
  });
  for (const p of document.querySelectorAll('[data-painel-etapa]')) p.hidden = p.dataset.painelEtapa !== atual.id;
  $('#ajudaEtapa').textContent = atual.ajuda;
  const proxima = ETAPAS[n + 1];
  $('#seguir').hidden = !proxima;
  if (proxima) $('#seguir').textContent = `Continuar: ${proxima.nome}`;
  if (atual.id !== 'textos') ver3D();
  if (modo === '3d') vista(atual.vista);
  // No celular, volta para o começo da etapa, logo abaixo do caderno.
  if (matchMedia('(max-width:820px)').matches) scrollTo({ top: 0, behavior: 'smooth' });
}
abas.forEach((b, i) => {
  b.id = `aba-${b.dataset.etapa}`;
  b.setAttribute('aria-controls', `etapa-${b.dataset.etapa}`);
  b.addEventListener('click', () => irEtapa(i));
  b.addEventListener('keydown', (e) => {
    const passo = { ArrowRight: 1, ArrowLeft: -1 }[e.key];
    if (passo) { e.preventDefault(); irEtapa((etapa + passo + ETAPAS.length) % ETAPAS.length, true); }
  });
});
for (const p of document.querySelectorAll('[data-painel-etapa]')) {
  p.id = `etapa-${p.dataset.painelEtapa}`;
  p.setAttribute('aria-labelledby', `aba-${p.dataset.painelEtapa}`);
}
$('#seguir').addEventListener('click', () => irEtapa(etapa + 1, true));
irEtapa(0);

$('#fixos').textContent = `capa de ${br(modelo.capa.largura / 10, 1)} × ${br(modelo.capa.altura / 10, 1)} cm em papelão de ${br(modelo.capa.espessura, 1)} mm, ${modelo.miolo.folhas} folhas, wire-o branco.`;
atualizar();
