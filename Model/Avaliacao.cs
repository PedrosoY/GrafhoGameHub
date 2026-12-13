namespace GrafhoGameHub.Model {
    public class Avaliacao {
        // Id único: a mesma avaliação nunca conta duas vezes,
        // mesmo que seja enviada de novo depois de uma queda de internet.
        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        public string NomeGame { get; set; } = string.Empty;

        public DateTime DataAvaliacao { get; set; }

        public string Comentario { get; set; } = string.Empty;

        public List<CriterioAvaliacao> Criterios { get; set; } = new List<CriterioAvaliacao>();

        public string Maquina { get; set; } = string.Empty;
        public string Versao { get; set; } = string.Empty;
        public string? Capa { get; set; }
        public bool SugeridaAposJogar { get; set; }
    }
}
