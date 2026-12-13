using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GrafhoGameHub.View {
    // =====================================================
    // ANIMAÇÕES ("juice")
    //
    // Só mexem em opacidade e transformações (escala,
    // posição, giro): é o que o WPF desenha mais barato,
    // então roda liso até em PC fraco.
    // =====================================================
    public static class Animacoes {
        private static readonly IEasingFunction SaidaSuave = new CubicEase { EasingMode = EasingMode.EaseOut };
        private static readonly IEasingFunction Mola = new BackEase { Amplitude = 0.45, EasingMode = EasingMode.EaseOut };

        static Animacoes() {
            ((Freezable)SaidaSuave).Freeze();
            ((Freezable)Mola).Freeze();
        }

        private static DoubleAnimation Para(double para, double ms, IEasingFunction? curva = null, double atrasoMs = 0, double? de = null) {
            DoubleAnimation a = new DoubleAnimation {
                To = para,
                Duration = TimeSpan.FromMilliseconds(ms),
                BeginTime = TimeSpan.FromMilliseconds(atrasoMs),
                EasingFunction = curva ?? SaidaSuave
            };

            if (de != null) {
                a.From = de;
            }

            return a;
        }

        private static T Transformacao<T>(UIElement elemento) where T : Transform, new() {
            if (elemento.RenderTransform is T existente && !existente.IsFrozen) {
                return existente;
            }

            if (elemento.RenderTransform is TransformGroup grupo) {
                T? doGrupo = grupo.Children.OfType<T>().FirstOrDefault();
                if (doGrupo != null && !doGrupo.IsFrozen) {
                    return doGrupo;
                }
            }

            T nova = new T();
            elemento.RenderTransform = nova;
            return nova;
        }

        // Linha da lista entra deslizando.
        public static void EntrarDaEsquerda(UIElement elemento, double atrasoMs) {
            TranslateTransform t = Transformacao<TranslateTransform>(elemento);
            elemento.Opacity = 0;
            elemento.BeginAnimation(UIElement.OpacityProperty, Para(1, 220, null, atrasoMs, 0));
            t.BeginAnimation(TranslateTransform.XProperty, Para(0, 320, Mola, atrasoMs, -18));
        }

        // Título do jogo sobe e aparece ao trocar de jogo.
        public static void TrocarCabecalho(UIElement cabecalho) {
            TranslateTransform t = Transformacao<TranslateTransform>(cabecalho);
            cabecalho.BeginAnimation(UIElement.OpacityProperty, Para(1, 200, null, 0, 0.2));
            t.BeginAnimation(TranslateTransform.YProperty, Para(0, 340, Mola, 0, 14));
        }

        // Tremida curta de "não dá".
        public static void Tremer(UIElement elemento) {
            TranslateTransform t = Transformacao<TranslateTransform>(elemento);

            DoubleAnimationUsingKeyFrames tremida = new DoubleAnimationUsingKeyFrames {
                Duration = TimeSpan.FromMilliseconds(360)
            };

            double[] posicoes = { -10, 9, -7, 5, -3, 0 };
            for (int i = 0; i < posicoes.Length; i++) {
                tremida.KeyFrames.Add(new LinearDoubleKeyFrame(posicoes[i], KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(60 * (i + 1)))));
            }

            t.BeginAnimation(TranslateTransform.XProperty, tremida);
        }

        // Respiração leve do botão JOGAR (30 quadros/s basta).
        public static void Pulsar(UIElement elemento) {
            ScaleTransform escala = Transformacao<ScaleTransform>(elemento);

            DoubleAnimation pulso = new DoubleAnimation(1, 1.035, TimeSpan.FromMilliseconds(900)) {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            Timeline.SetDesiredFrameRate(pulso, 30);

            escala.BeginAnimation(ScaleTransform.ScaleXProperty, pulso);
            escala.BeginAnimation(ScaleTransform.ScaleYProperty, pulso);
        }

        public static void Girar(RotateTransform giro) {
            DoubleAnimation volta = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.1)) {
                RepeatBehavior = RepeatBehavior.Forever
            };
            Timeline.SetDesiredFrameRate(volta, 30);
            giro.BeginAnimation(RotateTransform.AngleProperty, volta);
        }

        // Aviso rápido: entra, espera, sai. A frase some enquanto isso.
        public static void MostrarAviso(FrameworkElement aviso, UIElement frase) {
            TranslateTransform t = Transformacao<TranslateTransform>(aviso);

            DoubleAnimationUsingKeyFrames opacidade = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(4.2) };
            opacidade.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(180))));
            opacidade.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3.8))));
            opacidade.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(4.2))));

            aviso.BeginAnimation(UIElement.OpacityProperty, opacidade);
            frase.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimationUsingKeyFrames {
                Duration = TimeSpan.FromSeconds(4.4),
                KeyFrames = {
                    new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120))),
                    new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(4.2))),
                    new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(4.4)))
                }
            });
            t.BeginAnimation(TranslateTransform.YProperty, Para(0, 380, new ElasticEase { Oscillations = 1, Springiness = 5, EasingMode = EasingMode.EaseOut }, 0, 16));
        }

        // Marca da abertura: "carimba" na tela e o ponto pisca.
        public static void Abertura(UIElement marca, UIElement ponto) {
            ScaleTransform escala = Transformacao<ScaleTransform>(marca);
            escala.BeginAnimation(ScaleTransform.ScaleXProperty, Para(1, 520, new ElasticEase { Oscillations = 1, Springiness = 6, EasingMode = EasingMode.EaseOut }, 0, 1.25));
            escala.BeginAnimation(ScaleTransform.ScaleYProperty, Para(1, 520, new ElasticEase { Oscillations = 1, Springiness = 6, EasingMode = EasingMode.EaseOut }, 0, 1.25));
            marca.BeginAnimation(UIElement.OpacityProperty, Para(1, 180, null, 0, 0));

            DoubleAnimation pisca = new DoubleAnimation(1, 0.15, TimeSpan.FromMilliseconds(500)) {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever
            };
            Timeline.SetDesiredFrameRate(pisca, 20);
            ponto.BeginAnimation(UIElement.OpacityProperty, pisca);
        }

        public static void Sumir(UIElement elemento, Action aoTerminar) {
            DoubleAnimation a = Para(0, 260);
            a.Completed += (_, _) => aoTerminar();
            elemento.BeginAnimation(UIElement.OpacityProperty, a);
        }
    }
}
