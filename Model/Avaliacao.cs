namespace GrafhoGameHub.Model {
    public class Avaliacao {
        public string NomeGame { get; set; } =
            string.Empty;

        public DateTime DataAvaliacao { get; set; }

        public string Comentario { get; set; } = string.Empty;

        public List<CriterioAvaliacao> Criterios { get; set; } =
            new List<CriterioAvaliacao>();
    }
}