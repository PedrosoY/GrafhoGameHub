/**
 * GRAFHO Game Hub — script de dados (Google Apps Script)
 *
 * Grava avaliações e logs das máquinas na pasta do Drive e devolve
 * as avaliações para todas as máquinas. Roda com a SUA conta, então
 * as máquinas não precisam de login. Passo a passo no README.
 *
 * Estrutura criada na pasta:
 *   avaliacoes/<maquina>/<lote>.jsonl
 *   logs/<maquina>/<lote>.jsonl
 *   Resumo para os devs (planilha, atualizada por gerarResumo)
 */

// ====== CONFIGURAÇÃO ======
// Não escreva o token aqui (este arquivo vai para o GitHub).
// No editor do Apps Script: Configurações do projeto (engrenagem) > Propriedades do script:
//   PASTA_RAIZ_ID = id da pasta do Drive
//   TOKEN         = o mesmo do ScriptToken no segredos.json
// Assim dá para colar este arquivo inteiro de novo sem perder nada.
const CONFIG_ = PropertiesService.getScriptProperties();
const PASTA_RAIZ_ID = CONFIG_.getProperty('PASTA_RAIZ_ID') || '1RdVLmKADAyVAekBMWXBipJM_wdWx154G';
const TOKEN = CONFIG_.getProperty('TOKEN') || 'GRAAAAAAAAAAAAAAAAAAAAAAAFOOOOOOOOOOOOOOOOOOBANANA';
// ============================

const PASTAS_PERMITIDAS = ['avaliacoes', 'logs'];
const MAX_ARQUIVOS_POR_RESPOSTA = 200;

function doPost(e) {
  try {
    const req = JSON.parse(e.postData.contents);
    if (req.token !== TOKEN) return json_({ ok: false, erro: 'token inválido' });
    if (req.acao === 'iniciarJogo') return iniciarJogo_(req);
    if (req.acao === 'subirArquivo') return subirArquivo_(req);
    if (req.acao === 'subirVarios') return subirVarios_(req);
    if (req.acao === 'concluirJogo') return concluirJogo_(req);
    if (req.acao !== 'gravar') return json_({ ok: false, erro: 'ação desconhecida' });
    if (PASTAS_PERMITIDAS.indexOf(req.pasta) < 0) return json_({ ok: false, erro: 'pasta não permitida' });

    const maquina = limparNome_(req.maquina);
    const nome = limparNome_(req.nome);
    if (!maquina || !/\.jsonl$/.test(nome)) return json_({ ok: false, erro: 'nome inválido' });

    // Uma gravação por vez: duas máquinas ao mesmo tempo não criam pasta duplicada.
    const trava = LockService.getScriptLock();
    trava.waitLock(30000);
    try {
      const pasta = subpasta_(subpasta_(raiz_(), req.pasta), maquina);
      // Lote repetido (reenvio depois de cair a internet): ignora.
      if (pasta.getFilesByName(nome).hasNext()) return json_({ ok: true, repetido: true });
      pasta.createFile(nome, String(req.conteudo || ''), 'application/json');
    } finally {
      trava.releaseLock();
    }
    return json_({ ok: true });
  } catch (erro) {
    return json_({ ok: false, erro: String(erro) });
  }
}

function doGet(e) {
  const p = (e && e.parameter) || {};
  if (!p.acao) return json_({ ok: true, servico: 'grafho-hub' }); // teste de conexão
  if (p.acao === 'celular') return paginaCelular_(p); // QR code do hub: protegido pela assinatura, não pelo token
  if (p.token !== TOKEN) return json_({ ok: false, erro: 'token inválido' });

  if (p.acao === 'listar') return listar_(p.pasta);
  if (p.acao === 'resumo') return json_(Object.assign({ ok: true }, resumoAtual_()));
  if (p.acao === 'painel') return painel_();

  if (p.acao === 'avaliacoes') {
    const desde = Number(p.desde || 0);
    const arquivos = [];
    const maquinas = subpasta_(raiz_(), 'avaliacoes').getFolders();
    while (maquinas.hasNext()) {
      const pasta = maquinas.next();
      const busca = pasta.searchFiles('createdDate > "' + new Date(desde).toISOString() + '" and trashed = false');
      while (busca.hasNext()) {
        const f = busca.next();
        const criado = f.getDateCreated().getTime();
        if (criado <= desde) continue;
        arquivos.push({ arquivo: f, maquina: pasta.getName(), criado: criado });
      }
    }
    arquivos.sort(function (a, b) { return a.criado - b.criado; });
    const pagina = arquivos.slice(0, MAX_ARQUIVOS_POR_RESPOSTA).map(function (a) {
      return { nome: a.arquivo.getName(), maquina: a.maquina, criado: a.criado, conteudo: a.arquivo.getBlob().getDataAsString('UTF-8') };
    });
    return json_({ ok: true, mais: arquivos.length > MAX_ARQUIVOS_POR_RESPOSTA, arquivos: pagina });
  }

  return json_({ ok: false, erro: 'ação desconhecida' });
}

