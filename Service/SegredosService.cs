using System.IO;
using System.Reflection;
using System.Text.Json;

namespace GrafhoGameHub.Service {
    // =====================================================
    // SEGREDOS (chaves, senha mestre)
    //
    // Nunca ficam no repositório. Ordem de busca:
    //   1. %LocalAppData%\GrafhoGameHub\segredos.json  (por máquina)
    //   2. segredos.json ao lado do .exe
    //   3. segredos.json embutido no build (se existir na
    //      pasta do projeto na hora de publicar)
    // =====================================================
    public class Segredos {
        public string DrivePastaId { get; set; } = string.Empty;
        public string DriveApiKey { get; set; } = string.Empty;
        public string OAuthClientId { get; set; } = string.Empty;
        public string OAuthClientSecret { get; set; } = string.Empty;
        public string SenhaMestre { get; set; } = string.Empty;

        // Apps Script que grava avaliações e logs na pasta do Drive.
        public string ScriptUrl { get; set; } = string.Empty;
        public string ScriptToken { get; set; } = string.Empty;
    }

    public static class SegredosService {
        // GRAFHO_PASTA_DADOS só serve para testes (simular outra máquina).
        public static string PastaDados { get; } =
            Environment.GetEnvironmentVariable("GRAFHO_PASTA_DADOS") is { Length: > 0 } teste
                ? teste
                : Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "GrafhoGameHub");

        private static Segredos? _cache;

        public static Segredos Carregar() {
            if (_cache != null) {
                return _cache;
            }

            Segredos resultado = new Segredos();

            // Embutido primeiro; arquivos locais sobrescrevem campo a campo.
            Mesclar(resultado, LerEmbutido());
            Mesclar(resultado, LerArquivo(Path.Combine(AppContext.BaseDirectory, "segredos.json")));
            Mesclar(resultado, LerArquivo(Path.Combine(PastaDados, "segredos.json")));

            _cache = resultado;
            return resultado;
        }

        // Conta de serviço (opcional): para quando a pasta do Drive ficar restrita.
        public static string? LerContaServicoJson() {
            foreach (string caminho in new[] {
                Path.Combine(PastaDados, "conta-servico.json"),
                Path.Combine(AppContext.BaseDirectory, "conta-servico.json")
            }) {
                if (File.Exists(caminho)) {
                    return File.ReadAllText(caminho);
                }
            }

            using Stream? recurso = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("GrafhoGameHub.conta-servico.json");

            if (recurso == null) {
                return null;
            }

            using StreamReader leitor = new StreamReader(recurso);
            return leitor.ReadToEnd();
        }

        private static Segredos? LerEmbutido() {
            using Stream? recurso = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("GrafhoGameHub.segredos.json");

            if (recurso == null) {
                return null;
            }

            try {
                return JsonSerializer.Deserialize<Segredos>(recurso);
            } catch {
                return null;
            }
        }

        private static Segredos? LerArquivo(string caminho) {
            if (!File.Exists(caminho)) {
                return null;
            }

            try {
                return JsonSerializer.Deserialize<Segredos>(File.ReadAllText(caminho));
            } catch {
                return null;
            }
        }

        private static void Mesclar(Segredos destino, Segredos? origem) {
            if (origem == null) {
                return;
            }

            if (!string.IsNullOrWhiteSpace(origem.DrivePastaId)) destino.DrivePastaId = ExtrairIdPasta(origem.DrivePastaId);
            if (!string.IsNullOrWhiteSpace(origem.DriveApiKey)) destino.DriveApiKey = origem.DriveApiKey.Trim();
            if (!string.IsNullOrWhiteSpace(origem.OAuthClientId)) destino.OAuthClientId = origem.OAuthClientId.Trim();
            if (!string.IsNullOrWhiteSpace(origem.OAuthClientSecret)) destino.OAuthClientSecret = origem.OAuthClientSecret.Trim();
            if (!string.IsNullOrWhiteSpace(origem.SenhaMestre)) destino.SenhaMestre = origem.SenhaMestre;
            if (!string.IsNullOrWhiteSpace(origem.ScriptUrl)) destino.ScriptUrl = origem.ScriptUrl.Trim();
            if (!string.IsNullOrWhiteSpace(origem.ScriptToken)) destino.ScriptToken = origem.ScriptToken.Trim();
        }

        // Aceita o link inteiro da pasta ou só o ID.
        public static string ExtrairIdPasta(string texto) {
            texto = texto.Trim();

            int indice = texto.IndexOf("/folders/", StringComparison.OrdinalIgnoreCase);

            if (indice >= 0) {
                texto = texto[(indice + "/folders/".Length)..];
            }

            int fim = texto.IndexOfAny(new[] { '?', '/', '&', '#' });

            return fim >= 0 ? texto[..fim] : texto;
        }
    }
}
