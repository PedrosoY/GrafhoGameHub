using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using GrafhoGameHub.Model;

namespace GrafhoGameHub.Service.Dados {
    public record ResultadoEnvioDados(int LotesEnviados, int AvaliacoesRecebidas, string? Erro);

    // =====================================================
    // CONVERSA COM O APPS SCRIPT (apps-script/Codigo.gs)
    //
    // O script roda com a conta dona da pasta e grava em:
    //   <pasta do Drive>/avaliacoes/<maquina>/<lote>.jsonl
    //   <pasta do Drive>/logs/<maquina>/<lote>.jsonl
    // As máquinas não precisam de login nem de chave.
    // =====================================================
    public class NuvemDadosService {
        private static readonly HttpClient Http = RedeService.CriarCliente(TimeSpan.FromSeconds(90));
        private static readonly SemaphoreSlim UmPorVez = new SemaphoreSlim(1, 1);

        private readonly string _url;
        private readonly string _token;

        public NuvemDadosService(string? url = null, string? token = null) {
            Segredos segredos = SegredosService.Carregar();
            _url = url ?? segredos.ScriptUrl;
            _token = token ?? segredos.ScriptToken;
        }

        public bool Configurado => !string.IsNullOrWhiteSpace(_url);

        public static string ArquivoAvaliacoesRede => Path.Combine(FilaEnvio.Pasta, "avaliacoes-rede.json");
        private static string ArquivoMarcador => Path.Combine(FilaEnvio.Pasta, "avaliacoes-rede-desde.txt");

        // Envia lotes pendentes e baixa avaliações novas das outras máquinas.
        public async Task<ResultadoEnvioDados> SincronizarAsync(IProgress<string>? progresso, CancellationToken ct) {
            if (!Configurado) {
                return new ResultadoEnvioDados(0, 0, "script de dados não configurado");
            }

            await UmPorVez.WaitAsync(ct);

            try {
                int enviados = 0;

                foreach (var (tipo, pasta) in new[] { ("avaliacoes", "avaliacoes"), ("eventos", "logs") }) {
                    foreach (string lote in FilaEnvio.PrepararLotes(tipo)) {
                        progresso?.Report($"Enviando {pasta}");
                        await EnviarLoteAsync(pasta, lote, ct);
                        FilaEnvio.MarcarEnviado(lote);
                        enviados++;
                    }
                }

                progresso?.Report("Baixando avaliações das outras máquinas");
                int recebidas = await BaixarAvaliacoesAsync(ct);

                progresso?.Report("Baixando o resumo de jogadas");
                await BaixarResumoAsync(ct);

                return new ResultadoEnvioDados(enviados, recebidas, null);
            } catch (Exception ex) when (ex is not OperationCanceledException) {
                return new ResultadoEnvioDados(0, 0, ex.GetBaseException().Message);
            } finally {
                UmPorVez.Release();
            }
        }

        private async Task EnviarLoteAsync(string pasta, string lote, CancellationToken ct) {
            var corpo = new {
                token = _token,
                acao = "gravar",
                pasta,
                maquina = MaquinaService.Identificador,
                nome = Path.GetFileName(lote),
                conteudo = await File.ReadAllTextAsync(lote, ct)
            };

            using HttpResponseMessage resposta = await Http.PostAsJsonAsync(_url, corpo, ct);
            resposta.EnsureSuccessStatusCode();

            RespostaScript? r = await LerRespostaAsync(resposta, ct);
            if (r?.Ok != true) {
                throw new IOException("O script recusou o envio: " + (r?.Erro ?? "resposta inválida"));
            }
        }