/**
 * Monta a planilha "Resumo para os devs" na pasta do Drive.
 * Rode uma vez pelo editor e depois crie um acionador diário
 * (Acionadores > Adicionar > gerarResumo > Baseado no tempo).
 */
function gerarResumo() {
  const jogos = {};
  const capas = {};
  const horas = {};
  const j = function (nome) {
    if (!jogos[nome]) jogos[nome] = { vistos: 0, sessoes: 0, segundos: 0, curtas: 0, falhas: 0, forcadas: 0, notas: [], avaliacoes: 0, memoria: [] };
    return jogos[nome];
  };

  lerLinhas_('logs', function (ev) {
    if (!ev.jogo) return;
    const d = ev.dados || {};
    if (ev.acao === 'Jogo selecionado') {
      j(ev.jogo).vistos++;
      if (d.capa) capa_(capas, ev.jogo, d.capa).vistos++;
    }
    if (ev.acao === 'Sessao de jogo') {
      const s = j(ev.jogo);
      s.sessoes++;
      s.segundos += Number(d.segundos || 0);
      if (Number(d.segundos || 0) < 60) s.curtas++;
      if (d.falhou) s.falhas++;
      if (d.encerradoPor === 'esc') s.forcadas++;
      if (d.memoriaPicoMb) s.memoria.push(Number(d.memoriaPicoMb));
      if (d.capa) capa_(capas, ev.jogo, d.capa).jogados++;
      const hora = new Date(ev.quando).getHours();
      horas[hora] = (horas[hora] || 0) + 1;
    }
  });

  lerLinhas_('avaliacoes', function (a) {
    const s = j(a.nomeGame);
    s.avaliacoes++;
    (a.criterios || []).forEach(function (c) { if (c.nota > 0) s.notas.push(c.nota); });
  });

  const media = function (l) { return l.length ? l.reduce(function (x, y) { return x + y; }, 0) / l.length : ''; };

  const linhasJogos = [['Jogo', 'Vezes visto', 'Sessões', 'Conversão (jogou/viu)', 'Tempo médio (min)', 'Tempo total (h)',
    'Sessões < 1 min', 'Falhas ao abrir', 'Fechados com ESC', 'Memória média (MB)', 'Avaliações', 'Nota média']];
  Object.keys(jogos).sort().forEach(function (nome) {
    const s = jogos[nome];
    linhasJogos.push([nome, s.vistos, s.sessoes, s.vistos ? s.sessoes / s.vistos : '',
      s.sessoes ? s.segundos / s.sessoes / 60 : '', s.segundos / 3600, s.curtas, s.falhas, s.forcadas,
      media(s.memoria), s.avaliacoes, media(s.notas)]);
  });

  const linhasCapas = [['Jogo', 'Capa', 'Vezes vista', 'Vezes jogada', 'Conversão']];
  Object.keys(capas).sort().forEach(function (chave) {
    const c = capas[chave];
    linhasCapas.push([c.jogo, c.capa, c.vistos, c.jogados, c.vistos ? c.jogados / c.vistos : '']);
  });

  const linhasHoras = [['Hora', 'Sessões']];
  for (let h = 0; h < 24; h++) linhasHoras.push([h + 'h', horas[h] || 0]);

  const planilha = planilhaResumo_();
  escreverAba_(planilha, 'Jogos', linhasJogos);
  escreverAba_(planilha, 'Teste AB das capas', linhasCapas);
  escreverAba_(planilha, 'Horários', linhasHoras);

  // o mesmo resumo em JSON: o hub usa em "Mais jogados" e o painel mostra
  const resumo = { gerado: new Date().toISOString(), planilha: planilha.getUrl(), jogos: {}, horas: horas };
  Object.keys(jogos).forEach(function (nome) {
    const s = jogos[nome];
    resumo.jogos[nome] = {
      vistos: s.vistos, sessoes: s.sessoes, minutosMedio: s.sessoes ? s.segundos / s.sessoes / 60 : 0, horasTotal: s.segundos / 3600,
      curtas: s.curtas, falhas: s.falhas, avaliacoes: s.avaliacoes, nota: s.notas.length ? media(s.notas) : null, capas: []
    };
  });
  Object.keys(capas).forEach(function (chave) {
    const c = capas[chave];
    if (resumo.jogos[c.jogo]) resumo.jogos[c.jogo].capas.push({ capa: c.capa, vistos: c.vistos, jogados: c.jogados });
  });
  const texto = JSON.stringify(resumo);
  const arq = raiz_().getFilesByName('resumo.json');
  if (arq.hasNext()) arq.next().setContent(texto); else raiz_().createFile('resumo.json', texto, 'application/json');
  return resumo;
}

