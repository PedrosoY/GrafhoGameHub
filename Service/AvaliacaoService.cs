using System.IO;
using System.Text.Json;
using GrafhoGameHub.Model;

namespace GrafhoGameHub.Service {
    public class AvaliacaoService {
        private readonly string caminhoArquivo;

        public AvaliacaoService(string pastaJogos) {
            caminhoArquivo =
                Path.Combine(
                    pastaJogos,
                    "avaliacoes.json"
                );
        }

        public void SalvarAvaliacao(Avaliacao avaliacao) {
            List<Avaliacao> avaliacoes =
                CarregarAvaliacoes();

            avaliacoes.Add(avaliacao);

            string json =
                JsonSerializer.Serialize(
                    avaliacoes,
                    new JsonSerializerOptions {
                        WriteIndented = true
                    }
                );

            File.WriteAllText(
                caminhoArquivo,
                json
            );
        }

        public List<Avaliacao> CarregarAvaliacoes() {
            if (!File.Exists(caminhoArquivo)) {
                return new List<Avaliacao>();
            }

            string json =
                File.ReadAllText(caminhoArquivo);

            if (string.IsNullOrWhiteSpace(json)) {
                return new List<Avaliacao>();
            }

            try {
                return JsonSerializer.Deserialize<List<Avaliacao>>(
                    json
                ) ?? new List<Avaliacao>();
            } catch {
                return new List<Avaliacao>();
            }
        }
    }
}