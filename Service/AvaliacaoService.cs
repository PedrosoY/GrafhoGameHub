using System.IO;
using System.Text.Json;
using GrafhoGameHub.Model;
using GrafhoGameHub.Service.Dados;

namespace GrafhoGameHub.Service {
    public class AvaliacaoService {
        private readonly string _caminhoArquivo;
        private List<Avaliacao>? _cacheTodas;

        public AvaliacaoService(string pastaJogos) {
            _caminhoArquivo = Path.Combine(pastaJogos, "avaliacoes.json");
        }

        public void SalvarAvaliacao(Avaliacao avaliacao) {
            avaliacao.Maquina = MaquinaService.Identificador;
            avaliacao.Versao = TelemetriaService.Versao;

            // Primeiro a fila do Drive (se o disco local der problema, não se perde).
            FilaEnvio.Adicionar("avaliacoes", avaliacao);

            List<Avaliacao> avaliacoes = CarregarAvaliacoes();
            avaliacoes.Add(avaliacao);

            Directory.CreateDirectory(Path.GetDirectoryName(_caminhoArquivo)!);
            string temporario = _caminhoArquivo + ".tmp";
            File.WriteAllText(temporario, JsonSerializer.Serialize(avaliacoes, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporario, _caminhoArquivo, overwrite: true);

            _cacheTodas = null;
        }

        // Só as desta máquina.
        public List<Avaliacao> CarregarAvaliacoes() {
            if (!File.Exists(_caminhoArquivo)) {
                return new List<Avaliacao>();
            }

            try {
                string json = File.ReadAllText(_caminhoArquivo);
                return string.IsNullOrWhiteSpace(json)
                    ? new List<Avaliacao>()
                    : JsonSerializer.Deserialize<List<Avaliacao>>(json) ?? new List<Avaliacao>();
            } catch {
                return new List<Avaliacao>();
            }
        }

        // Desta máquina + de todas as outras (vindas do Drive), sem repetir.
        public List<Avaliacao> CarregarTodas() {
            if (_cacheTodas != null) {
                return _cacheTodas;
            }

            Dictionary<string, Avaliacao> porId = new Dictionary<string, Avaliacao>();

            foreach (Avaliacao a in NuvemDadosService.LerAvaliacoesRede().Concat(CarregarAvaliacoes())) {
                porId.TryAdd(a.Id, a);
            }

            _cacheTodas = porId.Values.ToList();
            return _cacheTodas;
        }

        public void InvalidarCache() => _cacheTodas = null;
    }
}
