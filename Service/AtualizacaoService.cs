using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;

namespace GrafhoGameHub.Service {
    public record ProgressoAtualizacao(string Texto, int? Porcentagem, string? VersaoNova);

    // =====================================================
    // ATUALIZAÇÃO AUTOMÁTICA DO .EXE ÚNICO (sem instalador)
    //
    // O hub é um arquivo só (GrafhoGameHub.exe): dois cliques e abre,
    // sem pedir senha de administrador. Para atualizar:
    //  1. ao abrir, lê o versao.txt do último release do GitHub e,
    //     se houver versão nova, BAIXA o .exe novo em segundo plano
    //     (GrafhoGameHub.exe.novo, na mesma pasta);
    //  2. só TROCA quando o hub fica ocioso, ao sair com a senha
    //     ou no botão "Focar na atualização". O Windows deixa
    //     renomear um .exe aberto, então a troca é instantânea.
    //
    // Lê direto de releases/latest/download (sem a API do GitHub),
    // então não esbarra no limite de consultas da faculdade.
    // =====================================================
    public class AtualizacaoService {
        public const string Repositorio = "https://github.com/PedrosoY/GrafhoGameHub";
        public const string UrlAtualizacoes = Repositorio + "/releases/latest/download";

        // Avisado antes de fechar para atualizar (o guardião não deve reabrir a versão velha).
        public static event Action? AntesDeReiniciar;

        private static readonly SemaphoreSlim UmPorVez = new SemaphoreSlim(1, 1);
        private static readonly HttpClient Http = RedeService.CriarCliente(TimeSpan.FromMinutes(15));

        public record VersaoBaixada(string Versao, string Arquivo);

        // Versão nova já baixada, esperando um momento bom para trocar.
        public static VersaoBaixada? Pronta { get; private set; }
        public static DateTime UltimaVerificacao { get; private set; } = DateTime.MinValue;

        private static string Exe => Environment.ProcessPath ?? "";
        private static string ArquivoNovo => Exe + ".novo";
        private static string ArquivoAntigo => Exe + ".antigo";

        // Rodando como .exe único publicado (no Visual Studio não se atualiza).
        public bool Instalado =>
            string.IsNullOrEmpty(typeof(AtualizacaoService).Assembly.Location) && !Debugger.IsAttached;

        public string VersaoAtual =>
            typeof(AtualizacaoService).Assembly.GetName().Version?.ToString(3) ?? "dev";

        public static string? VersaoPronta => Pronta?.Versao;

        // Ao abrir: apaga o .exe antigo da última troca.
        public static void LimparSobras() {
            try {
                if (File.Exists(ArquivoAntigo)) File.Delete(ArquivoAntigo);
            } catch {
            }
        }

        // Procura e baixa sem trocar. Retorna true se há versão pronta.
        public async Task<bool> BaixarEmSegundoPlanoAsync(IProgress<ProgressoAtualizacao>? progresso, CancellationToken ct) {
            if (!Instalado) {
                return false;
            }

            if (!await UmPorVez.WaitAsync(0, ct)) {
                return Pronta != null; // já tem um download andando
            }

            try {
                progresso?.Report(new ProgressoAtualizacao("Procurando versão nova", null, null));
                UltimaVerificacao = DateTime.Now;

                // versao.txt: linha 1 = versão, linha 2 = SHA-256 do .exe
                string texto = await Http.GetStringAsync($"{UrlAtualizacoes}/versao.txt", ct);
                string[] linhas = texto.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                if (linhas.Length < 2 || !Version.TryParse(linhas[0], out Version? remota)
                    || !Version.TryParse(VersaoAtual, out Version? atual) || remota <= atual) {
                    return Pronta != null;
                }

                string versao = linhas[0], hashEsperado = linhas[1].ToLowerInvariant();

                if (VersaoPronta == versao && File.Exists(ArquivoNovo)) {
                    return true;
                }

                using (HttpResponseMessage resposta = await Http.GetAsync($"{UrlAtualizacoes}/GrafhoGameHub.exe", HttpCompletionOption.ResponseHeadersRead, ct)) {
                    resposta.EnsureSuccessStatusCode();
                    long? total = resposta.Content.Headers.ContentLength;
                    string temp = ArquivoNovo + ".baixando";

                    await using (Stream origem = await resposta.Content.ReadAsStreamAsync(ct))
                    await using (FileStream destino = File.Create(temp)) {
                        byte[] buffer = new byte[81920];
                        long lidos = 0;
                        int n, ultimaPct = -1;

                        while ((n = await origem.ReadAsync(buffer, ct)) > 0) {
                            await destino.WriteAsync(buffer.AsMemory(0, n), ct);
                            lidos += n;

                            if (total > 0) {
                                int pct = (int)(lidos * 100 / total.Value);
                                if (pct != ultimaPct) {
                                    ultimaPct = pct;
                                    progresso?.Report(new ProgressoAtualizacao("Baixando", pct, versao));
                                }
                            }
                        }
                    }

                    // Confere se o arquivo veio inteiro e é o certo.
                    string hash;
                    await using (FileStream f = File.OpenRead(temp)) {
                        hash = Convert.ToHexString(await SHA256.HashDataAsync(f, ct)).ToLowerInvariant();
                    }

                    if (hash != hashEsperado) {
                        File.Delete(temp);
                        throw new InvalidDataException("O arquivo baixado veio corrompido.");
                    }

                    File.Move(temp, ArquivoNovo, overwrite: true);
                }

                Pronta = new VersaoBaixada(versao, ArquivoNovo);
                return true;
            } catch (UnauthorizedAccessException) {
                // A pasta do hub não deixa gravar (ex.: Arquivos de Programas): sem atualização automática.
                return false;
            } finally {
                UmPorVez.Release();
            }
        }

        // Troca os arquivos: o .exe aberto vira .antigo e o .novo assume o nome.
        private static bool TrocarArquivos() {
            if (Pronta == null || !File.Exists(Pronta.Arquivo)) {
                return false;
            }

            try {
                File.Move(Exe, ArquivoAntigo, overwrite: true);
                File.Move(Pronta.Arquivo, Exe);
                Pronta = null;
                return true;
            } catch {
                // desfaz se deu errado no meio
                try { if (!File.Exists(Exe) && File.Exists(ArquivoAntigo)) File.Move(ArquivoAntigo, Exe); } catch { }
                return false;
            }
        }

        // Troca agora e reabre (use quando ninguém está jogando).
        public void InstalarAgora() {
            if (Pronta == null) {
                return;
            }

            AntesDeReiniciar?.Invoke();

            if (!TrocarArquivos()) {
                return;
            }

            // A versão nova espera esta fechar antes de abrir (um hub por máquina).
            Process.Start(new ProcessStartInfo {
                FileName = Exe,
                Arguments = $"--esperar {Environment.ProcessId}",
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(Exe)!
            });

            Environment.Exit(0);
        }

        // Ao sair com a senha: só troca os arquivos; a próxima abertura já é a nova.
        public void InstalarAoSair() {
            TrocarArquivos();
        }

        // Botão "Focar na atualização": baixa (mostrando o progresso) e troca.
        public async Task<bool> FocarAsync(IProgress<ProgressoAtualizacao>? progresso, CancellationToken ct) {
            if (!await BaixarEmSegundoPlanoAsync(progresso, ct)) {
                return false;
            }

            progresso?.Report(new ProgressoAtualizacao("Instalando", 100, VersaoPronta));
            await Task.Delay(700, ct); // deixa a animação terminar
            InstalarAgora();
            return true;
        }
    }
}
