using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using GrafhoGameHub.Service.Drive;
using GrafhoGameHub.Model;
using GrafhoGameHub.Service;
using GrafhoGameHub.View;
using GrafhoGameHub.View.Page;
using GrafhoGameHub.ViewModel;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace GrafhoGameHub {
    public partial class MainWindow : Window {
        // =====================================================
        // TIPO DO CONTEÚDO SENDO EXIBIDO
        // =====================================================

        private enum OrigemConteudoWeb {
            Nenhuma,
            Site,
            HtmlLocal,
            HtmlPadrao
        }


        // =====================================================
        // CAMPOS
        // =====================================================

        private Game? _jogoCarregadoNoWebView;

        private OrigemConteudoWeb _origemConteudoAtual =
            OrigemConteudoWeb.Nenhuma;

        private CancellationTokenSource? _verificacaoSiteCts;
        private ulong? _navegacaoInicialSiteId;
        private string? _urlSiteSendoCarregada;
        private readonly HttpClient _httpClientSite =
        new HttpClient(
            new HttpClientHandler {
                AllowAutoRedirect = true
            }
        ) {
            // Pode aumentar se quiser esperar mais.
            Timeout = TimeSpan.FromSeconds(25)
        };

        private bool _podeFechar;


        private readonly KioskKeyboardService
            _kioskKeyboardService =
                new KioskKeyboardService();


        // =====================================================
        // CONSTRUTOR
        // =====================================================

        public MainWindow() {
            InitializeComponent();
        }

        // =====================================================
        // MODO TELA CHEIA
        // =====================================================

        private void AtivarTelaCheia() {
            WindowStyle =
                WindowStyle.None;

            ResizeMode =
                ResizeMode.NoResize;

            WindowState =
                WindowState.Maximized;

            ShowInTaskbar =
                false;

        }
        // =====================================================
        // WINDOW LOADED
        // =====================================================

        private async void MainWindow_Loaded(
    object sender,
    RoutedEventArgs e) {
            // =====================================================
            // MODO QUIOSQUE
            // =====================================================
            AtivarTelaCheia();
            _kioskKeyboardService
                .Iniciar();

            // =====================================================
            // ABERTURA + ATUALIZAÇÃO AUTOMÁTICA
            // =====================================================

            // O WebView fica escondido enquanto a abertura aparece
            // (ele sempre desenha por cima de tudo).
            GameWebView.Visibility = Visibility.Hidden;
            Animacoes.Abertura(MarcaAbertura, PontoAbertura);

            if (await VerificarAtualizacaoAsync()) {
                return; // vai reiniciar com a versão nova
            }


            // ESC ESC ESC fecha o jogo
            _kioskKeyboardService
                .EscPressionadoTresVezes +=
                    EncerrarJogoComEsc;


            // =====================================================
            // WEBVIEW2
            // =====================================================

            // Dados do navegador fora da pasta do programa
            // (a pasta do programa é trocada a cada atualização).
            GameWebView.CreationProperties = new CoreWebView2CreationProperties {
                UserDataFolder = Path.Combine(SegredosService.PastaDados, "WebView2")
            };

            await GameWebView
                .EnsureCoreWebView2Async();


            // Navegação
            GameWebView.CoreWebView2.NavigationStarting +=
                GameWebView_NavigationStarting;


            GameWebView.CoreWebView2.NavigationCompleted +=
                GameWebView_NavigationCompleted;


            // Downloads
            GameWebView.CoreWebView2.DownloadStarting +=
                GameWebView_DownloadStarting;


            // Nova janela / target="_blank"
            GameWebView.CoreWebView2.NewWindowRequested +=
                GameWebView_NewWindowRequested;


            // =====================================================
            // CONFIGURAÇÕES DO WEBVIEW
            // =====================================================

            GameWebView.CoreWebView2
                .Settings
                .AreDefaultContextMenusEnabled =
                    false;


            GameWebView.CoreWebView2
                .Settings
                .AreDevToolsEnabled =
                    false;


            GameWebView.CoreWebView2
                .Settings
                .IsStatusBarEnabled =
                    true;


            // =====================================================
            // VIEW MODEL
            // =====================================================

            if (
                DataContext
                is MainViewModel viewModel
            ) {
                viewModel.PropertyChanged +=
                    ViewModel_PropertyChanged;


                // Avaliação
                viewModel.SolicitarTelaAvaliacao +=
                    AbrirTelaAvaliacao;

                viewModel.SolicitarSaida += SolicitarSaida;
                // Configurações
                viewModel.SolicitarTelaConfiguracoes +=
                    AbrirTelaConfiguracoes;


                // Voltar para a tela principal
                viewModel.SolicitarTelaPrincipal +=
                    AbrirTelaPrincipal;


                // Mensagens
                viewModel.SolicitarMensagem +=
                    MostrarMensagem;


                // Trazer o Hub para frente
                viewModel.SolicitarFocoJanelaPrincipal +=
                    DarFocoAoHub;


                // Primeiro jogo
                CarregarJogoSelecionado(
                    viewModel
                );

                FecharAbertura();
                Animacoes.Pulsar(EnvoltorioJogar);

                // Baixa/atualiza os jogos do Drive em segundo plano.
                _ = viewModel.SincronizarDriveAsync();
            } else {
                FecharAbertura();
            }
        }

        // =====================================================
        // ATUALIZAÇÃO DO HUB
        // =====================================================

        private async Task<bool> VerificarAtualizacaoAsync() {
            AtualizacaoService atualizacao = new AtualizacaoService();

            if (!atualizacao.Instalado) {
                return false;
            }

            // Máquina sem internet não pode ficar presa aqui.
            using CancellationTokenSource limite = new CancellationTokenSource(TimeSpan.FromSeconds(60));

            Progress<string> progresso = new Progress<string>(texto => TextoAbertura.Text = texto);

            try {
                _podeFechar = true; // a atualização fecha o hub sozinha

                if (await atualizacao.VerificarEAplicarAsync(progresso, limite.Token)) {
                    return true;
                }
            } catch {
                // Sem internet ou GitHub fora: segue com a versão atual.
            } finally {
                _podeFechar = false;
            }

            return false;
        }

        private void FecharAbertura() {
            GameWebView.Visibility = Visibility.Visible;
            Animacoes.Sumir(Abertura, () => {
                Abertura.Visibility = Visibility.Collapsed;
                PontoAbertura.BeginAnimation(OpacityProperty, null); // para de animar escondido
            });
        }

        // =====================================================
        // ANIMAÇÕES DA TELA
        // =====================================================

        private DateTime _listaAtualizadaEm = DateTime.Now;

        private void LinhaJogo_Loaded(object sender, RoutedEventArgs e) {
            if (sender is not ListBoxItem linha) {
                return;
            }

            // Logo depois de carregar a lista, as linhas entram em cascata.
            bool emCascata = (DateTime.Now - _listaAtualizadaEm).TotalMilliseconds < 700;
            int indice = listaJogos.ItemContainerGenerator.IndexFromContainer(linha);

            Animacoes.EntrarDaEsquerda(linha, emCascata ? Math.Min(indice, 12) * 35 : 0);
        }

        private void EnvoltorioJogar_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) {
            // Botão indisponível: treme em vez de não fazer nada.
            if (!buttonJogar.IsEnabled) {
                Animacoes.Tremer(EnvoltorioJogar);
            }
        }

        private void SolicitarSaida() {
            Close();
        }

        private void AbrirTelaConfiguracoes() {
            if (
                DataContext
                is not MainViewModel viewModel
            ) {
                return;
            }


            // =====================================================
            // PRIMEIRO PEDE A SENHA
            // =====================================================

            SenhaSaidaWindow janelaSenha =
                new SenhaSaidaWindow(
                    "Acessar configurações"
                ) {
                    Owner =
                        this
                };


            bool? resultadoSenha =
                janelaSenha.ShowDialog();


            if (
                resultadoSenha != true
                ||
                !janelaSenha.SenhaCorreta
            ) {
                return;
            }


            // =====================================================
            // ABRE CONFIGURAÇÕES EM UMA JANELA PRÓPRIA
            // =====================================================

            ConfiguracaoWindow janelaConfiguracao =
                new ConfiguracaoWindow(
                    viewModel
                ) {
                    Owner =
                        this
                };


            janelaConfiguracao
                .ShowDialog();


            // Quando fechar configurações,
            // Hub volta para frente.

            DarFocoAoHub();
        }
        private void GameWebView_DownloadStarting(
    object? sender,
    CoreWebView2DownloadStartingEventArgs e) {
            // Cancela completamente o download.
            e.Cancel = true;

            // Garante que nenhuma interface padrão
            // de download seja mostrada.
            e.Handled = true;
        }

        private void GameWebView_NewWindowRequested(
    object? sender,
    CoreWebView2NewWindowRequestedEventArgs e) {
            e.Handled =
                true;


            if (
                Uri.TryCreate(
                    e.Uri,
                    UriKind.Absolute,
                    out Uri? endereco
                )
                &&
                (
                    endereco.Scheme ==
                    Uri.UriSchemeHttp
                    ||
                    endereco.Scheme ==
                    Uri.UriSchemeHttps
                )
            ) {
                GameWebView
                    .CoreWebView2
                    .Navigate(
                        endereco.AbsoluteUri
                    );
            }
        }
        private void GameWebView_NavigationStarting(
    object? sender,
    CoreWebView2NavigationStartingEventArgs e) {
            if (
                Uri.TryCreate(
                    e.Uri,
                    UriKind.Absolute,
                    out Uri? endereco
                )
            ) {
                // ==========================================
                // NÃO DEIXA ABRIR PROGRAMAS EXTERNOS
                // ==========================================

                bool protocoloPermitido =
                    endereco.Scheme == Uri.UriSchemeHttp
                    ||
                    endereco.Scheme == Uri.UriSchemeHttps
                    ||
                    endereco.Scheme == Uri.UriSchemeFile
                    ||
                    endereco.Scheme == "about"
                    ||
                    endereco.Scheme == "data"
                    ||
                    endereco.Scheme == "blob";


                if (!protocoloPermitido) {
                    e.Cancel =
                        true;

                    return;
                }
            }


            // ==========================================
            // GUARDA APENAS A NAVEGAÇÃO INICIAL DO SITE
            // ==========================================

            if (
                _origemConteudoAtual ==
                OrigemConteudoWeb.Site
                &&
                _navegacaoInicialSiteId == null
                &&
                _urlSiteSendoCarregada != null
                &&
                e.Uri.Equals(
                    _urlSiteSendoCarregada,
                    StringComparison.OrdinalIgnoreCase
                )
            ) {
                _navegacaoInicialSiteId =
                    e.NavigationId;
            }
        }
        // =====================================================
        // ESC ESC ESC
        // =====================================================

        private void EncerrarJogoComEsc() {
            Dispatcher.BeginInvoke(() => {
                if (
                    DataContext
                    is MainViewModel viewModel
                    &&
                    viewModel.JogoEmExecucao
                ) {
                    viewModel
                        .EncerrarJogoAtual();
                }
            });
        }


        // =====================================================
        // FOCO DO HUB
        // =====================================================

        private void DarFocoAoHub() {
            if (
                WindowState ==
                WindowState.Minimized
            ) {
                WindowState =
                    WindowState.Maximized;
            }


            Show();


            Topmost =
                true;


            Activate();

            Focus();


            Topmost =
                false;
        }


        // =====================================================
        // TELA PRINCIPAL
        // =====================================================

        private void AbrirTelaPrincipal() {
            FramePrincipal.Visibility =
                Visibility.Collapsed;


            GameWebView.Visibility =
                Visibility.Visible;
        }


        // =====================================================
        // MENSAGEM
        // =====================================================

        private void MostrarMensagem(
            string mensagem) {
            TextoAviso.Text = mensagem;
            Animacoes.MostrarAviso(Aviso, Frase);
        }


        // =====================================================
        // AVALIAÇÃO
        // =====================================================

        private void AbrirTelaAvaliacao() {
            if (
                DataContext
                is not MainViewModel viewModel
            ) {
                return;
            }


            GameWebView.Visibility =
                Visibility.Collapsed;


            FramePrincipal.Visibility =
                Visibility.Visible;


            FramePrincipal.Navigate(
                new AvaliacaoPage(
                    viewModel
                )
            );
        }


        // =====================================================
        // JOGO SELECIONADO ALTERADO
        // =====================================================

        private void ViewModel_PropertyChanged(
            object? sender,
            PropertyChangedEventArgs e) {
            if (e.PropertyName == nameof(MainViewModel.Sincronizando) && sender is MainViewModel vm) {
                if (vm.Sincronizando) {
                    Animacoes.Girar(GiroStatus);
                } else {
                    GiroStatus.BeginAnimation(RotateTransform.AngleProperty, null);
                    _listaAtualizadaEm = DateTime.Now;
                }

                return;
            }

            if (
                e.PropertyName !=
                nameof(
                    MainViewModel.JogoSelecionado
                )
            ) {
                return;
            }


            if (
                sender
                is not MainViewModel viewModel
            ) {
                return;
            }


            AbrirTelaPrincipal();

            Animacoes.TrocarCabecalho(Cabecalho);

            CarregarJogoSelecionado(
                viewModel
            );
        }


        // =====================================================
        // CARREGAR JOGO SELECIONADO
        // =====================================================

        private void CarregarJogoSelecionado(
    MainViewModel viewModel) {
            Game? jogo =
                viewModel.JogoSelecionado;


            if (jogo == null) {
                return;
            }


            // Cancela a tentativa do jogo anterior.
            _verificacaoSiteCts?.Cancel();

            _verificacaoSiteCts?.Dispose();

            _verificacaoSiteCts =
                null;


            _navegacaoInicialSiteId =
                null;

            _urlSiteSendoCarregada =
                null;


            _jogoCarregadoNoWebView =
                jogo;


            // ==========================================
            // PRIMEIRO MOSTRA ALGO IMEDIATAMENTE
            // ==========================================

            CarregarHtmlLocalOuPadrao(
                jogo
            );


            // ==========================================
            // DEPOIS TENTA O SITE EM SEGUNDO PLANO
            // ==========================================

            if (
                string.IsNullOrWhiteSpace(
                    jogo.SiteGame
                )
            ) {
                return;
            }


            if (
                !Uri.TryCreate(
                    jogo.SiteGame,
                    UriKind.Absolute,
                    out Uri? site
                )
            ) {
                return;
            }


            if (
                site.Scheme != Uri.UriSchemeHttp
                &&
                site.Scheme != Uri.UriSchemeHttps
            ) {
                return;
            }


            _verificacaoSiteCts =
                new CancellationTokenSource();


            _ = TentarAbrirSiteAsync(
                jogo,
                site,
                _verificacaoSiteCts.Token
            );
        }
        private async Task TentarAbrirSiteAsync(
    Game jogo,
    Uri site,
    CancellationToken cancellationToken) {
            try {
                using HttpRequestMessage requisicao =
                    new HttpRequestMessage(
                        HttpMethod.Get,
                        site
                    );


                using HttpResponseMessage resposta =
                    await _httpClientSite.SendAsync(
                        requisicao,
                        HttpCompletionOption.ResponseHeadersRead,
                        cancellationToken
                    );


                if (!resposta.IsSuccessStatusCode) {
                    return;
                }


                if (cancellationToken.IsCancellationRequested) {
                    return;
                }


                // Muito importante:
                // enquanto esperávamos, o usuário pode ter
                // selecionado outro jogo.

                if (
                    _jogoCarregadoNoWebView == null
                    ||
                    !_jogoCarregadoNoWebView
                        .PastaGame
                        .Equals(
                            jogo.PastaGame,
                            StringComparison.OrdinalIgnoreCase
                        )
                ) {
                    return;
                }


                // ==========================================
                // SITE RESPONDEU
                //
                // Agora, e somente agora, trocamos
                // o HTML atual pelo site.
                // ==========================================

                _origemConteudoAtual =
                    OrigemConteudoWeb.Site;


                _urlSiteSendoCarregada =
                    site.AbsoluteUri;


                _navegacaoInicialSiteId =
                    null;


                GameWebView.CoreWebView2.Navigate(
                    site.AbsoluteUri
                );
            } catch (OperationCanceledException) {
                // Usuário mudou de jogo
                // ou a janela foi encerrada.
            } catch (HttpRequestException) {
                // Sem internet, DNS, servidor fora etc.
                //
                // Não fazemos absolutamente nada.
                //
                // O HTML local/padrão continua na tela.
            } catch {
                // Também mantém o fallback atual.
            }
        }
        // =====================================================
        // 2. HTML LOCAL
        // =====================================================

        private void CarregarHtmlLocalOuPadrao(
    Game jogo) {
            if (
                !string.IsNullOrWhiteSpace(
                    jogo.HtmlGame
                )
                &&
                File.Exists(
                    jogo.HtmlGame
                )
            ) {
                try {
                    _origemConteudoAtual =
                        OrigemConteudoWeb.HtmlLocal;


                    GameWebView.Source =
                        new Uri(
                            jogo.HtmlGame,
                            UriKind.Absolute
                        );


                    return;
                } catch {
                    // Continua para o padrão.
                }
            }


            CarregarHtmlPadrao(
                jogo
            );
        }
        // =====================================================
        // 3. HTML PADRÃO
        // =====================================================

        private void CarregarHtmlPadrao(Game jogo) {
            _origemConteudoAtual =
                OrigemConteudoWeb.HtmlPadrao;


            GameWebView.NavigateToString(
                jogo.ConteudoHtmlGame
            );
        }
        // =====================================================
        // NAVEGAÇÃO FINALIZADA
        // =====================================================

        private void GameWebView_NavigationCompleted(
    object? sender,
    CoreWebView2NavigationCompletedEventArgs e) {
            if (
                _origemConteudoAtual !=
                OrigemConteudoWeb.Site
            ) {
                return;
            }


            // Não é a navegação inicial que nós iniciamos.
            //
            // Pode ser um clique do próprio site,
            // JavaScript, redirecionamento posterior etc.
            if (
                _navegacaoInicialSiteId == null
                ||
                e.NavigationId !=
                _navegacaoInicialSiteId.Value
            ) {
                return;
            }


            _navegacaoInicialSiteId =
                null;


            bool deuErro =
                !e.IsSuccess
                ||
                e.HttpStatusCode >= 400;


            if (!deuErro) {
                // Site abriu.
                //
                // Acabou.
                //
                // Não ficamos mais testando/recarregando.
                return;
            }


            // ==========================================
            // WEBVIEW NÃO CONSEGUIU ABRIR
            // ==========================================

            Game? jogo =
                _jogoCarregadoNoWebView;


            if (jogo == null) {
                return;
            }


            CarregarHtmlLocalOuPadrao(
                jogo
            );
        }
        // =====================================================
        // FECHANDO O HUB
        // =====================================================

        private void MainWindow_Closing(
            object? sender,
            CancelEventArgs e) {
            if (_podeFechar) {
                return;
            }


            SenhaSaidaWindow janelaSenha =
                new SenhaSaidaWindow {
                    Owner =
                        this
                };


            bool? resultado =
                janelaSenha.ShowDialog();


            if (
                resultado == true
                &&
                janelaSenha.SenhaCorreta
            ) {
                _podeFechar =
                    true;


                e.Cancel =
                    false;


                return;
            }


            e.Cancel =
                true;
        }


        // =====================================================
        // HUB FECHADO
        // =====================================================

        private void MainWindow_Closed(
            object? sender,
            EventArgs e) {
            _kioskKeyboardService
                .EscPressionadoTresVezes -=
                    EncerrarJogoComEsc;


            if (
                GameWebView.CoreWebView2
                != null
            ) {
                GameWebView.CoreWebView2.NavigationCompleted -=
                    GameWebView_NavigationCompleted;

                GameWebView.CoreWebView2.NavigationStarting -=
                    GameWebView_NavigationStarting;

                GameWebView.CoreWebView2.DownloadStarting -=
                    GameWebView_DownloadStarting;

                GameWebView.CoreWebView2.NewWindowRequested -=
                    GameWebView_NewWindowRequested;
            }


            _kioskKeyboardService
                .Parar();
        }

        private void Window_StateChanged(object sender, EventArgs e) {
            if (DataContext is not MainViewModel viewModel) {
                return;
            }

            if (viewModel.JogoEmExecucao) {
                return;
            }

            if (WindowState != WindowState.Maximized) {
                WindowState =
                    WindowState.Maximized;
            }
        }
    }
}