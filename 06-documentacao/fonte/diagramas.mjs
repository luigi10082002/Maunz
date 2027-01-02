import { instance } from '@viz-js/viz';
import { Resvg } from '@resvg/resvg-js';
import { writeFileSync } from 'node:fs';
import s from './schema.js';
const viz = await instance();
const base = 'fontname="Arial" fontsize=13';
const C = { t: '#1f5560', c: '#e6efef', l: '#7d9297', m: '#f7ead0', mb: '#b98a2c' };
const pre = (o = '') => `graph [fontname="Arial" fontsize=14 bgcolor=white pad=0.15 ${o}]; node [${base} color="${C.l}" fontcolor="#1c2b30" style=filled fillcolor=white]; edge [fontname="Arial" fontsize=11 color="${C.l}" fontcolor="#34474c" arrowsize=0.7];`;
function gera(nome, dot, largura = 1900) {
  let svg = viz.renderString(dot, { format: 'svg' });
  svg = svg.replaceAll('font-family="Arial"', 'font-family="Segoe UI"');
  const r = new Resvg(svg, { fitTo: { mode: 'width', value: largura }, background: 'white', font: { fontFiles: ['/mnt/c/Windows/Fonts/segoeui.ttf', '/mnt/c/Windows/Fonts/segoeuib.ttf'], loadSystemFonts: false, defaultFontFamily: 'Segoe UI' } }).render();
  writeFileSync(`saida/dia-${nome}.png`, r.asPng()); console.log(nome, r.width, r.height);
}

const uc = { UC01: 'Criar conta e entrar', UC02: 'Abrir pedido e escolher modelo', UC03: 'Personalizar a peça', UC04: 'Inserir foto ou imagem', UC05: 'Inserir e posicionar texto', UC06: 'Enviar pedido', UC07: 'Avaliar pedido', UC08: 'Registrar recebimento', UC09: 'Solicitar alteração', UC10: 'Responder solicitação', UC11: 'Confirmar condição', UC12: 'Atualizar produção e entrega', UC13: 'Cadastrar modelos e permissões', UC14: 'Gerar ficha e arquivo de impressão', UC15: 'Cancelar pedido', UC16: 'Apagar fotos vencidas', UC17: 'Cadastrar cliente e lançar pedido', UC18: 'Cadastrar insumos e ficha técnica', UC19: 'Pedir cópia ou exclusão dos dados', UC20: 'Comprar insumos', UC21: 'Movimentar e conferir o estoque', UC22: 'Lançar e pagar conta', UC23: 'Conferir o caixa do mês', UC24: 'Acompanhar o painel', UC25: 'Acompanhar o pedido', UC26: 'Consultar usuários e auditoria' };

