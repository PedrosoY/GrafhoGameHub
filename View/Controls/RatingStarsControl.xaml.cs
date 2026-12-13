using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace GrafhoGameHub.View.Controls {
    // Nota de 0 a 10 em 5 estrelas (cada metade vale 1 ponto).
    public partial class RatingStarsControl : UserControl {
        public RatingStarsControl() {
            InitializeComponent();
            Loaded += (_, _) => AtualizarEstrelas();
        }

        public static readonly DependencyProperty NotaProperty =
            DependencyProperty.Register(
                nameof(Nota),
                typeof(double),
                typeof(RatingStarsControl),
                new FrameworkPropertyMetadata(
                    0.0,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    (d, _) => ((RatingStarsControl)d).AtualizarEstrelas()));

        public double Nota {
            get => (double)GetValue(NotaProperty);
            set => SetValue(NotaProperty, value);
        }

        // Teclado: setas mudam a nota de 1 em 1 (meia estrela); números 0-9 vão direto (0 = 10).
        protected override void OnKeyDown(KeyEventArgs e) {
            double? nova = e.Key switch {
                Key.Right or Key.Up or Key.Add or Key.OemPlus => Nota + 1,
                Key.Left or Key.Down or Key.Subtract or Key.OemMinus => Nota - 1,
                >= Key.D1 and <= Key.D9 => e.Key - Key.D0,
                >= Key.NumPad1 and <= Key.NumPad9 => e.Key - Key.NumPad0,
                Key.D0 or Key.NumPad0 => 10,
                Key.Home => 0,
                Key.End => 10,
                _ => null
            };

            if (nova is double n) {
                Nota = Math.Clamp(n, 0, 10);
                e.Handled = true;
                return;
            }

            base.OnKeyDown(e);
        }

        protected override void OnMouseDown(MouseButtonEventArgs e) {
            Focus();
            base.OnMouseDown(e);
        }

        private void Estrela_Click(object sender, RoutedEventArgs e) {
            if (sender is not Button botao) {
                return;
            }

            int numeroEstrela = int.Parse(botao.Tag.ToString()!);
            bool metadeEsquerda = Mouse.GetPosition(botao).X < botao.ActualWidth / 2;

            Nota = metadeEsquerda ? (numeroEstrela - 1) * 2 + 1 : numeroEstrela * 2;

            // "Pop" na estrela clicada.
            ScaleTransform escala = new ScaleTransform();
            botao.RenderTransform = escala;
            DoubleAnimation pop = new DoubleAnimation(1.35, 1, TimeSpan.FromMilliseconds(320)) {
                EasingFunction = new ElasticEase { Oscillations = 1, Springiness = 4, EasingMode = EasingMode.EaseOut }
            };
            escala.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
            escala.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
        }

        private void AtualizarEstrelas() {
            if (PainelEstrelas == null) {
                return;
            }

            for (int i = 1; i <= 5; i++) {
                if (FindName($"Cheia{i}") is not Path cheia) {
                    continue;
                }

                double inicio = (i - 1) * 2;
                double fracao = Nota >= inicio + 2 ? 1 : Nota >= inicio + 1 ? 0.5 : 0;

                // Recorta o preenchimento: inteira, metade ou nada.
                cheia.Clip = new RectangleGeometry(new Rect(0, 0, 34 * fracao, 34));
            }
        }
    }
}
