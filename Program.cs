using Velopack;

namespace GrafhoGameHub {
    public static class Program {
        [STAThread]
        public static void Main(string[] args) {
            // Precisa ser a primeira coisa: o Velopack usa isso
            // na instalação e depois de cada atualização.
            VelopackApp.Build().Run();

            App app = new App();
            app.InitializeComponent();
            app.Run();
        }
    }
}