        private async Task<int> BaixarAvaliacoesAsync(CancellationToken ct) {
            long desde = File.Exists(ArquivoMarcador) && long.TryParse(File.ReadAllText(ArquivoMarcador), out long d) ? d : 0;

            Dictionary<string, Avaliacao> todas = LerAvaliacoesRede().ToDictionary(a => a.Id);
            int novas = 0;
            bool mais;

            do {
                string url = $"{_url}{(_url.Contains('?') ? '&' : '?')}acao=avaliacoes&desde={desde}&token={Uri.EscapeDataString(_token)}";

                using HttpResponseMessage resposta = await Http.GetAsync(url, ct);
                resposta.EnsureSuccessStatusCode();

                RespostaScript r = await LerRespostaAsync(resposta, ct)
                                   ?? throw new IOException("resposta inválida do script");

                if (!r.Ok) {
                    throw new IOException(r.Erro ?? "erro no script");
                }

                foreach (ArquivoScript arquivo in r.Arquivos ?? new()) {
                    foreach (string linha in arquivo.Conteudo.Split('\n', StringSplitOptions.RemoveEmptyEntries)) {
                        try {
                            Avaliacao? a = JsonSerializer.Deserialize<Avaliacao>(linha, FilaEnvio.Json);
                            if (a != null && !string.IsNullOrWhiteSpace(a.Id) && todas.TryAdd(a.Id, a)) {
                                novas++;
                            }
                        } catch {
                            // linha corrompida: ignora só ela
                        }
                    }

                    desde = Math.Max(desde, arquivo.Criado);
                }

                mais = r.Mais && (r.Arquivos?.Count ?? 0) > 0;
            } while (mais);

            string temporario = ArquivoAvaliacoesRede + ".tmp";
            Directory.CreateDirectory(FilaEnvio.Pasta);
            await File.WriteAllTextAsync(temporario, JsonSerializer.Serialize(todas.Values, FilaEnvio.Json), ct);
            File.Move(temporario, ArquivoAvaliacoesRede, overwrite: true);
            await File.WriteAllTextAsync(ArquivoMarcador, desde.ToString(), ct);

            return novas;
        }

        // Jogadas de todas as máquinas (para "Mais jogados"). Script antigo sem "resumo": fica sem, sem erro.
        private async Task BaixarResumoAsync(CancellationToken ct) {
            try {
                string url = $"{_url}{(_url.Contains('?') ? '&' : '?')}acao=resumo&token={Uri.EscapeDataString(_token)}";
                using HttpResponseMessage resposta = await Http.GetAsync(url, ct);
                string texto = await resposta.Content.ReadAsStringAsync(ct);
                using JsonDocument doc = JsonDocument.Parse(texto);
                if (doc.RootElement.TryGetProperty("ok", out JsonElement ok) && ok.GetBoolean() && doc.RootElement.TryGetProperty("jogos", out _)) {
                    Directory.CreateDirectory(FilaEnvio.Pasta);
                    File.WriteAllText(RankingService.ArquivoResumoRede, texto);
                }
            } catch (Exception ex) when (ex is not OperationCanceledException) {
            }
        }

        public static List<Avaliacao> LerAvaliacoesRede() {
            try {
                if (File.Exists(ArquivoAvaliacoesRede)) {
                    return JsonSerializer.Deserialize<List<Avaliacao>>(File.ReadAllText(ArquivoAvaliacoesRede), FilaEnvio.Json)
                           ?? new();
                }
            } catch {
            }

            return new();
        }

        private static async Task<RespostaScript?> LerRespostaAsync(HttpResponseMessage resposta, CancellationToken ct) {
            string texto = await resposta.Content.ReadAsStringAsync(ct);

            try {
                return JsonSerializer.Deserialize<RespostaScript>(texto, FilaEnvio.Json);
            } catch (JsonException) {
                // Proxy da faculdade às vezes devolve uma página HTML de bloqueio.
                throw new IOException("A rede devolveu uma página em vez dos dados (proxy bloqueando?)");
            }
        }

        private class RespostaScript {
            public bool Ok { get; set; }
            public string? Erro { get; set; }
            public bool Mais { get; set; }
            public List<ArquivoScript>? Arquivos { get; set; }
        }

        private class ArquivoScript {
            public string Nome { get; set; } = string.Empty;
            public long Criado { get; set; }
            public string Conteudo { get; set; } = string.Empty;
        }
    }
}
