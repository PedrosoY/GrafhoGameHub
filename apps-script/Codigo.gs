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
const PASTA_RAIZ_ID = CONFIG_.getProperty('PASTA_RAIZ_ID') || 'COLE_AQUI_O_ID_DA_PASTA_DO_DRIVE';
const TOKEN = CONFIG_.getProperty('TOKEN') || 'TROQUE_POR_UM_TEXTO_SECRETO';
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
  if (p.token !== TOKEN) return json_({ ok: false, erro: 'token inválido' });

  if (p.acao === 'listar') return listar_(p.pasta);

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
