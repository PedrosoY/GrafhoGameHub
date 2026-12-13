using System.IO;
using System.Text.Json;
using GrafhoGameHub.Model;

namespace GrafhoGameHub.Service.Dados {
    // Quantas vezes cada jogo foi jogado e a nota média, para "Mais jogados" / "Mais bem avaliados".
    // Jogadas: o resumo de todas as máquinas (vem do script) ou, sem ele, as desta máquina.
    public static class RankingService {
        public static string ArquivoResumoRede => Path.Combine(FilaEnvio.Pasta, "resumo-rede.json");

        public static Dictionary<string, int> Jogadas() {
            Dictionary<string, int> locais = JogadasLocais();
            Dictionary<string, int> total = new(StringComparer.OrdinalIgnoreCase);

            try {
                if (File.Exists(ArquivoResumoRede)) {
                    using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(ArquivoResumoRede));
                    if (doc.RootElement.TryGetProperty("jogos", out JsonElement jogos)) {
                        foreach (JsonProperty j in jogos.EnumerateObject()) {
                            if (j.Value.TryGetProperty("sessoes", out JsonElement s) && s.TryGetInt32(out int n)) {
                                total[j.Name] = n;
                            }
                        }
                    }
                }
            } catch {
            }

            // o resumo da rede pode estar atrasado: vale o maior número
            foreach ((string jogo, int n) in locais) {
                total[jogo] = Math.Max(total.GetValueOrDefault(jogo), n);
            }
            return total;
        }

        private static Dictionary<string, int> JogadasLocais() {
            Dictionary<string, int> contagem = new(StringComparer.OrdinalIgnoreCase);
            try {
                if (!Directory.Exists(FilaEnvio.Pasta)) return contagem;
                foreach (string arquivo in Directory.GetFiles(FilaEnvio.Pasta, "eventos*.jsonl", SearchOption.AllDirectories)) {
                    foreach (string linha in File.ReadLines(arquivo)) {
                        if (!linha.Contains("\"Sessao de jogo\"")) continue;
                        try {
                            using JsonDocument ev = JsonDocument.Parse(linha);
                            if (ev.RootElement.TryGetProperty("jogo", out JsonElement j) && j.GetString() is string nome) {
                                contagem[nome] = contagem.GetValueOrDefault(nome) + 1;
                            }
                        } catch (JsonException) {
                        }
                    }
                }
            } catch {
            }
            return contagem;
        }

        public static Dictionary<string, double> Notas(IEnumerable<Avaliacao> avaliacoes) =>
            avaliacoes
                .GroupBy(a => a.NomeGame, StringComparer.OrdinalIgnoreCase)
                .Select(g => (g.Key, notas: g.SelectMany(a => a.Criterios).Where(c => c.Nota > 0).Select(c => c.Nota).ToList()))
                .Where(x => x.notas.Count > 0)
                .ToDictionary(x => x.Key, x => x.notas.Average(), StringComparer.OrdinalIgnoreCase);
    }
}
