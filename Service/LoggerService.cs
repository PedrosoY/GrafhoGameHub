using GrafhoGameHub.Service.Dados;

namespace GrafhoGameHub.Service {
    // Mantido para o código antigo: agora só repassa para a
    // telemetria (fila local + envio ao Drive). Antes reescrevia
    // um logs.json inteiro a cada clique, o que pesava em PC fraco.
    public class LoggerService {
        public LoggerService(string pastaJogos) {
        }

        public void Registrar(
            string tipo,
            string acao,
            string? jogo = null,
            string? detalhes = null,
            Dictionary<string, object?>? dados = null) {
            TelemetriaService.Registrar(tipo, acao, jogo, detalhes, dados);
        }
    }
}
