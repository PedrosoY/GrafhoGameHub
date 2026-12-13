using System.IO;
using System.Text.Json;
using GrafhoGameHub.Model;

namespace GrafhoGameHub.Service {
    public class LoggerService {
        private readonly string _caminhoArquivo;

        private readonly object _bloqueio =
            new object();


        public LoggerService(
            string pastaJogos) {
            _caminhoArquivo =
                Path.Combine(
                    pastaJogos,
                    "logs.json"
                );
        }


        public void Registrar(
            string tipo,
            string acao,
            string? jogo = null,
            string? detalhes = null) {
            lock (_bloqueio) {
                List<EventoLog> eventos =
                    Carregar();


                EventoLog evento =
                    new EventoLog {
                        DataHora =
                            DateTime.Now,

                        Tipo =
                            tipo,

                        Acao =
                            acao,

                        Jogo =
                            jogo,

                        Detalhes =
                            detalhes
                    };


                eventos.Add(
                    evento
                );


                string json =
                    JsonSerializer.Serialize(
                        eventos,
                        new JsonSerializerOptions {
                            WriteIndented =
                                true
                        }
                    );


                File.WriteAllText(
                    _caminhoArquivo,
                    json
                );
            }
        }


        private List<EventoLog> Carregar() {
            if (!File.Exists(
                _caminhoArquivo)) {
                return new List<EventoLog>();
            }


            try {
                string json =
                    File.ReadAllText(
                        _caminhoArquivo
                    );


                if (string.IsNullOrWhiteSpace(
                    json)) {
                    return new List<EventoLog>();
                }


                return
                    JsonSerializer
                        .Deserialize<List<EventoLog>>(
                            json
                        )
                    ??
                    new List<EventoLog>();
            } catch {
                return new List<EventoLog>();
            }
        }
    }
}