function salvar(nome, svg, largura) {
  const r = new Resvg(svg, { fitTo: { mode: 'width', value: largura }, background: 'white', font: { fontFiles: ['/mnt/c/Windows/Fonts/segoeui.ttf', '/mnt/c/Windows/Fonts/segoeuib.ttf'], loadSystemFonts: false, defaultFontFamily: 'Segoe UI' } }).render();
  writeFileSync(`saida/dia-${nome}.png`, r.asPng()); console.log(nome, r.width, r.height);
}
const txt = (x, y, t, o = '', f = 20) => `<text x="${x}" y="${y}" text-anchor="middle" font-family="Segoe UI" font-size="${f}" fill="#1c2b30" ${o}>${t}</text>`;
{
  const de = { cliente: ['UC01', 'UC02', 'UC03', 'UC04', 'UC05', 'UC06', 'UC09', 'UC11', 'UC15', 'UC19', 'UC25'], papeleiro: ['UC01', 'UC07', 'UC08', 'UC10', 'UC12', 'UC13', 'UC14', 'UC15', 'UC17', 'UC18', 'UC19', 'UC20', 'UC21', 'UC22', 'UC23', 'UC24'], rotina: ['UC16'], admin: ['UC26'] };
  const ks = Object.keys(uc), y = (k) => 78 + ks.indexOf(k) * 41;
  const ator = (x, yy, t) => `<rect x="${x - 58}" y="${yy - 24}" width="116" height="48" rx="10" fill="${C.m}" stroke="${C.mb}" stroke-width="1.5"/>${txt(x, yy + 7, t, 'font-weight="bold"')}`;
  const linhas = (x, yy, l, lado) => l.map((k) => `<line x1="${x + lado * 58}" y1="${yy}" x2="${500 - lado * 205}" y2="${y(k)}" stroke="${C.l}" stroke-width="1.3"/>`).join('');
  salvar('casos', `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1000 1140"><rect x="275" y="10" width="450" height="1118" rx="12" fill="none" stroke="${C.l}" stroke-width="1.5"/>${txt(500, 36, 'Sistema Maunz', 'font-weight="bold"')}
  ${linhas(80, 330, de.cliente, 1)}${linhas(920, 430, de.papeleiro, -1)}${linhas(920, y('UC16'), de.rotina, -1)}${linhas(920, y('UC26'), de.admin, -1)}
  ${ks.map((k) => `<ellipse cx="500" cy="${y(k)}" rx="205" ry="19" fill="${C.c}" stroke="${C.l}" stroke-width="1.3"/>${txt(500, y(k) + 7, `${k.slice(2)}. ${uc[k]}`)}`).join('')}
  ${ator(80, 330, 'Cliente')}${ator(920, 430, 'Papeleiro')}${ator(920, y('UC16'), 'Rotina')}${ator(920, y('UC26'), 'Admin')}</svg>`, 1700);
}
{
  const cx = { a: [112, 60], b: [442, 60], c: [772, 60], d: [1102, 60], x: [772, 250], e: [1102, 420], f: [772, 420], g: [442, 420] };
  const cor = { n: [C.c, C.l], m: [C.m, C.mb], r: ['#f3e2e2', '#a65c5c'] };
  const cxa = (k, t, c) => `<rect x="${cx[k][0] - 100}" y="${cx[k][1] - 32}" width="200" height="64" rx="13" fill="${cor[c][0]}" stroke="${cor[c][1]}" stroke-width="2"/>${txt(cx[k][0], cx[k][1] + 8, t, '', 22)}`;
  const seta = (d) => `<path d="${d}" fill="none" stroke="${C.l}" stroke-width="2" marker-end="url(#s)"/>`;
  const r = (x, y, t1, t2 = '') => [t1, t2].map((t, i) => t && txt(x, y + i * 21, t, 'stroke="white" stroke-width="6" paint-order="stroke"', 18)).join('');
  salvar('estados', `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1300 465"><defs><marker id="s" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto"><path d="M0 0L10 5L0 10z" fill="${C.l}"/></marker></defs>
  ${seta('M212 47H342')}${r(277, 16, 'cliente', 'envia')}${seta('M342 75H212')}${r(277, 100, 'papeleiro', 'devolve')}
  ${seta('M542 60H672')}${r(607, 27, 'papeleiro', 'aceita')}${seta('M872 60H1002')}${r(937, 27, 'sinal', 'registrado')}
  ${seta('M442 92V250H672')}${r(557, 240, 'cliente desiste')}${seta('M772 92V218')}${r(772, 150, 'cancelamento', 'aceito')}
  ${seta('M1050 92V250H872')}${r(960, 219, 'cancelamento', 'aceito')}${seta('M1140 92V388')}${r(1205, 240, 'inicia', 'produção')}
  ${seta('M1002 420H872')}${r(937, 409, 'conclui')}${seta('M672 420H542')}${r(607, 388, 'entrega', 'saldo pago')}
  ${cxa('a', 'Rascunho', 'n')}${cxa('b', 'Enviado', 'n')}${cxa('c', 'Aguardando sinal', 'm')}${cxa('d', 'Sinal pago', 'm')}${cxa('x', 'Cancelado', 'r')}${cxa('e', 'Em produção', 'n')}${cxa('f', 'Pronto', 'n')}${cxa('g', 'Entregue', 'n')}</svg>`, 1900);
}
{
  const N = { p: [280, 200, 'Pendente', '', 'c'], a: [1120, 60, 'Aceita', 'nova versão vale', 'v'], n: [690, 130, 'Negada', 'nada muda', 'r'], g: [690, 270, 'Aguardando', 'cliente', 'm'], r: [1120, 270, 'Recusada pelo cliente', 'nada muda', 'r'], t: [280, 350, 'Retirada', '', 'c'] };
  const cor = { c: [C.c, C.l], m: [C.m, C.mb], r: ['#f3e2e2', '#a65c5c'], v: ['#e0efe4', '#4c8a61'] };
  const lg = (k) => (k === 'r' || k === 'a' ? 125 : 95);
  const no = ([k, [x, y, t1, t2, c]]) => `<rect x="${x - lg(k)}" y="${y - 37}" width="${lg(k) * 2}" height="74" rx="13" fill="${cor[c][0]}" stroke="${cor[c][1]}" stroke-width="2"/>${t2 ? txt(x, y - 4, t1, '', 21) + txt(x, y + 21, t2, '', 18) : txt(x, y + 8, t1, '', 21)}`;
  const seta = (d) => `<path d="${d}" fill="none" stroke="${C.l}" stroke-width="2" marker-end="url(#s)"/>`;
  const r = (x, y, t) => txt(x, y, t, 'stroke="white" stroke-width="6" paint-order="stroke"', 18);
  salvar('solicitacao', `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1260 400"><defs><marker id="s" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto"><path d="M0 0L10 5L0 10z" fill="${C.l}"/></marker></defs>
  <circle cx="30" cy="200" r="11" fill="${C.t}"/>${seta('M42 200H185')}${r(112, 188, 'cliente solicita')}
  ${seta('M280 163V50H995')}${r(640, 40, 'papeleiro aceita')}${seta('M375 185H485V130H595')}${r(482, 118, 'papeleiro nega')}${seta('M375 215H485V270H595')}${r(485, 300, 'aceita com condição')}
  ${seta('M280 237V313')}${r(280, 281, 'cliente retira')}${seta('M785 255H900V85H995')}${r(900, 170, 'cliente confirma')}${seta('M785 285H995')}${r(888, 312, 'cliente recusa')}
  ${Object.entries(N).map(no).join('')}</svg>`, 1900);
}
gera('arquitetura', `digraph { ${pre('rankdir=TB nodesep=0.45 ranksep=0.65 compound=true')} node [shape=box style="filled,rounded" margin="0.2,0.13"];
 subgraph cluster_n { label="Navegador (celular ou computador)"; color="${C.l}"; style=rounded; ui [label="Telas do cliente\\ne do papeleiro" fillcolor="${C.m}" color="${C.mb}"]; tres [label="Personalizador 3D\\n(Three.js)" fillcolor="${C.m}" color="${C.mb}"]; }
 subgraph cluster_s { label="Servidor"; color="${C.l}"; style=rounded; api [label="API REST (ASP.NET Core)\\nregras, acesso, preço" fillcolor="${C.c}"]; worker [label="Tarefas (RabbitMQ e BackgroundService)\\nimagens, PDF, avisos, limpeza" fillcolor="${C.c}"]; }
 db [shape=cylinder label="PostgreSQL" fillcolor="${C.c}"]; st [shape=cylinder label="Armazenamento\\nprivado de arquivos" fillcolor="${C.c}"]; mail [label="Serviço de e-mail"];
 ui -> tres [dir=both constraint=false]; ui -> api [label="HTTPS"]; tres -> st [label="foto, por link temporário"]; api -> db; api -> worker [label="tarefas" constraint=false]; worker -> db; worker -> st; worker -> mail; }`, 1700);

