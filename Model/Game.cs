namespace GrafhoGameHub.Model {
    public class Game {
        public string NomeGame { get; set; } = string.Empty;

        public string PastaGame { get; set; } = string.Empty;

        public string ExecutavelGame { get; set; } = string.Empty;

        public string? IconeGame { get; set; }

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
    }
}