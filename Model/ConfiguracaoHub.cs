namespace GrafhoGameHub.Model {
    // Configuração desta máquina (fica em %LocalAppData%\GrafhoGameHub).
    public class ConfiguracaoHub {
        public string PastaJogos { get; set; } = string.Empty;
        public string SenhaSaida { get; set; } = string.Empty;

        // ===== MODO ADMIN (travas do quiosque) =====
        public bool ModoAdmin { get; set; }
        public bool BloquearAtalhos { get; set; } = true;          // Win, Alt+Tab, Ctrl+Esc
        public bool BloquearGerenciadorTarefas { get; set; } = true; // Ctrl+Alt+Del não abre o Gerenciador
        public bool ManterNaFrente { get; set; } = true;            // volta para a frente se algo tirar o foco
        public bool ReabrirSeFechar { get; set; } = true;           // guardião reabre o hub
        public bool IniciarComWindows { get; set; } = true;

        // ===== SEMPRE VALE =====
        public bool ImpedirSuspensao { get; set; } = true;          // nunca dorme/hiberna/apaga a tela
        public int MinutosParaOcioso { get; set; } = 5;
        public bool SugerirAvaliacao { get; set; } = true;          // tela de avaliar depois de cada jogo

        // ===== DADOS PARA OS DEVS =====
        public bool EnviarDados { get; set; } = true;
        public bool TesteAB { get; set; } = true;

        // ===== REDE =====
        public string ProxyModo { get; set; } = "auto"; // auto | manual | nenhum
        public string ProxyEndereco { get; set; } = string.Empty;
        public string ProxyUsuario { get; set; } = string.Empty;
        public string ProxySenhaProtegida { get; set; } = string.Empty; // DPAPI (só esta conta do Windows lê)

        // Controle interno: o hub só desfaz o que ele mesmo fez.
        public bool GerenciadorBloqueadoPeloHub { get; set; }
    }
}
