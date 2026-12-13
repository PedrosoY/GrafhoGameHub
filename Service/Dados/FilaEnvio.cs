using System.IO;
using System.Text;
using System.Text.Json;

namespace GrafhoGameHub.Service.Dados {
    // =====================================================
    // FILA DE ENVIO (funciona sem internet)
    //
    // Cada registro é uma linha JSON em "<tipo>-pendentes.jsonl".
    // Na hora de enviar, o arquivo vira um lote com nome único
    // (data + GUID). O lote só sai da pasta "enviando" depois
    // que o Drive confirmou. Se cair a internet no meio, o mesmo
    // lote (mesmo nome) é reenviado e o script ignora repetidos.
    // =====================================================
    public static class FilaEnvio {
        private static readonly object Trava = new object();

        public static readonly JsonSerializerOptions Json = new JsonSerializerOptions {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        public static string Pasta => Path.Combine(SegredosService.PastaDados, "dados");
        private static string PastaEnviando => Path.Combine(Pasta, "enviando");
        private static string PastaEnviados => Path.Combine(Pasta, "enviados");

        public static void Adicionar<T>(string tipo, T registro) {
            string linha = JsonSerializer.Serialize(registro, Json);

            lock (Trava) {
                Directory.CreateDirectory(Pasta);
                File.AppendAllText(Path.Combine(Pasta, $"{tipo}-pendentes.jsonl"), linha + "\n", Encoding.UTF8);
            }
        }

        public static int ContarPendentes(string tipo) {
            lock (Trava) {
                int total = 0;
                string pendentes = Path.Combine(Pasta, $"{tipo}-pendentes.jsonl");

                if (File.Exists(pendentes)) {
                    total += File.ReadLines(pendentes).Count(l => l.Length > 0);
                }

                if (Directory.Exists(PastaEnviando)) {
                    total += Directory.GetFiles(PastaEnviando, $"{tipo}_*.jsonl")
                        .Sum(f => File.ReadLines(f).Count(l => l.Length > 0));
                }

                return total;
            }
        }

        // Fecha o que está pendente num lote e devolve todos os lotes a enviar.
        public static List<string> PrepararLotes(string tipo) {
            lock (Trava) {
                Directory.CreateDirectory(PastaEnviando);
                string pendentes = Path.Combine(Pasta, $"{tipo}-pendentes.jsonl");

                if (File.Exists(pendentes) && new FileInfo(pendentes).Length > 0) {
                    string nome = $"{tipo}_{DateTime.UtcNow:yyyyMMdd-HHmmss}_{Guid.NewGuid():N}.jsonl";
                    File.Move(pendentes, Path.Combine(PastaEnviando, nome));
                }

                return Directory.GetFiles(PastaEnviando, $"{tipo}_*.jsonl").OrderBy(f => f).ToList();
            }
        }

        public static void MarcarEnviado(string lote) {
            lock (Trava) {
                Directory.CreateDirectory(PastaEnviados);
                File.Move(lote, Path.Combine(PastaEnviados, Path.GetFileName(lote)), overwrite: true);

                // Guarda só os últimos 30 dias de lotes já enviados.
                foreach (string antigo in Directory.GetFiles(PastaEnviados)) {
                    if (File.GetLastWriteTimeUtc(antigo) < DateTime.UtcNow.AddDays(-30)) {
                        try { File.Delete(antigo); } catch { }
                    }
                }
            }
        }
    }
}