// Diagramas relacionais: só chaves, para continuarem legíveis. Os demais campos estão no dicionário.
function er(nome, tabelas, opt, largura) {
  const dentro = new Set(tabelas);
  const nos = [], arestas = [], fora = new Set();
  for (const t of s.tabelas.filter((x) => dentro.has(x.nome))) {
    const pkComp = (t.extra || []).find((e) => e.startsWith('PRIMARY KEY')) || '';
    const chaves = t.cols.filter(([c, , r, , rs]) => !rs && ( /PRIMARY KEY/.test(r) || /REFERENCES/.test(r) || c === 'versao_vigente_id' || pkComp.includes(c)));
    nos.push(`${t.nome} [shape=plain fillcolor=white label=<<table border="0" cellborder="1" cellspacing="0" cellpadding="5" color="${C.l}"><tr><td bgcolor="${C.t}" align="left"><font color="white"><b>${t.nome}</b></font></td></tr>${chaves.map(([c, , r]) => { const pk = /PRIMARY KEY/.test(r) || pkComp.includes(c); const f = /REFERENCES/.test(r) || c === 'versao_vigente_id'; return `<tr><td align="left" bgcolor="white">${[pk && 'PK', f && 'FK'].filter(Boolean).join(', ')}  ${c}</td></tr>`; }).join('')}</table>>];`);
    for (const [c, , r, , rs] of t.cols) {
      if (rs) continue;
      const alvo = c === 'versao_vigente_id' ? 'pedido_versao' : r.match(/REFERENCES (\w+)/)?.[1];
      if (!alvo) continue;
      if (!dentro.has(alvo)) { fora.add(alvo); }
      const umPraUm = /UNIQUE/.test(r) || c === 'versao_vigente_id';
      const opcional = !/NOT NULL/.test(r);
      arestas.push(`${alvo} -> ${t.nome} [dir=both arrowtail=${opcional ? 'teeodot' : 'teetee'} arrowhead=${umPraUm ? 'teeodot' : 'crowodot'}${c === 'versao_vigente_id' ? ' style=dashed constraint=false' : ''}];`);
    }
  }
  for (const f of fora) nos.push(`${f} [shape=box style="filled,dashed" fillcolor="#f4f6f6" label="${f}"];`);
  gera(nome, `digraph { ${pre(opt)} edge [arrowsize=0.9]; ${nos.join('\n')} ${[...new Set(arestas)].join('\n')} }`, largura);
}
er('er-contas', ['usuario', 'usuario_papel', 'papelaria', 'auditoria', 'arquivo', 'notificacao'], 'rankdir=LR nodesep=0.3 ranksep=1', 1500);
er('er-catalogo', ['papel', 'modelo', 'parte', 'opcao', 'incompatibilidade', 'dependencia', 'area_personalizavel', 'fonte', 'area_fonte'], 'rankdir=LR nodesep=0.35 ranksep=0.8');
er('er-cadastros', ['cliente', 'fornecedor', 'insumo', 'insumo_fornecedor', 'ficha_tecnica', 'ficha_tecnica_item'], 'rankdir=LR nodesep=0.3 ranksep=0.8');
er('er-pedido', ['pedido', 'pedido_versao', 'item_versao', 'item_opcao', 'item_consumo', 'item_arquivo'], 'rankdir=LR nodesep=0.3 ranksep=0.8');
er('er-acomp', ['solicitacao', 'solicitacao_arquivo', 'comentario', 'historico_status'], 'rankdir=LR nodesep=0.3 ranksep=1.1');
er('er-receber', ['forma_pagamento', 'conta_receber', 'recebimento', 'devolucao'], 'rankdir=LR nodesep=0.3 ranksep=1');
er('er-pagar', ['categoria_despesa', 'conta_pagar', 'pagamento', 'lancamento_caixa'], 'rankdir=LR nodesep=0.3 ranksep=1');
er('er-compras', ['compra', 'compra_item', 'compra_item_pedido', 'compra_recebimento', 'movimento_estoque', 'inventario', 'inventario_item'], 'rankdir=LR nodesep=0.3 ranksep=1');
