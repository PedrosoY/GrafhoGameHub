namespace GrafhoGameHub.Service.Dados {
    // Um acontecimento no hub (para os devs analisarem).
    public class Evento {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public DateTimeOffset Quando { get; set; } = DateTimeOffset.Now;
        public string Maquina { get; set; } = MaquinaService.Identificador;
        public string Versao { get; set; } = TelemetriaService.Versao;
        public string Tipo { get; set; } = string.Empty;
        public string Acao { get; set; } = string.Empty;
        public string? Jogo { get; set; }
        public string? Detalhes { get; set; }
        public Dictionary<string, object?>? Dados { get; set; }
    }

    // =====================================================
    // TELEMETRIA
    // Grava em fila local (append, barato) e envia ao Drive
    // em lotes quando der (ocioso, botão ou ao abrir).
    // =====================================================
    public static class TelemetriaService {
        public static string Versao { get; set; } = "dev";

        public static bool Ativa { get; set; } = true;

        public static void Registrar(
            string tipo,
            string acao,
            string? jogo = null,
            string? detalhes = null,
            Dictionary<string, object?>? dados = null) {

            if (!Ativa) {
                return;
            }

            try {
                FilaEnvio.Adicionar("eventos", new Evento {
                    Tipo = tipo,
                    Acao = acao,
                    Jogo = jogo,
                    Detalhes = detalhes,
                    Dados = dados
                });
            } catch {
                // Log nunca pode derrubar o hub.
            }
        }
    }
}
