using System.IO;
using System.Text.Json;
using System.Windows.Media;
using GrafhoGameHub.Model;

namespace GrafhoGameHub.Service {
    // Vídeos de gameplay no modo de espera.
    // Cada jogo pode ter vídeos (pasta "videos" ou "gameplay", ou arquivos de vídeo na pasta do jogo).
    // O vídeo roda inteiro; quanto mais longo, menor a chance de ser sorteado:
    //   imagem de capa = peso 1; vídeo de até 2 min = peso 1; acima disso, peso = 2 min / duração
    //   (vídeo de 5 h tem 150 vezes menos chance que um de 2 min).
    public static class VitrineVideos {
        public static readonly string[] Extensoes = { ".mp4", ".m4v", ".wmv", ".mov", ".avi" };
        public static readonly string[] Pastas = { "videos", "gameplay", "gameplays" };
        private const double SegundosPesoCheio = 120;

        private static string ArquivoCache => Path.Combine(SegredosService.PastaDados, "duracao-videos.json");
        private static Dictionary<string, double>? _cache;

        public static bool EhVideo(string arquivo) =>
            Extensoes.Contains(Path.GetExtension(arquivo), StringComparer.OrdinalIgnoreCase);

        public static List<string> Encontrar(string pastaDoJogo) {
            List<string> videos = new List<string>();
            foreach (string nome in Pastas) {
                string pasta = Path.Combine(pastaDoJogo, nome);
                if (Directory.Exists(pasta)) {
                    videos.AddRange(Directory.GetFiles(pasta, "*", SearchOption.AllDirectories).Where(EhVideo));
                }
            }
            videos.AddRange(Directory.GetFiles(pastaDoJogo).Where(EhVideo));
            return videos.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(v => v).ToList();
        }

        // Chave muda se o arquivo for trocado (tamanho ou data).
        private static string Chave(string arquivo) {
            FileInfo info = new FileInfo(arquivo);
            return $"{info.FullName.ToLowerInvariant()}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
        }

        private static Dictionary<string, double> Cache {
            get {
                if (_cache != null) return _cache;
                try {
                    _cache = JsonSerializer.Deserialize<Dictionary<string, double>>(File.ReadAllText(ArquivoCache)) ?? new();
                } catch {
                    _cache = new Dictionary<string, double>();
                }
                return _cache;
            }
        }

        public static double? Duracao(string arquivo) {
            try {
                return Cache.TryGetValue(Chave(arquivo), out double s) ? s : null;
            } catch {
                return null;
            }
        }

        // -1 = não abre (formato não suportado): nunca é sorteado.
        public static void GuardarDuracao(string arquivo, double segundos) {
            try {
                Cache[Chave(arquivo)] = segundos;
                File.WriteAllText(ArquivoCache, JsonSerializer.Serialize(Cache));
            } catch {
            }
        }

        // Peso no sorteio; 0 = não sorteia (duração ainda desconhecida ou vídeo com defeito).
        public static double Peso(string arquivo) {
            double? s = Duracao(arquivo);
            if (s is null or <= 0) return 0;
            return Math.Min(1, SegundosPesoCheio / s.Value);
        }

        // Mede a duração dos vídeos novos (abre sem som, lê o tempo e fecha). Roda na thread da tela.
        public static async Task MedirNovosAsync(IEnumerable<Game> jogos, CancellationToken ct) {
            foreach (string video in jogos.SelectMany(j => j.VideosGame).ToList()) {
                if (ct.IsCancellationRequested) return;
                if (!File.Exists(video) || Duracao(video) != null) continue;
                GuardarDuracao(video, await MedirAsync(video) ?? -1);
            }
        }

        private static async Task<double?> MedirAsync(string arquivo) {
            MediaPlayer player = new MediaPlayer { IsMuted = true };
            TaskCompletionSource<double?> fim = new TaskCompletionSource<double?>();
            player.MediaOpened += (_, _) => fim.TrySetResult(player.NaturalDuration.HasTimeSpan ? player.NaturalDuration.TimeSpan.TotalSeconds : null);
            player.MediaFailed += (_, _) => fim.TrySetResult(null);
            try {
                player.Open(new Uri(arquivo));
                Task pronto = await Task.WhenAny(fim.Task, Task.Delay(TimeSpan.FromSeconds(15)));
                return pronto == fim.Task ? fim.Task.Result : null;
            } finally {
                player.Close();
            }
        }

        // Sorteia o que entra na vitrine: a capa de um jogo (video = null) ou um vídeo.
        public static (Game jogo, string? video) Sortear(IReadOnlyList<Game> jogos) {
            List<(Game jogo, string? video, double peso)> itens = new();
            foreach (Game jogo in jogos) {
                itens.Add((jogo, null, 1));
                foreach (string video in jogo.VideosGame) {
                    double peso = Peso(video);
                    if (peso > 0) itens.Add((jogo, video, peso));
                }
            }

            double total = itens.Sum(i => i.peso);
            double sorteio = Random.Shared.NextDouble() * total;
            foreach (var item in itens) {
                sorteio -= item.peso;
                if (sorteio <= 0) return (item.jogo, item.video);
            }
            return (itens[^1].jogo, itens[^1].video);
        }
    }
}
