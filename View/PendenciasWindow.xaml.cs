using System.Windows;
using System.Windows.Threading;

namespace GrafhoGameHub.View {
    // Ao sair: mostra o que falta enviar, espera 30 s por uma resposta e, sem resposta, envia e fecha.
    public partial class PendenciasWindow : Window {
        private const int Segundos = 30;

        private readonly Func<IProgress<string>, Task> _executar;
        private readonly DispatcherTimer _relogio = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private int _restante = Segundos;
        private bool _enviando;

        public bool Enviou { get; private set; }

        public PendenciasWindow(IEnumerable<string> pendencias, Func<IProgress<string>, Task> executar) {
            InitializeComponent();
            _executar = executar;
            ListaTexto.Text = string.Join("\n", pendencias.Select(p => "•  " + p));

            _relogio.Tick += (_, _) => {
                _restante--;
                if (_restante <= 0) {
                    Enviar();
                    return;
                }
                BotaoEnviar.Content = $"ENVIAR E FECHAR ({_restante})";
            };
            Loaded += (_, _) => { _relogio.Start(); BotaoEnviar.Focus(); };
        }

        private void Enviar_Click(object sender, RoutedEventArgs e) => Enviar();

        private async void Enviar() {
            if (_enviando) return;
            _enviando = true;
            _relogio.Stop();

            BotaoEnviar.IsEnabled = false;
            BotaoEnviar.Content = "ENVIANDO...";
            BotaoSemEnviar.Content = "Fechar agora";
            Barra.Visibility = Visibility.Visible;
            StatusTexto.Text = "Enviando... (se fechar agora, o resto fica guardado para a próxima vez)";

            try {
                await _executar(new Progress<string>(t => { if (!string.IsNullOrWhiteSpace(t)) StatusTexto.Text = t; }));
                Enviou = true;
            } catch {
                // o que não foi continua pendente; fecha mesmo assim
            }

            if (IsLoaded) {
                DialogResult = true;
            }
        }

        private void SemEnviar_Click(object sender, RoutedEventArgs e) {
            _relogio.Stop();
            DialogResult = false;
        }

        protected override void OnClosed(EventArgs e) {
            _relogio.Stop();
            base.OnClosed(e);
        }
    }
}
