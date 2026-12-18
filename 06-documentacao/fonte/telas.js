// Telas do protótipo usadas no documento. Precisa do protótipo servido em http://127.0.0.1:8765
// e roda pelo Playwright (função que recebe a página). Salva em imagens/.
async (pg) => {
  const D = '/home/luigi/src/pessoal/Maunz/06-documentacao/fonte/imagens/';
  // Fecha navegadores que sobraram de uma execução que falhou: com o 3D rodando, deixam tudo lento.
  for (const c of pg.context().browser().contexts()) if (c !== pg.context()) await c.close();
  const ctx = await pg.context().browser().newContext({ viewport: { width: 1280, height: 800 }, deviceScaleFactor: 1.5 });
  const p = await ctx.newPage(); p.setDefaultTimeout(5000);
  const desenho = (tipo) => p.evaluate((tipo) => {
    const c = document.createElement('canvas'); c.width = c.height = 1200; const g = c.getContext('2d');
    if (tipo === 'foto') {
      const l = g.createLinearGradient(0, 0, 0, 1200); l.addColorStop(0, '#f2a65a'); l.addColorStop(1, '#f9e0b0'); g.fillStyle = l; g.fillRect(0, 0, 1200, 1200);
      g.fillStyle = '#fff3d6'; g.beginPath(); g.arc(800, 420, 120, 0, 7); g.fill();
      for (const [cor, pts] of [['#d9774f', [0, 900, 380, 480, 760, 900]], ['#8a4a5e', [420, 1000, 850, 560, 1200, 900]], ['#3f3351', [0, 1200, 0, 960, 500, 820, 1200, 1020, 1200, 1200]]]) { g.fillStyle = cor; g.beginPath(); for (let i = 0; i < pts.length; i += 2) g.lineTo(pts[i], pts[i + 1]); g.fill(); }
      g.fillStyle = '#3f3351'; g.fillRect(0, 1000, 1200, 200);
    } else {
      g.translate(600, 600); g.fillStyle = '#f0c987'; for (let i = 0; i < 8; i++) { g.rotate(Math.PI / 4); g.beginPath(); g.ellipse(0, -330, 150, 250, 0, 0, 7); g.fill(); }
      g.fillStyle = '#fffdf8'; g.beginPath(); g.arc(0, 0, 190, 0, 7); g.fill();
    }
    return c.toDataURL('image/png').split(',')[1];
  }, tipo).then((b) => ({ name: `${tipo}.png`, mimeType: 'image/png', buffer: Buffer.from(b, 'base64') }));
  const foto = async (nome, tudo) => { await p.mouse.move(5, 795); await p.waitForTimeout(1600); await p.screenshot({ path: `${D}tela-${nome}.png`, ...(tudo ? {} : { clip: { x: 130, y: 0, width: 620, height: 730 } }) }); };
  await p.goto('http://127.0.0.1:8765/caderno-3d.html', { timeout: 30000 }); await p.waitForTimeout(1500);
  // Imagem de fundo da face, na etapa Capa.
  const fundo = async (face, tipo) => {
    await p.click('[data-etapa=capa]');
    const [janela] = await Promise.all([p.waitForEvent('filechooser'), p.locator('.fundo').nth(face === 'frente' ? 0 : 1).locator('button').first().click()]);
    await janela.setFiles(await desenho(tipo)); await p.waitForTimeout(500);
  };
  const escrever = async (face, texto) => { await p.click(`#textos [data-novo=texto][data-para=${face}]`); await p.keyboard.type(texto); await p.keyboard.press('Escape'); };
  const opcao = async (painel, ...alvos) => { await p.click(`[data-abre=${painel}]`); for (const a of alvos) await p.click(a); };
  await p.click('[data-etapa=extras]');
  for (const a of ['elastico', 'tag', 'ponteiras']) await p.click(`#adicionais label:has(input[value=${a}])`);
  await fundo('frente', 'foto');
  await p.click('[data-etapa=textos]');
  await escrever('frente', 'Ana Beatriz'); await escrever('frente', 'Diário de viagem');
  await p.locator('.itens button').first().click();
  await p.evaluate(() => document.querySelector('#textos').closest('fieldset').scrollIntoView({ block: 'start' })); await foto('editor', true);
  await escrever('verso', 'Ana Beatriz');
  await opcao('fundo', '#corFundo label:has-text("Sem fundo")'); await opcao('fonte', '#fonte label:has-text("Moderna")');
  await opcao('estilo', '[data-liga=negrito]', '[data-liga=maiusculas]', '#efeito label:has-text("Contorno")');
  await p.locator('[data-painel=estilo] [data-campo=espaco]').fill('0.12'); await p.locator('[data-painel=estilo] [data-campo=espaco]').dispatchEvent('change');
  await p.mouse.move(5, 795); await p.waitForTimeout(400); await p.screenshot({ path: `${D}tela-estilo.png`, clip: { x: 40, y: 0, width: 800, height: 730 } });
  await p.click('#ver3d'); await p.waitForTimeout(300);
  await p.click('[data-etapa=extras]');
  for (const a of ['tassel', 'letra']) await p.click(`#adicionais label:has(input[value=${a}])`);
  await p.fill('#letra', 'A');
  // Verso com outra imagem de fundo, por baixo do texto que já está lá.
  await fundo('verso', 'logo');
  await p.click('[data-vista=frente]'); await foto('frente-3d');
  await p.click('[data-vista=lateral]'); await foto('wireo-3d');
  await p.click('[data-vista=verso]'); await foto('verso-3d');
  await ctx.close();
  // Celular: etapa Capa e etapa Adicionais, lado a lado no documento.
  const cel = await pg.context().browser().newContext({ viewport: { width: 360, height: 740 }, hasTouch: true, isMobile: true, deviceScaleFactor: 2 });
  const m = await cel.newPage(); m.setDefaultTimeout(5000);
  await m.goto('http://127.0.0.1:8765/caderno-3d.html', { timeout: 30000 }); await m.waitForTimeout(1800);
  await m.screenshot({ path: `${D}tela-celular-capa.png` });
  await m.locator('[data-etapa=extras]').tap();
  for (const a of ['elastico', 'tag']) await m.locator(`#adicionais label:has(input[value=${a}])`).tap();
  await m.waitForTimeout(1600); await m.screenshot({ path: `${D}tela-celular-extras.png` });
  await m.locator('[data-etapa=resumo]').tap(); await m.waitForTimeout(1600); await m.screenshot({ path: `${D}tela-celular-resumo.png` });
  await cel.close(); return 'ok';
}
