using GrafhoGameHub.Service;
using Velopack;

namespace GrafhoGameHub {
    public static class Program {
        [STAThread]
        public static void Main(string[] args) {
            // Precisa ser a primeira coisa: o Velopack usa isso
            // na instalação e depois de cada atualização.
            VelopackApp.Build().Run();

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

            // Proxy da faculdade antes de qualquer conexão.
            RedeService.Aplicar(new ConfiguracaoService().Carregar());

            App app = new App();
            app.InitializeComponent();
            app.Run();
        }
    }
}
