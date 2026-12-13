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

// ====== CONFIGURE AQUI ======
const PASTA_RAIZ_ID = 'COLE_AQUI_O_ID_DA_PASTA_DO_DRIVE';
const TOKEN = 'TROQUE_POR_UM_TEXTO_SECRETO'; // o mesmo do ScriptToken no segredos.json
// ============================

const PASTAS_PERMITIDAS = ['avaliacoes', 'logs'];
const MAX_ARQUIVOS_POR_RESPOSTA = 200;

function doPost(e) {
  try {
    const req = JSON.parse(e.postData.contents);
    if (req.token !== TOKEN) return json_({ ok: false, erro: 'token inválido' });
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
  aba.getRange(1, 1, 1, linhas[0].length).setFontWeight('bold').setBackground('#FF5A2B').setFontColor('#111214');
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
