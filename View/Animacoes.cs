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

        // ABERTURA: letras caem uma a uma, o quadrado "bate"
        // (a tela treme), a faixa ciano varre e a frase aparece.
        public static Task Abertura(FrameworkElement tela, System.Windows.Controls.Panel letras, UIElement ponto, UIElement faixa, UIElement frase) {
            TaskCompletionSource fim = new TaskCompletionSource();
            IEasingFunction quique = new BounceEase { Bounces = 2, Bounciness = 3, EasingMode = EasingMode.EaseOut };

            int i = 0;
            foreach (UIElement letra in letras.Children.OfType<System.Windows.Controls.TextBlock>()) {
                TranslateTransform t = Transformacao<TranslateTransform>(letra);
                double atraso = 120 + i * 70;
                letra.BeginAnimation(UIElement.OpacityProperty, Para(1, 120, null, atraso, 0));
                t.BeginAnimation(TranslateTransform.YProperty, Para(0, 620, quique, atraso, -260));
                i++;
            }

            double batida = 120 + i * 70 + 380;

            ScaleTransform escalaPonto = Transformacao<ScaleTransform>(ponto);
            ponto.BeginAnimation(UIElement.OpacityProperty, Para(1, 60, null, batida, 0));
            escalaPonto.BeginAnimation(ScaleTransform.ScaleXProperty, Para(1, 420, new ElasticEase { Oscillations = 2, Springiness = 4, EasingMode = EasingMode.EaseOut }, batida, 3.2));
            escalaPonto.BeginAnimation(ScaleTransform.ScaleYProperty, Para(1, 420, new ElasticEase { Oscillations = 2, Springiness = 4, EasingMode = EasingMode.EaseOut }, batida, 3.2));

            // Tranco na tela inteira quando o quadrado bate.
            TranslateTransform tranco = Transformacao<TranslateTransform>(tela);
            DoubleAnimationUsingKeyFrames tremida = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(batida) };
            double[] ys = { 9, -7, 5, -3, 1, 0 };
            for (int k = 0; k < ys.Length; k++) {
                tremida.KeyFrames.Add(new LinearDoubleKeyFrame(ys[k], KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40 * (k + 1)))));
            }
            tranco.BeginAnimation(TranslateTransform.YProperty, tremida);

            ScaleTransform escalaFaixa = Transformacao<ScaleTransform>(faixa);
            escalaFaixa.BeginAnimation(ScaleTransform.ScaleXProperty, Para(1, 520, new QuarticEase { EasingMode = EasingMode.EaseInOut }, batida + 80, 0));

            DoubleAnimation aparecer = Para(1, 380, null, batida + 360, 0);
            aparecer.Completed += (_, _) => {
                // o quadrado fica piscando enquanto o resto carrega
                DoubleAnimation pisca = new DoubleAnimation(1, 0.2, TimeSpan.FromMilliseconds(500)) {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever
                };
                Timeline.SetDesiredFrameRate(pisca, 20);
                ponto.BeginAnimation(UIElement.OpacityProperty, pisca);
                fim.TrySetResult();
            };
            frase.BeginAnimation(UIElement.OpacityProperty, aparecer);

            return fim.Task;
        }

        public static void PararPulso(UIElement elemento) {
            ScaleTransform escala = Transformacao<ScaleTransform>(elemento);
            escala.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            escala.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        }

        // VITRINE (modo ocioso): capa com zoom lento e nome entrando.
        public static void Vitrine(UIElement imagem, UIElement nome) {
            ScaleTransform zoom = Transformacao<ScaleTransform>(imagem);
            DoubleAnimation lento = new DoubleAnimation(1.0, 1.12, TimeSpan.FromSeconds(7.5));
            Timeline.SetDesiredFrameRate(lento, 24);
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, lento);
            zoom.BeginAnimation(ScaleTransform.ScaleYProperty, lento);
            imagem.BeginAnimation(UIElement.OpacityProperty, Para(0.35, 700, null, 0, 0));

            TranslateTransform t = Transformacao<TranslateTransform>(nome);
            nome.BeginAnimation(UIElement.OpacityProperty, Para(1, 400, null, 150, 0));
            t.BeginAnimation(TranslateTransform.XProperty, Para(0, 600, Mola, 150, -60));
        }

        // Vídeo: sem zoom (o vídeo já se mexe); só o nome entra.
        public static void VitrineNome(UIElement nome) {
            TranslateTransform t = Transformacao<TranslateTransform>(nome);
            nome.BeginAnimation(UIElement.OpacityProperty, Para(1, 400, null, 150, 0));
            t.BeginAnimation(TranslateTransform.XProperty, Para(0, 600, Mola, 150, -60));
        }

        public static void PulsarChamada(UIElement chamada) {
            ScaleTransform escala = Transformacao<ScaleTransform>(chamada);
            DoubleAnimation pulso = new DoubleAnimation(1, 1.07, TimeSpan.FromMilliseconds(700)) {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            Timeline.SetDesiredFrameRate(pulso, 24);
            escala.BeginAnimation(ScaleTransform.ScaleXProperty, pulso);
            escala.BeginAnimation(ScaleTransform.ScaleYProperty, pulso);
        }

        public static void PararVitrine(UIElement imagem, UIElement chamada, RotateTransform giro) {
            ScaleTransform zoom = Transformacao<ScaleTransform>(imagem);
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            zoom.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            PararPulso(chamada);
            giro.BeginAnimation(RotateTransform.AngleProperty, null);
        }

        // ATUALIZAÇÃO: tela entra e as listras da barra andam.
        public static void EntrarAtualizacao(UIElement tela, TranslateTransform listras) {
            tela.BeginAnimation(UIElement.OpacityProperty, Para(1, 300, null, 0, 0));
            DoubleAnimation anda = new DoubleAnimation(-56, 0, TimeSpan.FromMilliseconds(700)) { RepeatBehavior = RepeatBehavior.Forever };
            Timeline.SetDesiredFrameRate(anda, 30);
            listras.BeginAnimation(TranslateTransform.XProperty, anda);
        }

        // Número grande "salta" a cada mudança e a barra cresce.
        public static void Porcentagem(System.Windows.Controls.TextBlock numero, FrameworkElement barra, int valor) {
            if (numero.Text == valor.ToString()) {
                return;
            }

            numero.Text = valor.ToString();
            ScaleTransform s = Transformacao<ScaleTransform>(numero);
            s.BeginAnimation(ScaleTransform.ScaleXProperty, Para(1, 260, Mola, 0, 1.06));
            s.BeginAnimation(ScaleTransform.ScaleYProperty, Para(1, 260, Mola, 0, 1.06));

            double total = (barra.Parent as FrameworkElement)?.ActualWidth ?? 720;
            barra.BeginAnimation(FrameworkElement.WidthProperty, Para(total * valor / 100.0, 300));
        }

        public static void Sumir(UIElement elemento, Action aoTerminar) {
            DoubleAnimation a = Para(0, 260);
            a.Completed += (_, _) => aoTerminar();
            elemento.BeginAnimation(UIElement.OpacityProperty, a);
        }
    }
}
