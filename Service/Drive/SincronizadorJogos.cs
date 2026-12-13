using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using SharpCompress.Archives;
using SharpCompress.Common;

namespace GrafhoGameHub.Service.Drive {
    public record StatusSincronizacao(string Texto, double? Porcentagem, string? Jogo = null);

    public record ResultadoSincronizacao(
        int JogosNoDrive,
        int ArquivosBaixados,
        int ArquivosRemovidos,
        List<string> Erros);

    // O que já foi baixado de cada jogo (para não baixar de novo
    // e para saber quais arquivos vieram do Drive).
    public class EstadoJogoDrive {
        public string Origem { get; set; } = "pasta"; // "pasta" ou "arquivo"
        public string? AssinaturaArquivo { get; set; }
        public Dictionary<string, string> Arquivos { get; set; } =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    // =====================================================
    // SINCRONIZA A PASTA DO DRIVE COM A PASTA LOCAL
    //
    // Regras:
    //  - cada pasta do Drive é um jogo; .zip/.rar/.7z também;
    //  - pasta e compactado com o mesmo nome: vale o mais
    //    recente; na dúvida, a pasta;
    //  - jogos que só existem na máquina NÃO são apagados;
    //  - dentro de um jogo, só apagamos arquivos que vieram
    //    do Drive e saíram de lá.
    // =====================================================
    public class SincronizadorJogos {
        private static readonly string[] ExtensoesCompactadas = { ".zip", ".rar", ".7z" };

        private readonly IFonteDrive _fonte;
        private readonly string _pastaJogos;
        private readonly string _arquivoEstado;
        private Dictionary<string, EstadoJogoDrive> _estado = new(StringComparer.OrdinalIgnoreCase);

        // Enquanto devolver true (ex.: jogo rodando), a sincronização espera.
        public Func<bool>? Pausar { get; set; }

        // Jogos que esta máquina ainda vai ENVIAR: não baixa a versão do Drive por cima.
        public Func<string, bool>? Ignorar { get; set; }

        private async Task EsperarSePausadoAsync(CancellationToken ct) {
            while (Pausar?.Invoke() == true) {
                await Task.Delay(2000, ct);
            }
        }

        public SincronizadorJogos(IFonteDrive fonte, string pastaJogos, string? arquivoEstado = null) {
            _fonte = fonte;
            _pastaJogos = pastaJogos;
            _arquivoEstado = arquivoEstado ?? Path.Combine(SegredosService.PastaDados, "sincronizacao.json");
        }

        public static IFonteDrive? CriarFontePadrao() {
            Segredos segredos = SegredosService.Carregar();
            string? contaServico = SegredosService.LerContaServicoJson();

            if (!string.IsNullOrWhiteSpace(contaServico) || !string.IsNullOrWhiteSpace(segredos.DriveApiKey)) {
                return new FonteDriveApi(segredos.DriveApiKey, contaServico);
            }

            // Script de dados configurado: lista com md5 (detecta jogo atualizado sem chave de API).
            if (!string.IsNullOrWhiteSpace(segredos.ScriptUrl)) {
                return new FonteScript();
            }

            return new FontePublicaSemChave();
        }