/** Resumo de no máximo 15 min atrás (refaz se estiver velho; não precisa de acionador). */
function resumoAtual_() {
  const arq = raiz_().getFilesByName('resumo.json');
  if (arq.hasNext()) {
    const f = arq.next();
    if (Date.now() - f.getLastUpdated().getTime() < 15 * 60 * 1000) {
      try { return JSON.parse(f.getBlob().getDataAsString('UTF-8')); } catch (e) { /* refaz */ }
    }
  }
  return gerarResumo();
}

/** Página com os resultados (abra pelo botão "Painel de resultados" nas Configurações do hub). */
function painel_() {
  const r = resumoAtual_();
  const esc = function (t) { return String(t).replace(/[&<>"]/g, function (c) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]; }); };
  const num = function (v, casas) { return v === null || v === undefined || v === '' ? '-' : Number(v).toFixed(casas); };
  const nomes = Object.keys(r.jogos).sort(function (a, b) { return r.jogos[b].sessoes - r.jogos[a].sessoes; });
  const total = nomes.reduce(function (t, n) { return t + r.jogos[n].sessoes; }, 0);
  const avals = nomes.reduce(function (t, n) { return t + r.jogos[n].avaliacoes; }, 0);
  const maxS = Math.max.apply(null, nomes.map(function (n) { return r.jogos[n].sessoes; }).concat([1]));
  let linhas = '';
  nomes.forEach(function (n) {
    const j = r.jogos[n];
    let ab = '-';
    if (j.capas.length >= 2) {
      const melhor = j.capas.slice().sort(function (a, b) { return (b.vistos ? b.jogados / b.vistos : 0) - (a.vistos ? a.jogados / a.vistos : 0); })[0];
      ab = esc(melhor.capa) + ' <small>(' + Math.round(melhor.vistos ? 100 * melhor.jogados / melhor.vistos : 0) + '% jogaram)</small>';
    }
    linhas += '<tr><td>' + esc(n) + '</td><td><div class="barra"><i style="width:' + (100 * j.sessoes / maxS) + '%"></i><b>' + j.sessoes + '</b></div></td>'
      + '<td>' + num(j.minutosMedio, 1) + ' min</td><td>' + num(j.nota, 1) + '</td><td>' + j.avaliacoes + '</td><td>' + j.falhas + '</td><td>' + ab + '</td></tr>';
  });
  let horas = '';
  const maxH = Math.max.apply(null, Object.keys(r.horas || {}).map(function (h) { return r.horas[h]; }).concat([1]));
  for (let h = 8; h <= 22; h++) {
    const v = (r.horas || {})[h] || 0;
    horas += '<div class="h"><i style="height:' + (100 * v / maxH) + '%"></i><span>' + h + 'h</span></div>';
  }
  const html = '<!DOCTYPE html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>GRAFHO - resultados</title><style>'
    + 'body{margin:0;background:#070B0F;color:#E4F6FC;font:15px Segoe UI,Arial,sans-serif;padding:28px}h1{font-weight:300;color:#16C6F2;margin:0 0 4px}'
    + '.sub{color:#86A6B3;margin-bottom:22px}.cards{display:flex;gap:14px;flex-wrap:wrap;margin-bottom:24px}.card{background:#0D151B;border-top:3px solid #16C6F2;padding:14px 20px;min-width:150px}'
    + '.card b{display:block;font-size:30px}.card span{color:#86A6B3;font-size:13px}table{border-collapse:collapse;width:100%;background:#0D151B}'
    + 'th{background:#16C6F2;color:#070B0F;text-align:left;padding:8px}td{padding:8px;border-bottom:1px solid #1C313C}small{color:#86A6B3}'
    + '.barra{position:relative;background:#13212A;height:22px;min-width:160px}.barra i{position:absolute;left:0;top:0;bottom:0;background:#0B5D7D}.barra b{position:relative;padding-left:6px;line-height:22px}'
    + '.horas{display:flex;gap:6px;align-items:flex-end;height:140px;background:#0D151B;padding:12px;margin-top:24px}.h{flex:1;height:100%;display:flex;flex-direction:column;justify-content:flex-end;align-items:center}'
    + '.h i{width:100%;background:#16C6F2;display:block}.h span{color:#86A6B3;font-size:11px;margin-top:4px}a{color:#16C6F2}</style></head><body>'
    + '<h1>GRAFHO · resultados</h1><div class="sub">atualizado ' + esc(new Date(r.gerado).toLocaleString('pt-BR', { timeZone: 'America/Sao_Paulo' }))
    + ' · <a href="' + esc(r.planilha || '#') + '" target="_blank">planilha completa</a></div>'
    + '<div class="cards"><div class="card"><b>' + total + '</b><span>partidas</span></div><div class="card"><b>' + avals + '</b><span>avaliações</span></div>'
    + '<div class="card"><b>' + nomes.length + '</b><span>jogos</span></div></div>'
    + '<table><tr><th>Jogo</th><th>Partidas</th><th>Tempo médio</th><th>Nota</th><th>Avaliações</th><th>Falhas</th><th>Capa que mais converte (teste A/B)</th></tr>' + linhas + '</table>'
    + '<h3 style="font-weight:400;margin:24px 0 0">Partidas por hora do dia</h3><div class="horas">' + horas + '</div></body></html>';
  return HtmlService.createHtmlOutput(html).setTitle('GRAFHO - resultados');
}

/**
 * Envio de jogo adicionado numa máquina (botão "Adicionar jogo" do hub).
 *
 * Duas máquinas / duas versões, sem misturar arquivos:
 *  1. iniciarJogo: cria "Jogos/.enviando <jogo>" (se outra máquina estiver
 *     enviando o mesmo jogo há menos de 2 h, recusa e o hub tenta depois);
 *  2. subirArquivo: cada arquivo vai para essa pasta temporária. Arquivo igual
 *     (md5) ao da versão atual é copiado dentro do Drive, sem reenviar;
 *  3. concluirJogo: a versão atual vai para "_antigos/<jogo> <data>" e a nova
 *     assume o nome, de uma vez. Vence o último envio completo; nada se perde.
 * Para ter duas versões no hub, dê nomes diferentes ("Jogo v2").
 * Os bytes vão direto para o Google (upload resumable), então jogos grandes
 * não passam pelo limite do script.
 */
function pastaDosJogos_() {
  const raiz = raiz_();
  const it = raiz.getFoldersByName('Jogos');
  return it.hasNext() ? it.next() : raiz; // mesma regra das máquinas ao baixar
}

function nomeJogo_(req) {
  const jogo = String(req.jogo || '').replace(/[\\/:*?"<>|]/g, '_').trim();
  if (!jogo || jogo[0] === '.' || jogo[0] === '_' || ['avaliacoes', 'logs', 'jogos'].indexOf(jogo.toLowerCase()) >= 0) throw new Error('nome de jogo inválido');
  return jogo;
}

function iniciarJogo_(req) {
  const jogo = nomeJogo_(req), base = pastaDosJogos_(), nomeTemp = '.enviando ' + jogo;
  const trava = LockService.getScriptLock();
  trava.waitLock(30000);
  try {
    const it = base.getFoldersByName(nomeTemp);
    if (it.hasNext()) {
      const temp = it.next();
      const desc = temp.getDescription() || '';
      const recente = Date.now() - temp.getLastUpdated().getTime() < 2 * 3600 * 1000;
      if (recente && desc !== String(req.maquina)) return json_({ ok: false, ocupado: true, erro: 'outra máquina está enviando ' + jogo + ' agora' });
      if (desc !== String(req.maquina)) temp.setTrashed(true); else return json_({ ok: true }); // retoma o próprio envio
    }
    base.createFolder(nomeTemp).setDescription(String(req.maquina));
  } finally {
    trava.releaseLock();
  }
  return json_({ ok: true });
}

function caminhoNaPasta_(pasta, partes, criar) {
  for (let i = 0; i < partes.length; i++) {
    const it = pasta.getFoldersByName(partes[i]);
    if (it.hasNext()) pasta = it.next();
    else if (criar) pasta = pasta.createFolder(partes[i]);
    else return null;
  }
  return pasta;
}

function subirArquivo_(req) {
  const base = pastaDosJogos_(), temp = pastaTemp_(req, base);
  if (temp.erro) return json_(temp.erro);
  return json_(subirUm_(req, base, temp.pasta, {}));
}

/** Vários arquivos numa chamada só (jogos com centenas de arquivos pequenos). */
function subirVarios_(req) {
  const base = pastaDosJogos_(), temp = pastaTemp_(req, base);
  if (temp.erro) return json_(temp.erro);
  const cache = {}, resultados = [], inicio = Date.now();
  const lista = req.arquivos || [];
  for (let i = 0; i < lista.length; i++) {
    if (Date.now() - inicio > 4 * 60 * 1000) break; // perto do limite de 6 min: o hub manda o resto depois
    const a = lista[i];
    try {
      resultados.push(subirUm_({ jogo: req.jogo, caminho: a.caminho, tamanho: a.tamanho, md5: a.md5 }, base, temp.pasta, cache));
    } catch (e) {
      resultados.push({ ok: false, erro: String(e) });
    }
  }
  return json_({ ok: true, resultados: resultados });
}

function pastaTemp_(req, base) {
  const itTemp = base.getFoldersByName('.enviando ' + nomeJogo_(req));
  if (!itTemp.hasNext()) return { erro: { ok: false, erro: 'envio não iniciado' } };
  const temp = itTemp.next();
  if ((temp.getDescription() || '') !== String(req.maquina)) return { erro: { ok: false, ocupado: true, erro: 'outra máquina assumiu o envio de ' + nomeJogo_(req) } };
  return { pasta: temp };
}

function subirUm_(req, base, temp, cache) {
  const jogo = nomeJogo_(req);
  const partes = String(req.caminho || '').split(/[\\/]/).filter(function (p) { return p && p !== '.' && p !== '..'; });
  if (!partes.length) return { ok: false, erro: 'caminho inválido' };
  const nome = partes.pop();
  const chave = partes.join('/');

  let destino = cache['t:' + chave];
  if (!destino) {
    const trava = LockService.getScriptLock();
    trava.waitLock(30000);
    try { destino = caminhoNaPasta_(temp, partes, true); } finally { trava.releaseLock(); }
    cache['t:' + chave] = destino;
  }

  // já está na pasta temporária (envio retomado)?
  const jaTem = destino.getFilesByName(nome);
  if (jaTem.hasNext()) {
    const f = jaTem.next();
    if (md5Drive_(f.getId()) === String(req.md5 || '').toLowerCase()) return { ok: true, igual: true };
    f.setTrashed(true);
  }

  // igual ao da versão atual: copia dentro do Drive
  if (!('a:' + chave in cache)) {
    const itAtual = base.getFoldersByName(jogo);
    cache['a:' + chave] = itAtual.hasNext() ? caminhoNaPasta_(itAtual.next(), partes, false) : null;
  }
  const pastaAtual = cache['a:' + chave];
  if (pastaAtual && req.md5) {
    const iguais = pastaAtual.getFilesByName(nome);
    while (iguais.hasNext()) {
      const f = iguais.next();
      if (md5Drive_(f.getId()) === String(req.md5).toLowerCase()) { f.makeCopy(nome, destino); return { ok: true, igual: true }; }
    }
  }

  const r = UrlFetchApp.fetch('https://www.googleapis.com/upload/drive/v3/files?uploadType=resumable&supportsAllDrives=true', {
    method: 'post',
    contentType: 'application/json; charset=UTF-8',
    payload: JSON.stringify({ name: nome, parents: [destino.getId()] }),
    headers: { Authorization: 'Bearer ' + ScriptApp.getOAuthToken(), 'X-Upload-Content-Length': String(Number(req.tamanho || 0)) },
    muteHttpExceptions: true
  });
  const url = r.getHeaders()['Location'] || r.getHeaders()['location'];
  if (!url) return { ok: false, erro: 'Drive recusou: ' + r.getResponseCode() + ' ' + r.getContentText().slice(0, 200) };
  return { ok: true, url: url };
}

/** Apaga da pasta temporária o que não está na lista (sobras de um envio anterior interrompido). */
function limparSobras_(pasta, prefixo, manter) {
  const arquivos = pasta.getFiles();
  while (arquivos.hasNext()) {
    const f = arquivos.next();
    if (!manter[prefixo + f.getName()]) f.setTrashed(true);
  }
  const pastas = pasta.getFolders();
  while (pastas.hasNext()) {
    const p = pastas.next();
    if (!manter[prefixo + p.getName() + '/']) p.setTrashed(true);
    else limparSobras_(p, prefixo + p.getName() + '/', manter);
  }
}

function concluirJogo_(req) {
  const jogo = nomeJogo_(req), base = pastaDosJogos_();
  const trava = LockService.getScriptLock();
  trava.waitLock(30000);
  try {
    const itTemp = base.getFoldersByName('.enviando ' + jogo);
    if (!itTemp.hasNext()) return json_({ ok: false, erro: 'envio não iniciado' });
    const temp = itTemp.next();
    if ((temp.getDescription() || '') !== String(req.maquina)) return json_({ ok: false, ocupado: true, erro: 'outra máquina assumiu o envio de ' + jogo });

    // só fica o que o hub mandou agora (tira sobras de um envio interrompido)
    if (req.arquivos && req.arquivos.length) {
      const manter = {};
      req.arquivos.forEach(function (c) {
        const partes = String(c).split('/');
        for (let i = 1; i < partes.length; i++) manter[partes.slice(0, i).join('/') + '/'] = true;
        manter[String(c)] = true;
      });
      limparSobras_(temp, '', manter);
    }

    const atuais = base.getFoldersByName(jogo);
    while (atuais.hasNext()) {
      const antiga = atuais.next();
      antiga.setName(jogo + ' ' + Utilities.formatDate(new Date(), 'America/Sao_Paulo', 'yyyy-MM-dd HH.mm'));
      antiga.moveTo(subpasta_(raiz_(), '_antigos'));
    }
    limparAntigos_(jogo, 2);
    temp.setName(jogo);
    temp.setDescription('enviado por ' + req.maquina + ' em ' + new Date().toISOString());
  } finally {
    trava.releaseLock();
  }
  return json_({ ok: true });
}

/**
 * Lista uma pasta e tudo o que está dentro (com data e md5), numa chamada só.
 * As máquinas usam isso para saber exatamente o que mudou num jogo.
 * Só pastas dentro da pasta do hub; pula .enviando, _antigos, avaliacoes e logs (só no topo: _internal dentro do jogo vai).
 */
function listar_(pastaId) {
  pastaId = String(pastaId || PASTA_RAIZ_ID);
  if (!dentroDaRaiz_(pastaId)) return json_({ ok: false, erro: 'pasta fora do hub' });
  const token = ScriptApp.getOAuthToken(), itens = [], fila = [pastaId];
  // .enviando/_antigos só são pulados no topo (raiz e Jogos); dentro de um jogo tudo conta (ex.: _internal)
  const topo = {}; topo[PASTA_RAIZ_ID] = true; topo[pastaDosJogos_().getId()] = true;
  while (fila.length) {
    const pai = fila.shift();
    let pagina = '';
    do {
      const q = encodeURIComponent("'" + pai + "' in parents and trashed = false");
      const url = 'https://www.googleapis.com/drive/v3/files?q=' + q + '&pageSize=1000&supportsAllDrives=true&includeItemsFromAllDrives=true'
        + '&fields=nextPageToken,files(id,name,mimeType,modifiedTime,md5Checksum,size)' + (pagina ? '&pageToken=' + pagina : '');
      const r = JSON.parse(UrlFetchApp.fetch(url, { headers: { Authorization: 'Bearer ' + token } }).getContentText());
      (r.files || []).forEach(function (f) {
        const pasta = f.mimeType === 'application/vnd.google-apps.folder';
        const pular = (topo[pai] && /^[._]/.test(f.name)) || (pasta && pai === PASTA_RAIZ_ID && /^(avaliacoes|logs)$/i.test(f.name));
        if (pular) return;
        itens.push({ id: f.id, nome: f.name, pasta: pasta, pai: pai, modificado: f.modifiedTime || null, md5: f.md5Checksum || null, tamanho: f.size ? Number(f.size) : null });
        if (pasta) fila.push(f.id);
      });
      pagina = r.nextPageToken || '';
    } while (pagina);
  }
  return json_({ ok: true, itens: itens });
}

function dentroDaRaiz_(id) {
  if (id === PASTA_RAIZ_ID) return true;
  let atual = [DriveApp.getFolderById(id)];
  for (let nivel = 0; nivel < 12 && atual.length; nivel++) {
    const proximos = [];
    for (let i = 0; i < atual.length; i++) {
      const pais = atual[i].getParents();
      while (pais.hasNext()) { const p = pais.next(); if (p.getId() === PASTA_RAIZ_ID) return true; proximos.push(p); }
    }
    atual = proximos;
  }
  return false;
}

function md5Drive_(id) {
  const r = UrlFetchApp.fetch('https://www.googleapis.com/drive/v3/files/' + id + '?fields=md5Checksum&supportsAllDrives=true', {
    headers: { Authorization: 'Bearer ' + ScriptApp.getOAuthToken() }, muteHttpExceptions: true
  });
  try { return JSON.parse(r.getContentText()).md5Checksum || ''; } catch (e) { return ''; }
}

/**
 * Rode UMA vez pelo editor (escolha "autorizar" e clique em Executar)
 * para o Google pedir as permissões de envio e listagem dos jogos.
 */
function autorizar() {
  UrlFetchApp.fetch('https://www.googleapis.com/drive/v3/about?fields=user', { headers: { Authorization: 'Bearer ' + ScriptApp.getOAuthToken() } });
  DriveApp.getFolderById(PASTA_RAIZ_ID).getName();
  Logger.log('Tudo autorizado.');
}

// ---------- auxiliares ----------

function lerLinhas_(nomePasta, aoLer) {
  const maquinas = subpasta_(raiz_(), nomePasta).getFolders();
  while (maquinas.hasNext()) {
    const arquivos = maquinas.next().getFiles();
    while (arquivos.hasNext()) {
      arquivos.next().getBlob().getDataAsString('UTF-8').split('\n').forEach(function (linha) {
        if (!linha.trim()) return;
        try { aoLer(JSON.parse(linha)); } catch (e) { /* linha ruim */ }
      });
    }
  }
}

function capa_(capas, jogo, capa) {
  const chave = jogo + '|' + capa;
  if (!capas[chave]) capas[chave] = { jogo: jogo, capa: capa, vistos: 0, jogados: 0 };
  return capas[chave];
}

/** Em _antigos fica só as últimas `manter` versões de cada jogo (o resto vai para a lixeira do Drive). */
function limparAntigos_(jogo, manter) {
  const pasta = subpasta_(raiz_(), '_antigos');
  const padrao = new RegExp('^' + jogo.replace(/[.*+?^${}()|[\]\\]/g, '\\$&') + ' \\d{4}-\\d{2}-\\d{2} \\d{2}\\.\\d{2}$');
  const versoes = [];
  const it = pasta.getFolders();
  while (it.hasNext()) {
    const f = it.next();
    if (padrao.test(f.getName())) versoes.push(f);
  }
  versoes.sort(function (a, b) { return b.getName() < a.getName() ? -1 : 1; }); // mais nova primeiro (data no nome)
  versoes.slice(manter).forEach(function (f) { f.setTrashed(true); });
}

// ===== AVALIAR PELO CELULAR (QR code na janela de avaliação do hub) =====
// Atenção: 'c' e 'sid' são nomes reservados pelo Google nas URLs do script (dão 'Página não encontrada').

function assinar_(texto) {
  return Utilities.computeHmacSha256Signature(texto, TOKEN, Utilities.Charset.UTF_8).map(function (b) { return ('0' + (b & 255).toString(16)).slice(-2); }).join('').slice(0, 24);
}

function linkValido_(p) {
  const texto = [p.j, p.m, p.e, p.cr].join('|');
  return p.j && p.m && Number(p.e) * 1000 > Date.now() && assinar_(texto) === String(p.s || '');
}

function paginaCelular_(p) {
  const esc = function (t) { return String(t || '').replace(/[&<>"']/g, function (c) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]; }); };
  const estilo = '<style>*{box-sizing:border-box}html,body{overflow-x:hidden}body{margin:0;background:#070B0F;color:#E4F6FC;font:16px Segoe UI,Roboto,Arial,sans-serif;padding:22px}'
    + 'h1{margin:0 0 4px;font-size:28px}.sub{color:#16C6F2;font-size:14px;margin-bottom:20px}.crit{border-bottom:1px solid #1C313C;padding:12px 0}'
    + '.crit b{display:block;margin-bottom:8px}.est{display:flex;gap:6px}.est button{flex:1;font-size:30px;background:none;border:0;color:#486371;padding:4px 0}'
    + '.est button.on{color:#16C6F2}textarea{width:100%;box-sizing:border-box;background:#0D151B;color:#E4F6FC;border:1px solid #1C313C;border-radius:4px;padding:10px;font:inherit;min-height:90px;margin-top:16px}'
    + '#enviar{width:100%;margin-top:18px;background:#16C6F2;color:#070B0F;border:0;border-radius:4px;padding:16px;font-size:18px;font-weight:700}'
    + '#enviar:disabled{background:#13212A;color:#486371}.ok{text-align:center;margin-top:30vh;font-size:22px}</style>';
  const topo = '<!DOCTYPE html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">' + estilo + '</head><body>';
  if (!linkValido_(p)) {
    return HtmlService.createHtmlOutput(topo + '<div class="ok">Este QR code expirou.<br><small>Abra a avaliação de novo no hub.</small></div></body></html>')
      .addMetaTag('viewport', 'width=device-width, initial-scale=1');
  }
  const criterios = String(p.cr || 'Nota').split(',').filter(String);
  let campos = '';
  criterios.forEach(function (c, i) {
    campos += '<div class="crit"><b>' + esc(c) + '</b><div class="est" data-i="' + i + '">'
      + [1, 2, 3, 4, 5].map(function (n) { return '<button type="button" data-n="' + n + '">★</button>'; }).join('') + '</div></div>';
  });
  const dados = JSON.stringify({ j: p.j, m: p.m, e: p.e, cr: p.cr, s: p.s }).replace(/</g, '\\u003c');
  const html = topo + '<div id="form"><div class="sub">avalie pelo celular</div><h1>' + esc(p.j) + '</h1>' + campos
    + '<textarea id="com" placeholder="comentário (opcional)"></textarea><button id="enviar" disabled>ENVIAR AVALIAÇÃO</button></div>'
    + '<script>const D=' + dados + ';const notas=' + JSON.stringify(criterios.map(function () { return 0; })) + ';'
    + 'document.querySelectorAll(".est").forEach(function(g){g.addEventListener("click",function(ev){const n=+ev.target.dataset.n;if(!n)return;'
    + 'notas[+g.dataset.i]=n*2;g.querySelectorAll("button").forEach(function(b){b.classList.toggle("on",+b.dataset.n<=n)});'
    + 'document.getElementById("enviar").disabled=!notas.some(function(x){return x>0})})});'
    + 'document.getElementById("enviar").onclick=function(){this.disabled=true;this.textContent="enviando...";'
    + 'google.script.run.withSuccessHandler(function(r){document.body.innerHTML=r.ok?"<div class=ok>Valeu! Sua avaliação foi registrada.</div>":"<div class=ok>"+r.erro+"</div>"})'
    + '.withFailureHandler(function(){document.getElementById("enviar").disabled=false;document.getElementById("enviar").textContent="tentar de novo"})'
    + '.salvarAvaliacaoCelular(Object.assign({notas:notas,comentario:document.getElementById("com").value},D))};</script></body></html>';
  return HtmlService.createHtmlOutput(html).setTitle('Avaliar ' + p.j).addMetaTag('viewport', 'width=device-width, initial-scale=1');
}

/** Chamada pela página do celular (google.script.run). Grava no mesmo formato das avaliações do hub. */
function salvarAvaliacaoCelular(d) {
  if (!linkValido_(d)) return { ok: false, erro: 'Este QR code expirou. Abra a avaliação de novo no hub.' };
  const criterios = String(d.cr || 'Nota').split(',').filter(String);
  const notas = (d.notas || []).map(function (n) { return Math.max(0, Math.min(10, Number(n) || 0)); });
  if (!notas.some(function (n) { return n > 0; })) return { ok: false, erro: 'Dê pelo menos uma nota.' };
  const avaliacao = {
    id: Utilities.getUuid().replace(/-/g, ''),
    nomeGame: String(d.j), dataAvaliacao: new Date().toISOString(), comentario: String(d.comentario || '').slice(0, 2000),
    criterios: criterios.map(function (c, i) { return { nomeCriterio: c, nota: notas[i] || 0 }; }),
    maquina: String(d.m), versao: String(d.v || ''), sugeridaAposJogar: false, celular: true
  };
  const trava = LockService.getScriptLock();
  trava.waitLock(30000);
  try {
    const pasta = subpasta_(subpasta_(raiz_(), 'avaliacoes'), limparNome_(d.m));
    pasta.createFile('celular-' + Date.now() + '-' + avaliacao.id.slice(0, 6) + '.jsonl', JSON.stringify(avaliacao) + '\n', 'application/json');
  } finally {
    trava.releaseLock();
  }
  return { ok: true };
}

function planilhaResumo_() {
  const nome = 'Resumo para os devs';
  const existentes = raiz_().getFilesByName(nome);
  if (existentes.hasNext()) return SpreadsheetApp.open(existentes.next());
  const nova = SpreadsheetApp.create(nome);
  DriveApp.getFileById(nova.getId()).moveTo(raiz_());
  return nova;
}

function escreverAba_(planilha, nome, linhas) {
  const aba = planilha.getSheetByName(nome) || planilha.insertSheet(nome);
  aba.clear();
  aba.getRange(1, 1, linhas.length, linhas[0].length).setValues(linhas);
  aba.getRange(1, 1, 1, linhas[0].length).setFontWeight('bold').setBackground('#16C6F2').setFontColor('#070B0F');
  aba.setFrozenRows(1);
  const padrao = planilha.getSheetByName('Página1') || planilha.getSheetByName('Sheet1');
  if (padrao && planilha.getSheets().length > 1) planilha.deleteSheet(padrao);
}

function raiz_() { return DriveApp.getFolderById(PASTA_RAIZ_ID); }

function subpasta_(pai, nome) {
  const it = pai.getFoldersByName(nome);
  return it.hasNext() ? it.next() : pai.createFolder(nome);
}

function limparNome_(texto) { return String(texto || '').replace(/[^\w.\-]/g, '_').slice(0, 120); }

function json_(obj) { return ContentService.createTextOutput(JSON.stringify(obj)).setMimeType(ContentService.MimeType.JSON); }
