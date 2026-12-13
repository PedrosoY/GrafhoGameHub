using Velopack;
using Velopack.Sources;

namespace GrafhoGameHub.Service {
    // =====================================================
    // ATUALIZAÇÃO AUTOMÁTICA (Velopack + GitHub Releases)
    //
    // Só funciona na versão instalada pelo Setup.exe.
    // Jogos e configurações ficam fora da pasta do
    // programa, então nada se perde na atualização.
    // =====================================================
    public class AtualizacaoService {
        public const string Repositorio = "https://github.com/PedrosoY/GrafhoGameHub";

        private readonly UpdateManager _gerenciador =
            new UpdateManager(new GithubSource(Repositorio, null, false));

        public bool Instalado => _gerenciador.IsInstalled;

        public string VersaoAtual =>
            _gerenciador.CurrentVersion?.ToString()
            ?? typeof(AtualizacaoService).Assembly.GetName().Version?.ToString(3)
            ?? "dev";

        // Retorna true se vai reiniciar com a versão nova.
        public async Task<bool> VerificarEAplicarAsync(IProgress<string>? progresso, CancellationToken ct) {
            if (!_gerenciador.IsInstalled) {
                return false;
            }

            progresso?.Report("Procurando versão nova");

            UpdateInfo? nova = await _gerenciador.CheckForUpdatesAsync().WaitAsync(ct);

            if (nova == null) {
                return false;
            }

            string versao = nova.TargetFullRelease.Version.ToString();

            await _gerenciador.DownloadUpdatesAsync(
                nova,
                p => progresso?.Report($"Baixando versão {versao}: {p}%"),
                ct);

            progresso?.Report($"Instalando versão {versao}");
            _gerenciador.ApplyUpdatesAndRestart(nova);
            return true;
        }
    }
}