        public async Task<ResultadoSincronizacao> SincronizarAsync(
            string pastaRaizId,
            IProgress<StatusSincronizacao>? progresso,
            CancellationToken ct) {

            Directory.CreateDirectory(_pastaJogos);
            CarregarEstado();

            progresso?.Report(new StatusSincronizacao("Procurando jogos no Drive", null));

            List<ItemDrive> itens = await _fonte.ListarAsync(pastaRaizId, ct);

            // Se a pasta tiver uma subpasta "Jogos", os jogos estão lá.
            ItemDrive? subpastaJogos = itens.FirstOrDefault(i =>
                i.EhPasta && i.Nome.Equals("Jogos", StringComparison.OrdinalIgnoreCase));

            if (subpastaJogos != null) {
                itens = await _fonte.ListarAsync(subpastaJogos.Id, ct);
            }

            // Monta a lista de jogos (pasta e/ou compactado por nome).
            Dictionary<string, (ItemDrive? Pasta, ItemDrive? Arquivo)> jogos =
                new(StringComparer.OrdinalIgnoreCase);

            foreach (ItemDrive item in itens) {
                // pastas do script de dados (avaliações/logs) não são jogos
                // e nem as pastas de envio em andamento (.enviando) ou versões antigas (_antigos)
                if (item.Nome.StartsWith('.') || item.Nome.StartsWith('_')
                    || (item.EhPasta && (item.Nome.Equals("avaliacoes", StringComparison.OrdinalIgnoreCase) || item.Nome.Equals("logs", StringComparison.OrdinalIgnoreCase)))) {
                    continue;
                }

                if (item.EhPasta) {
                    string nome = NomeSeguro(item.Nome);
                    jogos[nome] = (item, jogos.GetValueOrDefault(nome).Arquivo);
                } else if (ExtensoesCompactadas.Contains(Path.GetExtension(item.Nome), StringComparer.OrdinalIgnoreCase)) {
                    string nome = NomeSeguro(Path.GetFileNameWithoutExtension(item.Nome));
                    jogos[nome] = (jogos.GetValueOrDefault(nome).Pasta, item);
                }
            }

            int baixados = 0, removidos = 0, indice = 0;
            List<string> erros = new List<string>();

            foreach (var (nomeJogo, (pasta, arquivo)) in jogos.OrderBy(j => j.Key)) {
                indice++;
                ct.ThrowIfCancellationRequested();
                await EsperarSePausadoAsync(ct);

                string prefixo = $"{nomeJogo} ({indice}/{jogos.Count})";

                if (Ignorar?.Invoke(nomeJogo) == true) {
                    continue;
                }

                try {
                    List<(string Caminho, ItemDrive Item)>? arquivosPasta = null;

                    if (pasta != null) {
                        progresso?.Report(new StatusSincronizacao($"{prefixo}: verificando", null, nomeJogo));
                        arquivosPasta = await ListarRecursivoAsync(pasta, "", ct);
                    }

                    bool usarArquivo = arquivo != null && (pasta == null || CompactadoEhMaisRecente(arquivo, arquivosPasta!));

                    (int b, int r) = usarArquivo
                        ? await SincronizarCompactadoAsync(nomeJogo, arquivo!, prefixo, progresso, ct)
                        : await SincronizarPastaAsync(nomeJogo, arquivosPasta!, prefixo, progresso, ct);

                    baixados += b;
                    removidos += r;
                } catch (OperationCanceledException) {
                    throw;
                } catch (Exception ex) {
                    erros.Add($"{nomeJogo}: {ex.Message}");
                } finally {
                    SalvarEstado();
                }
            }

            progresso?.Report(new StatusSincronizacao(
                erros.Count == 0 ? "Jogos em dia" : $"Jogos atualizados com {erros.Count} erro(s)", 100));

            return new ResultadoSincronizacao(jogos.Count, baixados, removidos, erros);
        }

        // Compactado só ganha se for claramente mais novo que a pasta.
        private static bool CompactadoEhMaisRecente(ItemDrive arquivo, List<(string Caminho, ItemDrive Item)> arquivosPasta) {
            if (arquivo.Modificado == null) {
                return false;
            }

            DateTime? maisNovoDaPasta = arquivosPasta
                .Select(a => a.Item.Modificado)
                .Where(d => d != null)
                .DefaultIfEmpty(null)
                .Max();

            if (maisNovoDaPasta == null) {
                return arquivosPasta.Count == 0;
            }

            return arquivo.Modificado.Value > maisNovoDaPasta.Value.AddMinutes(2);
        }

        private async Task<List<(string Caminho, ItemDrive Item)>> ListarRecursivoAsync(
            ItemDrive pasta, string prefixo, CancellationToken ct) {

            List<(string, ItemDrive)> resultado = new();

            foreach (ItemDrive item in await _fonte.ListarAsync(pasta.Id, ct)) {
                string caminho = prefixo + NomeSeguro(item.Nome);

                if (item.EhPasta) {
                    // Símbolos de depuração do Unity: não precisam ir para a feira.
                    if (item.Nome.EndsWith("_DoNotShip", StringComparison.OrdinalIgnoreCase)) {
                        continue;
                    }

                    resultado.AddRange(await ListarRecursivoAsync(item, caminho + Path.DirectorySeparatorChar, ct));
                } else {
                    resultado.Add((caminho, item));
                }
            }

            return resultado;
        }

