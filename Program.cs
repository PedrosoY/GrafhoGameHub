using GrafhoGameHub.Service;

namespace GrafhoGameHub {
    public static class Program {
        [STAThread]
        public static void Main(string[] args) {
            // Depois de uma atualização: espera a versão velha fechar.
            if (args.Length == 2 && args[0] == "--esperar" && int.TryParse(args[1], out int velho)) {
                try { System.Diagnostics.Process.GetProcessById(velho).WaitForExit(15000); } catch { }
            }

            AtualizacaoService.LimparSobras();

            // Processo guardião (modo admin): só espera e reabre o hub.
            if (args.Length == 2 && args[0] == "--guardiao" && int.TryParse(args[1], out int pid)) {
                QuiosqueService.RodarGuardiao(pid);
                return;
            }

            // Um hub só por máquina.
            using Mutex unico = new Mutex(true, @"Local\GrafhoGameHub", out bool primeiro);
            if (!primeiro) {
                return;
            }

            // Aberturas (vão dentro do .exe) para a pasta de dados.
            AberturaArquivos.Preparar();

            // Proxy da faculdade antes de qualquer conexão.
            RedeService.Aplicar(new ConfiguracaoService().Carregar());

            App app = new App();
            app.InitializeComponent();
            app.Run();
        }
    }
}
