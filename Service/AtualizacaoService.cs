using Velopack;
using Velopack.Sources;

namespace GrafhoGameHub.Service {
    public record ProgressoAtualizacao(string Texto, int? Porcentagem, string? VersaoNova);

    // =====================================================
    // ATUALIZAÇÃO AUTOMÁTICA (Velopack + GitHub Releases)
    //
    // Nunca trava quem quer jogar:
    //  1. ao abrir, procura e BAIXA em segundo plano;
    //  2. só INSTALA quando o hub fica ocioso (ninguém mexendo),
    //     ao sair com a senha, ou no botão "Focar na atualização".
    //
    // Lê direto de releases/latest/download (sem a API do GitHub),
    // então não esbarra no limite de consultas com várias máquinas
    // saindo pelo mesmo IP da faculdade.
    // =====================================================
    public class AtualizacaoService {
        public const string Repositorio = "https://github.com/PedrosoY/GrafhoGameHub";
        public const string UrlAtualizacoes = Repositorio + "/releases/latest/download";

        // Avisado antes de fechar para atualizar (o guardião não deve reabrir a versão velha).
        public static event Action? AntesDeReiniciar;

        private static readonly UpdateManager Gerenciador = new UpdateManager(new SimpleWebSource(UrlAtualizacoes));
        private static readonly SemaphoreSlim UmPorVez = new SemaphoreSlim(1, 1);

        // Versão nova já baixada, esperando um momento bom para instalar.
        public static UpdateInfo? Pronta { get; private set; }
        public static DateTime UltimaVerificacao { get; private set; } = DateTime.MinValue;

        public bool Instalado => Gerenciador.IsInstalled;

        public string VersaoAtual =>
            Gerenciador.CurrentVersion?.ToString()
            ?? typeof(AtualizacaoService).Assembly.GetName().Version?.ToString(3)
            ?? "dev";

        public static string? VersaoPronta => Pronta?.TargetFullRelease.Version.ToString();

        // Procura e baixa sem instalar. Retorna true se há versão pronta.
        public async Task<bool> BaixarEmSegundoPlanoAsync(IProgress<ProgressoAtualizacao>? progresso, CancellationToken ct) {
            if (!Gerenciador.IsInstalled) {
                return false;
            }

            if (!await UmPorVez.WaitAsync(0, ct)) {
                return Pronta != null; // já tem um download andando
            }

            try {
                progresso?.Report(new ProgressoAtualizacao("Procurando versão nova", null, null));
                UltimaVerificacao = DateTime.Now;

                UpdateInfo? nova = await Gerenciador.CheckForUpdatesAsync().WaitAsync(ct);

                if (nova == null) {
                    return Pronta != null;
                }

                string versao = nova.TargetFullRelease.Version.ToString();

                if (VersaoPronta == versao) {
                    return true;
                }

                await Gerenciador.DownloadUpdatesAsync(
                    nova,
                    p => progresso?.Report(new ProgressoAtualizacao("Baixando", p, versao)),
                    ct);

                Pronta = nova;
                return true;
            } finally {
                UmPorVez.Release();
            }
        }

        // Instala agora e reinicia (use quando ninguém está jogando).
        public void InstalarAgora() {
            if (Pronta == null) {
                return;
            }

            AntesDeReiniciar?.Invoke();
            Gerenciador.ApplyUpdatesAndRestart(Pronta);
        }

        // Ao sair com a senha: instala depois que o hub fechar, sem reabrir.
        public void InstalarAoSair() {
            if (Pronta == null) {
                return;
            }

            try {
                Gerenciador.WaitExitThenApplyUpdates(Pronta, silent: true, restart: false);
            } catch {
            }
        }

        // Botão "Focar na atualização": baixa (mostrando o progresso) e instala.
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