        // =================================================
        // JOGO EM PASTA: baixa só o que mudou
        // =================================================
        private async Task<(int, int)> SincronizarPastaAsync(
            string nomeJogo,
            List<(string Caminho, ItemDrive Item)> arquivosDrive,
            string prefixo,
            IProgress<StatusSincronizacao>? progresso,
            CancellationToken ct) {

            string pastaLocal = Path.Combine(_pastaJogos, nomeJogo);
            EstadoJogoDrive anterior = _estado.GetValueOrDefault(nomeJogo) ?? new EstadoJogoDrive();
            EstadoJogoDrive novo = new EstadoJogoDrive { Origem = "pasta" };

            // Mantém o que já estava certo.
            ConcurrentDictionary<string, string> registrados = new(StringComparer.OrdinalIgnoreCase);
            List<(string Caminho, ItemDrive Item)> paraBaixar = new();

            foreach (var (caminho, item) in arquivosDrive) {
                string local = Path.Combine(pastaLocal, caminho);

                if (File.Exists(local) && JaEstaAtualizado(local, item, anterior.Arquivos.GetValueOrDefault(caminho))) {
                    registrados[caminho] = item.Assinatura;
                } else {
                    paraBaixar.Add((caminho, item));
                }
            }

            int baixados = 0;

            if (paraBaixar.Count > 0) {
                long totalBytes = Math.Max(1, paraBaixar.Sum(a => a.Item.Tamanho ?? 1));
                long bytesFeitos = 0;

                await Parallel.ForEachAsync(paraBaixar, new ParallelOptions {
                    MaxDegreeOfParallelism = 4,
                    CancellationToken = ct
                }, async (a, token) => {
                    await EsperarSePausadoAsync(token);
                    string local = Path.Combine(pastaLocal, a.Caminho);
                    Directory.CreateDirectory(Path.GetDirectoryName(local)!);

                    string temporario = local + ".baixando";
                    await _fonte.BaixarAsync(a.Item, temporario, token);
                    File.Move(temporario, local, overwrite: true);

                    registrados[a.Caminho] = a.Item.Assinatura;
                    Interlocked.Increment(ref baixados);
                    long feitos = Interlocked.Add(ref bytesFeitos, a.Item.Tamanho ?? 1);

                    progresso?.Report(new StatusSincronizacao(
                        $"{prefixo}: baixando {baixados}/{paraBaixar.Count}",
                        feitos * 100.0 / totalBytes,
                        nomeJogo));
                });
            }

            foreach (var par in registrados) {
                novo.Arquivos[par.Key] = par.Value;
            }

            // Arquivos que vieram do Drive e saíram de lá.
            int removidos = RemoverArquivosQueSairam(pastaLocal, anterior, novo);

            _estado[nomeJogo] = novo;
            return (baixados, removidos);
        }

        private static bool JaEstaAtualizado(string local, ItemDrive item, string? assinaturaAnterior) {
            if (!item.TemMetadados) {
                return true; // sem chave: o que existe fica
            }

            if (assinaturaAnterior == item.Assinatura) {
                return true;
            }

            // Primeira vez (ou estado perdido): compara pelo conteúdo.
            if (item.Md5 != null && item.Tamanho != null && new FileInfo(local).Length == item.Tamanho) {
                using FileStream fluxo = File.OpenRead(local);
                string md5Local = Convert.ToHexStringLower(MD5.HashData(fluxo));
                return md5Local == item.Md5;
            }

            return false;
        }

