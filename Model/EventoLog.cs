namespace GrafhoGameHub.Model {
    public class EventoLog {
        public DateTime DataHora { get; set; }

        public string Tipo { get; set; } =
            string.Empty;

        public string Acao { get; set; } =
            string.Empty;

        public string? Jogo { get; set; }

        public string? Detalhes { get; set; }
    }
}