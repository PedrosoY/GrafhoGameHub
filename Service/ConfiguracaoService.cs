using System.IO;
using System.Text.Json;
using GrafhoGameHub.Model;

namespace GrafhoGameHub.Service {
    public class ConfiguracaoService {
        // =====================================================
        // SENHA MESTRE
        // =====================================================

        // Vem do segredos.json (fora do repositório).
        // Sem ele, a senha padrão é "grafho".
        public static string SenhaPadrao {
            get {
                string mestre = SegredosService.Carregar().SenhaMestre;
                return string.IsNullOrWhiteSpace(mestre) ? "grafho" : mestre;
            }
        }


        private readonly string _pastaConfiguracao;

        private readonly string _arquivoConfiguracao;


        public ConfiguracaoService() {
            _pastaConfiguracao =
                Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData
                    ),
                    "GrafhoGameHub"
                );


            _arquivoConfiguracao =
                Path.Combine(
                    _pastaConfiguracao,
                    "configuracao.json"
                );


            Directory.CreateDirectory(
                _pastaConfiguracao
            );
        }


        // =====================================================
        // CONFIGURAÇÃO PADRÃO
        // =====================================================

        private ConfiguracaoHub CriarConfiguracaoPadrao() {
            string desktop =
                Environment.GetFolderPath(
                    Environment.SpecialFolder.Desktop
                );


            string pastaJogos =
                Path.Combine(
                    desktop,
                    "Jogos"
                );


            Directory.CreateDirectory(
                pastaJogos
            );


            return new ConfiguracaoHub {
                PastaJogos =
                    pastaJogos,

                SenhaSaida =
                    SenhaPadrao
            };
        }


        // =====================================================
        // CARREGAR
        // =====================================================

        public ConfiguracaoHub Carregar() {
            if (!File.Exists(
                _arquivoConfiguracao)) {
                ConfiguracaoHub configuracao =
                    CriarConfiguracaoPadrao();


                Salvar(
                    configuracao
                );


                return configuracao;
            }


            try {
                string json =
                    File.ReadAllText(
                        _arquivoConfiguracao
                    );


                ConfiguracaoHub? configuracao =
                    JsonSerializer.Deserialize<ConfiguracaoHub>(
                        json
                    );


                if (configuracao == null) {
                    return CriarConfiguracaoPadrao();
                }


                // Pasta vazia = volta ao padrão
                if (string.IsNullOrWhiteSpace(
                    configuracao.PastaJogos)) {
                    configuracao.PastaJogos =
                        CriarConfiguracaoPadrao()
                            .PastaJogos;
                }


                // Senha vazia = senha padrão
                if (string.IsNullOrWhiteSpace(
                    configuracao.SenhaSaida)) {
                    configuracao.SenhaSaida =
                        SenhaPadrao;
                }


                Directory.CreateDirectory(
                    configuracao.PastaJogos
                );


                return configuracao;
            } catch {
                // Configuração corrompida?
                //
                // O Hub continua funcionando
                // usando os valores padrão.

                return CriarConfiguracaoPadrao();
            }
        }


        // =====================================================
        // SALVAR
        // =====================================================

        public void Salvar(
            ConfiguracaoHub configuracao) {
            if (string.IsNullOrWhiteSpace(
                configuracao.PastaJogos)) {
                throw new ArgumentException(
                    "A pasta de jogos não pode ficar vazia."
                );
            }


            Directory.CreateDirectory(
                configuracao.PastaJogos
            );


            if (string.IsNullOrWhiteSpace(
                configuracao.SenhaSaida)) {
                configuracao.SenhaSaida =
                    SenhaPadrao;
            }


            string json =
                JsonSerializer.Serialize(
                    configuracao,
                    new JsonSerializerOptions {
                        WriteIndented =
                            true
                    }
                );


            File.WriteAllText(
                _arquivoConfiguracao,
                json
            );
        }


        // =====================================================
        // VALIDAR SENHA
        // =====================================================

        public bool SenhaValida(
            string senha) {
            // A senha mestre SEMPRE funciona.

            if (
                senha.Equals(
                    SenhaPadrao,
                    StringComparison.Ordinal
                )
            ) {
                return true;
            }


            ConfiguracaoHub configuracao =
                Carregar();


            // Também funciona a senha definida
            // pelo usuário nas configurações.

            return senha.Equals(
                configuracao.SenhaSaida,
                StringComparison.Ordinal
            );
        }
    }
}