        // =================================================
        // JOGO COMPACTADO (.zip/.rar/.7z)
        // =================================================
        private async Task<(int, int)> SincronizarCompactadoAsync(
            string nomeJogo,
            ItemDrive arquivo,
            string prefixo,
            IProgress<StatusSincronizacao>? progresso,
            CancellationToken ct) {

            string pastaLocal = Path.Combine(_pastaJogos, nomeJogo);
            EstadoJogoDrive anterior = _estado.GetValueOrDefault(nomeJogo) ?? new EstadoJogoDrive();

            bool atualizado =
                Directory.Exists(pastaLocal)
                && (!arquivo.TemMetadados
                    || (anterior.Origem == "arquivo" && anterior.AssinaturaArquivo == arquivo.Assinatura));

            if (atualizado) {
                return (0, 0);
            }

            string temporaria = Path.Combine(Path.GetTempPath(), "GrafhoHub_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporaria);

            try {
                progresso?.Report(new StatusSincronizacao($"{prefixo}: baixando {arquivo.Nome}", null, nomeJogo));

                string caminhoArquivo = Path.Combine(temporaria, NomeSeguro(arquivo.Nome));
                await _fonte.BaixarAsync(arquivo, caminhoArquivo, ct);

                progresso?.Report(new StatusSincronizacao($"{prefixo}: descompactando", null, nomeJogo));

                string extraido = Path.Combine(temporaria, "extraido");
                await Task.Run(() => Extrair(caminhoArquivo, extraido), ct);

                // Se tudo estiver dentro de uma única pasta, usa o conteúdo dela.
                string raiz = extraido;
                while (Directory.GetFiles(raiz).Length == 0 && Directory.GetDirectories(raiz).Length == 1) {
                    raiz = Directory.GetDirectories(raiz)[0];
                }

                EstadoJogoDrive novo = new EstadoJogoDrive {
                    Origem = "arquivo",
                    AssinaturaArquivo = arquivo.Assinatura
                };

                foreach (string origem in Directory.GetFiles(raiz, "*", SearchOption.AllDirectories)) {
                    string relativo = Path.GetRelativePath(raiz, origem);
                    string destino = Path.Combine(pastaLocal, relativo);
                    Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
                    File.Copy(origem, destino, overwrite: true);
                    novo.Arquivos[relativo] = "compactado";
                }

                int removidos = RemoverArquivosQueSairam(pastaLocal, anterior, novo);
                _estado[nomeJogo] = novo;

                return (1, removidos);
            } finally {
                try { Directory.Delete(temporaria, recursive: true); } catch { }
            }
        }

        private static void Extrair(string arquivo, string destino) {
            Directory.CreateDirectory(destino);
            string destinoCompleto = Path.GetFullPath(destino) + Path.DirectorySeparatorChar;

            using IArchive compactado = ArchiveFactory.OpenArchive(arquivo, new SharpCompress.Readers.ReaderOptions());

            foreach (IArchiveEntry entrada in compactado.Entries.Where(e => !e.IsDirectory)) {
                string alvo = Path.GetFullPath(Path.Combine(destino, entrada.Key ?? ""));

                // Proteção contra caminhos "../" dentro do compactado.
                if (!alvo.StartsWith(destinoCompleto, StringComparison.OrdinalIgnoreCase)) {
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(alvo)!);
                entrada.WriteToFile(alvo, new ExtractionOptions { Overwrite = true });
            }
        }

        private static int RemoverArquivosQueSairam(string pastaLocal, EstadoJogoDrive anterior, EstadoJogoDrive novo) {
            int removidos = 0;

            foreach (string caminho in anterior.Arquivos.Keys) {
                if (novo.Arquivos.ContainsKey(caminho)) {
                    continue;
                }

                string local = Path.GetFullPath(Path.Combine(pastaLocal, caminho));

                if (!local.StartsWith(Path.GetFullPath(pastaLocal), StringComparison.OrdinalIgnoreCase)) {
                    continue;
                }

                try {
                    if (File.Exists(local)) {
                        File.Delete(local);
                        removidos++;
                    }
                } catch {
                    // Arquivo em uso: tenta de novo na próxima vez.
                    novo.Arquivos[caminho] = anterior.Arquivos[caminho];
                }
            }

            return removidos;
        }

        private static string NomeSeguro(string nome) {
            foreach (char c in Path.GetInvalidFileNameChars()) {
                nome = nome.Replace(c, '_');
            }

            nome = nome.Trim().TrimEnd('.');
            return nome is "" or "." or ".." ? "_" : nome;
        }

        private void CarregarEstado() {
            try {
                if (File.Exists(_arquivoEstado)) {
                    _estado = JsonSerializer.Deserialize<Dictionary<string, EstadoJogoDrive>>(
                                  File.ReadAllText(_arquivoEstado))
                              ?? new();
                    _estado = new Dictionary<string, EstadoJogoDrive>(_estado, StringComparer.OrdinalIgnoreCase);
                    return;
                }
            } catch {
            }

            _estado = new(StringComparer.OrdinalIgnoreCase);
        }

        private void SalvarEstado() {
            Directory.CreateDirectory(Path.GetDirectoryName(_arquivoEstado)!);
            string temporario = _arquivoEstado + ".tmp";
            File.WriteAllText(temporario, JsonSerializer.Serialize(_estado, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporario, _arquivoEstado, overwrite: true);
        }
    }
}
