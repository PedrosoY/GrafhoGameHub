using System.IO;
using System.Text.Json;

namespace GrafhoGameHub.Service {
    // =====================================================
    // IDENTIDADE DA MÁQUINA
    // Nome do Windows + um ID aleatório criado na primeira
    // vez. Duas máquinas com o mesmo nome não se confundem.
    // =====================================================
    public static class MaquinaService {
        private class Dados {
            public string InstalacaoId { get; set; } = Guid.NewGuid().ToString("N");
        }

        private static readonly Lazy<string> _instalacaoId = new Lazy<string>(() => {
            string arquivo = Path.Combine(SegredosService.PastaDados, "maquina.json");

            try {
                if (File.Exists(arquivo)) {
                    Dados? lido = JsonSerializer.Deserialize<Dados>(File.ReadAllText(arquivo));
                    if (lido != null && Guid.TryParse(lido.InstalacaoId, out _)) {
                        return lido.InstalacaoId;
                    }
                }
            } catch {
            }

            Dados novo = new Dados();
            Directory.CreateDirectory(SegredosService.PastaDados);
            File.WriteAllText(arquivo, JsonSerializer.Serialize(novo));
            return novo.InstalacaoId;
        });

        public static string Nome => Environment.MachineName;
        public static string InstalacaoId => _instalacaoId.Value;

        // Usado como nome de pasta no Drive: "LAB3-PC07-1a2b3c4d"
        public static string Identificador => $"{Nome}-{InstalacaoId[..8]}";
    }
}
