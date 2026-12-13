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
                var qr = viewModel.JogoSelecionado == null ? null : Service.AvaliacaoCelularService.Qr(Service.AvaliacaoCelularService.Link(viewModel.JogoSelecionado));
                if (qr == null) PainelCelular.Visibility = Visibility.Collapsed; else QrCelular.Source = qr;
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
