using System.ComponentModel;
using System.Windows;
using GrafhoGameHub.ViewModel;

namespace GrafhoGameHub.View {
    // Avaliação numa janela que abre e fecha (como as configurações, sem senha).
    // Enquanto está aberta, ninguém troca de jogo por trás: a nota vai sempre para o jogo certo.
    public partial class AvaliacaoWindow : Window {
        private readonly MainViewModel _viewModel;
        private bool _enviada;

        public AvaliacaoWindow(MainViewModel viewModel) {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
            // teclado: já começa na primeira nota (setas mudam, Tab vai para a próxima)
            try {
                var (link, texto) = viewModel.JogoSelecionado == null
                    ? (null, string.Empty)
                    : Service.AvaliacaoCelularService.Escolher(viewModel.JogoSelecionado, viewModel.Configuracao);
                var qr = Service.AvaliacaoCelularService.Qr(link);
                if (qr == null) {
                    PainelCelular.Visibility = Visibility.Collapsed;
                } else {
                    QrCelular.Source = qr;
                    string[] partes = texto.Split('|', 2);
                    TextoQr1.Text = partes[0].Trim();
                    TextoQr2.Text = partes.Length > 1 ? partes[1].Trim() : string.Empty;
                }
            } catch {
                PainelCelular.Visibility = Visibility.Collapsed;
            }
            Loaded += (_, _) => MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.First));
        }

        // O comando do botão salva; aqui só fecha depois (se salvou de verdade).
        private void Enviar_Click(object sender, RoutedEventArgs e) {
            _enviada = true;
            Close();
        }

        private void Fechar_Click(object sender, RoutedEventArgs e) => Close();

        protected override void OnClosing(CancelEventArgs e) {
            if (!_enviada) {
                _viewModel.FecharAvaliacao();   // registra "pulada" (se foi sugerida) e limpa as notas
            }
            base.OnClosing(e);
        }
    }
}
