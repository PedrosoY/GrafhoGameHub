using System.Windows;
using System.Windows.Input;
using GrafhoGameHub.Service;

namespace GrafhoGameHub.View {
    public partial class SenhaSaidaWindow : Window {
        private readonly ConfiguracaoService _configuracaoService;

        public bool SenhaCorreta { get; private set; }

        public SenhaSaidaWindow(string titulo = "Sair do hub") {
            InitializeComponent();

            Title = titulo;
            TituloTexto.Text = titulo;

            _configuracaoService = new ConfiguracaoService();

            Loaded += (_, _) => SenhaBox.Focus();
        }

        private void Sair_Click(object sender, RoutedEventArgs e) {
            if (_configuracaoService.SenhaValida(SenhaBox.Password)) {
                SenhaCorreta = true;
                DialogResult = true;
                Close();
                return;
            }

            // Senha errada: treme e avisa, sem caixa de mensagem.
            Erro.Visibility = Visibility.Visible;
            Animacoes.Tremer(Conteudo);

            SenhaBox.Clear();
            SenhaBox.Focus();
        }

        private void SenhaBox_KeyDown(object sender, KeyEventArgs e) {
            if (e.Key == Key.Enter) {
                Sair_Click(sender, e);
            }
        }

        private void Cancelar_Click(object sender, RoutedEventArgs e) {
            DialogResult = false;
            Close();
        }
    }
}
