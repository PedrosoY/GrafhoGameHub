using System.ComponentModel;
using System.IO;

namespace GrafhoGameHub.Model {
    public class Game : INotifyPropertyChanged {
        public string NomeGame { get; set; } = string.Empty;

        public string PastaGame { get; set; } = string.Empty;

        public string ExecutavelGame { get; set; } = string.Empty;

        // Jogo de navegador (.html): abre dentro do hub, em tela cheia.
        public bool EhJogoNavegador =>
            ExecutavelGame.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ||
            ExecutavelGame.EndsWith(".htm", StringComparison.OrdinalIgnoreCase);

        private string? _iconeGame;

        // Capa mostrada agora (no teste A/B muda a cada rodada).
        public string? IconeGame {
            get => _iconeGame;
            set {
                if (_iconeGame == value) {
                    return;
                }

                _iconeGame = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IconeGame)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CapaNome)));
            }
        }

        // Nome do arquivo da capa (vai nos logs do teste A/B).
        public string? CapaNome => IconeGame == null ? null : Path.GetFileName(IconeGame);

        public List<string> CapasVariantes { get; set; } = new List<string>();

        public bool TemTesteAB => CapasVariantes.Count >= 2;

        // Gameplays para o modo de espera (pasta "videos" do jogo).
        public List<string> VideosGame { get; set; } = new List<string>();

        // QR code da janela de avaliação (jogo.ini: LinkQr / TextoQr). Vazio = padrão das configurações.
        public string LinkQr { get; set; } = string.Empty;
        public string TextoQr { get; set; } = string.Empty;

        public string HtmlGame { get; set; } = string.Empty;

        public string ConteudoHtmlGame { get; set; } = string.Empty;
        public string SiteGame { get; set; } = string.Empty;

        public List<string> GenerosGame { get; set; } = new List<string>();
        public List<CriterioAvaliacao> CriteriosAvaliacao { get; set; } = new List<CriterioAvaliacao>();
        public IEnumerable<string> GenerosExibidos => GenerosGame.Take(2);

        // Para jogos sem capa: "Robo Out" -> "RO", "kingJester" -> "KI"
        public string Iniciais {
            get {
                string[] partes = NomeGame.Split(new[] { ' ', '_', '-' }, StringSplitOptions.RemoveEmptyEntries);
                string texto = partes.Length >= 2
                    ? $"{partes[0][0]}{partes[1][0]}"
                    : NomeGame[..Math.Min(2, NomeGame.Length)];
                return texto.ToUpperInvariant();
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
