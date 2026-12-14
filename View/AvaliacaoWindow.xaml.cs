using System.ComponentModel;
using System.Windows;
using GrafhoGameHub.ViewModel;

namespace GrafhoGameHub.View {
    // Avaliação numa janela que abre e fecha (como as configurações, sem senha).
    // Enquanto está aberta, ninguém troca de jogo por trás: a nota vai sempre para o jogo certo.
    public partial class AvaliacaoWindow : Window {
        private readonly MainViewModel _viewModel;
        private bool _enviada;
        private readonly DateTime _abertaEm = DateTime.Now;

        // Depois de sair do jogo com Esc 3x, um Esc a mais fecharia a avaliação sem querer:
        // nos primeiros 10 s o Esc não fecha (o mouse no Pular/✕ continua funcionando).
        private const int SegundosSemEsc = 10;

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
            PreviewKeyDown += (_, e) => {
                if (e.Key == System.Windows.Input.Key.Escape
                    && _viewModel.AvaliacaoSugerida
                    && (DateTime.Now - _abertaEm).TotalSeconds < SegundosSemEsc) {
                    e.Handled = true;
                }
            };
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
