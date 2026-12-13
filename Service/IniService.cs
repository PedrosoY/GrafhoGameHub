using System.IO;

namespace GrafhoGameHub.Service {
    public class IniService {
        public Dictionary<string, string> LerArquivoIni(
            string caminhoIni) {
            Dictionary<string, string> valores =
                new Dictionary<string, string>(
                    StringComparer.OrdinalIgnoreCase
                );

            if (!File.Exists(caminhoIni)) {
                return valores;
            }

            string[] linhas =
                File.ReadAllLines(
                    caminhoIni
                );

            foreach (string linhaOriginal in linhas) {
                string linha =
                    linhaOriginal.Trim();

                if (string.IsNullOrWhiteSpace(linha)) {
                    continue;
                }

                if (linha.StartsWith("[")) {
                    continue;
                }

                if (
                    linha.StartsWith(";")
                    ||
                    linha.StartsWith("#")
                ) {
                    continue;
                }

                int posicaoIgual =
                    linha.IndexOf('=');

                if (posicaoIgual == -1) {
                    continue;
                }

                string chave =
                    linha
                        .Substring(
                            0,
                            posicaoIgual
                        )
                        .Trim();

                string valor =
                    linha
                        .Substring(
                            posicaoIgual + 1
                        )
                        .Trim();

                valores[chave] =
                    valor;
            }

            return valores;
        }
    }
}