using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GrafhoGameHub.Converter;
using GrafhoGameHub.Model;
using GrafhoGameHub.Service;
using GrafhoGameHub.Service.Dados;
using GrafhoGameHub.View;
using GrafhoGameHub.ViewModel;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace GrafhoGameHub {
    public partial class MainWindow : Window {
        private enum OrigemConteudoWeb { Nenhuma, Site, HtmlLocal, HtmlPadrao }

        private Game? _jogoCarregadoNoWebView;
        private OrigemConteudoWeb _origemConteudoAtual = OrigemConteudoWeb.Nenhuma;
        private CancellationTokenSource? _verificacaoSiteCts;
        private ulong? _navegacaoInicialSiteId;
        private string? _urlSiteSendoCarregada;
        private bool _webViewPronto;

        private readonly HttpClient _httpClientSite = RedeService.CriarCliente(TimeSpan.FromSeconds(25));

        private bool _podeFechar;
        private bool _atualizando;

        private readonly KioskKeyboardService _kioskKeyboardService = new KioskKeyboardService();
        private readonly OciosidadeService _ociosidade = new OciosidadeService();
        private readonly AtualizacaoService _atualizacao = new AtualizacaoService();
        private readonly DispatcherTimer _timerFrente = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        private readonly DispatcherTimer _timerVitrine = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
        private CancellationTokenSource? _manutencaoCts;

        private MainViewModel ViewModel => (MainViewModel)DataContext;

        public MainWindow() {
            InitializeComponent();
        }

        // =====================================================
        // ABERTURA
        // =====================================================

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e) {
            AtivarTelaCheia();
            DarFocoAoHub(); // quiosque abre na frente de tudo

            MainViewModel vm = ViewModel;
            ConfiguracaoHub config = vm.Configuracao;

            QuiosqueService.Aplicar(config, new ConfiguracaoService());
            AplicarTravas(config);

            _kioskKeyboardService.Iniciar();
            _kioskKeyboardService.EscPressionadoTresVezes += EncerrarJogoComEsc;
            // Enquanto um jogo roda, liga também a leitura de reserva do ESC.
            ViewModel.PropertyChanged += (_, ev) => {
                if (ev.PropertyName == nameof(MainViewModel.JogoEmExecucao)) {
                    _kioskKeyboardService.VigiarEsc = ViewModel.JogoEmExecucao;
                }
            };

            AtualizacaoService.AntesDeReiniciar += () => Dispatcher.Invoke(() => {
                _podeFechar = true;
                QuiosqueService.AutorizarSaida();
            });

            // A abertura toca enquanto o navegador interno carrega.
            GameWebView.Visibility = Visibility.Hidden;
            // Abertura sorteada (página animada com som). Sem WebView2,
            // cai na abertura simples desenhada pelo próprio WPF.
            Task navegador = IniciarWebViewAsync();
            if (!await TocarAberturaAsync(EscolherAbertura())) {
                await Animacoes.Abertura(Abertura, LetrasAbertura, PontoAbertura, FaixaAbertura, TextoAbertura);
            }
            await navegador;

            vm.PropertyChanged += ViewModel_PropertyChanged;
            vm.SolicitarTelaAvaliacao += AbrirTelaAvaliacao;
            vm.SolicitarSaida += () => Close();
            vm.SolicitarTelaConfiguracoes += AbrirTelaConfiguracoes;
            vm.SolicitarTelaPrincipal += AbrirTelaPrincipal;
            vm.SolicitarMensagem += MostrarMensagem;
            vm.SolicitarFocoJanelaPrincipal += DarFocoAoHub;
            vm.AbrirJogoNavegador = AbrirJogoNavegadorAsync;
            vm.FecharJogoNavegador = () => _janelaJogoNavegador?.Close();
            vm.JogoEmExecucaoMudou += JogoEmExecucaoMudou;

            CarregarJogoSelecionado(vm);
            FecharAbertura();
            Animacoes.Pulsar(EnvoltorioJogar);

            // Ociosidade: vitrine + manutenção.
            _ociosidade.Limite = TimeSpan.FromMinutes(Math.Max(1, config.MinutosParaOcioso));
            _ociosidade.Pausado = () => vm.JogoEmExecucao || OwnedWindows.Count > 0 || _atualizando || _tocandoAbertura;
            _ociosidade.EntrouOcioso += EntrarModoOcioso;
            _ociosidade.SaiuOcioso += SairModoOcioso;
            _ociosidade.Iniciar();

            _timerFrente.Tick += (_, _) => ManterNaFrente();
            _timerFrente.Start();
            _timerVitrine.Tick += (_, _) => TrocarVitrine();
            VideoVitrine.MediaEnded += (_, _) => TrocarVitrine();
            VideoVitrine.MediaFailed += (_, _) => {
                if (_videoAtual != null) VitrineVideos.GuardarDuracao(_videoAtual, -1);   // não sorteia mais
                TrocarVitrine();
            };

            // Tudo em segundo plano: ninguém espera para jogar.
            _ = TarefasDeFundoAoAbrirAsync();
        }

        private async Task TarefasDeFundoAoAbrirAsync() {
            await ViewModel.SincronizarDriveAsync();

            // Baixa a versão nova sem instalar (instala quando ficar ocioso).
            try {
                if (await _atualizacao.BaixarEmSegundoPlanoAsync(null, CancellationToken.None)) {
                    TelemetriaService.Registrar("Sistema", "Atualizacao baixada", detalhes: AtualizacaoService.VersaoPronta);
                }
            } catch (Exception ex) {
                TelemetriaService.Registrar("Erro", "Erro ao baixar atualizacao", detalhes: ex.GetBaseException().Message);
            }

            await ViewModel.EnviarDadosAsync();
        }

        private async Task IniciarWebViewAsync() {
            try {
                // Dados do navegador fora da pasta do programa
                // (a pasta do programa é trocada a cada atualização).
                GameWebView.CreationProperties = PropriedadesNavegador();

                await GameWebView.EnsureCoreWebView2Async();

                CoreWebView2 web = GameWebView.CoreWebView2;
                web.NavigationStarting += GameWebView_NavigationStarting;
                web.NavigationCompleted += GameWebView_NavigationCompleted;
                web.DownloadStarting += (_, a) => { a.Cancel = true; a.Handled = true; };
                web.NewWindowRequested += GameWebView_NewWindowRequested;
                web.BasicAuthenticationRequested += (_, a) => {
                    ConfiguracaoHub c = ViewModel.Configuracao;
                    if (c.ProxyModo == "manual" && !string.IsNullOrWhiteSpace(c.ProxyUsuario)) {
                        a.Response.UserName = c.ProxyUsuario;
                        a.Response.Password = RedeService.LerSenhaProxy(c);
                    } else {
                        a.Cancel = true; // nunca abre janela pedindo login
                    }
                };
                web.Settings.AreDefaultContextMenusEnabled = false;
                web.Settings.AreDevToolsEnabled = false;
                web.Settings.IsStatusBarEnabled = false;
                web.Settings.IsZoomControlEnabled = false;

                _webViewPronto = true;
            } catch (Exception ex) {
                // PC sem o WebView2: o hub funciona, só sem a página do jogo.
                _webViewPronto = false;
                GameWebView.Visibility = Visibility.Collapsed;
                SemNavegador.Visibility = Visibility.Visible;
                TelemetriaService.Registrar("Erro", "WebView2 indisponivel", detalhes: ex.GetBaseException().Message);
            }
        }

        // As duas WebView2 (página do jogo e abertura) precisam das MESMAS opções.
        // =====================================================
        // JOGO DE NAVEGADOR (.html) EM TELA CHEIA
        // =====================================================

        private JogoNavegadorWindow? _janelaJogoNavegador;

        private Task AbrirJogoNavegadorAsync(string arquivo) {
            TaskCompletionSource fim = new();
            _janelaJogoNavegador = new JogoNavegadorWindow(arquivo, PropriedadesNavegador()) { Owner = this };
            _janelaJogoNavegador.Closed += (_, _) => {
                _janelaJogoNavegador = null;
                fim.TrySetResult();
            };
            _janelaJogoNavegador.Show();
            _janelaJogoNavegador.Activate();
            return fim.Task;
        }

        private CoreWebView2CreationProperties PropriedadesNavegador() {
            return new CoreWebView2CreationProperties {
                UserDataFolder = Path.Combine(SegredosService.PastaDados, "WebView2"),
                AdditionalBrowserArguments = ("--autoplay-policy=no-user-gesture-required " + ArgumentosProxyNavegador()).Trim()
            };
        }

        // =====================================================
        // ABERTURA ANIMADA (Abertura\aberturas.html)
        // =====================================================

        public const int QuantidadeAberturas = 6;
        private bool _tocandoAbertura;

        // Fixa (configurada) ou sorteada sem repetir a última.
        private int EscolherAbertura() {
            ConfiguracaoService servico = new ConfiguracaoService();
            ConfiguracaoHub c = servico.Carregar();

            if (c.Abertura is >= 1 and <= QuantidadeAberturas) {
                return c.Abertura;
            }

            // 0 = a própria página sorteia entre todas (as 6 + as feitas no editor),
            // sem repetir a última, e avisa qual tocou ("v:N").
            return 0;
        }

        private void GuardarUltimaAbertura(int v) {
            try {
                ConfiguracaoService servico = new ConfiguracaoService();
                ConfiguracaoHub c = servico.Carregar();
                c.UltimaAbertura = v;
                servico.Salvar(c);
                ViewModel.Configuracao.UltimaAbertura = v;
            } catch {
            }
        }

        // Toca a abertura por cima de tudo; volta quando acabar (ou pularem).
        public async Task<bool> TocarAberturaAsync(int versao) {
            string arquivo = AberturaArquivos.Pagina;

            if (!File.Exists(arquivo) || _tocandoAbertura) {
                return false;
            }

            _tocandoAbertura = true;
            bool som = ViewModel.Configuracao.SomAbertura;

            try {
                if (AberturaWeb.CoreWebView2 == null) {
                    AberturaWeb.CreationProperties = PropriedadesNavegador();
                }

                AberturaWeb.Visibility = Visibility.Visible;
                await AberturaWeb.EnsureCoreWebView2Async();

                CoreWebView2 web = AberturaWeb.CoreWebView2;
                web.Settings.AreDefaultContextMenusEnabled = false;
                web.Settings.AreDevToolsEnabled = false;
                web.Settings.IsStatusBarEnabled = false;

                TaskCompletionSource fim = new TaskCompletionSource();
                void AoReceber(object? s, CoreWebView2WebMessageReceivedEventArgs a) {
                    string msg = a.TryGetWebMessageAsString() ?? "";

                    if (msg.StartsWith("v:") && int.TryParse(msg[2..], out int tocada)) {
                        versao = tocada;
                        GuardarUltimaAbertura(tocada);
                        return;
                    }

                    fim.TrySetResult();
                }
                web.WebMessageReceived += AoReceber;

                web.Navigate($"{new Uri(arquivo).AbsoluteUri}?hub=1&v={versao}&ult={ViewModel.Configuracao.UltimaAbertura}&som={(som ? 1 : 0)}");
                AberturaWeb.Focus();

                await Task.WhenAny(fim.Task, Task.Delay(TimeSpan.FromSeconds(25)));

                web.WebMessageReceived -= AoReceber;
                web.Navigate("about:blank"); // para o som
                TelemetriaService.Registrar("Sistema", "Abertura exibida", detalhes: versao.ToString());
                return true;
            } catch (Exception ex) {
                TelemetriaService.Registrar("Erro", "Abertura animada falhou", detalhes: ex.GetBaseException().Message);
                return false;
            } finally {
                AberturaWeb.Visibility = Visibility.Collapsed;
                _tocandoAbertura = false;
            }
        }

        // Botão "Assistir" das configurações.
        public async Task MostrarAberturaAsync(int versao) {
            if (versao < 1 || versao > QuantidadeAberturas) {
                versao = Random.Shared.Next(1, QuantidadeAberturas + 1);
            }

            MostrarWebView(false);
            await TocarAberturaAsync(versao);
            MostrarWebView(true);
            DarFocoAoHub();
        }

        private string? ArgumentosProxyNavegador() {
            ConfiguracaoHub c = ViewModel.Configuracao;

            if (c.ProxyModo == "manual" && !string.IsNullOrWhiteSpace(c.ProxyEndereco)) {
                return $"--proxy-server=\"{c.ProxyEndereco.Trim()}\"";
            }

            return c.ProxyModo == "nenhum" ? "--no-proxy-server" : null;
        }

        private void FecharAbertura() {
            MostrarWebView(true);
            Animacoes.Sumir(Abertura, () => {
                Abertura.Visibility = Visibility.Collapsed;
                PontoAbertura.BeginAnimation(OpacityProperty, null);
            });
        }

        private void MostrarWebView(bool mostrar) {
            if (_webViewPronto) {
                GameWebView.Visibility = mostrar && FramePrincipal.Visibility != Visibility.Visible
                    ? Visibility.Visible
                    : Visibility.Hidden;
            }
        }

        // =====================================================
        // TELA CHEIA E TRAVAS (modo admin)
        // =====================================================

        private void AtivarTelaCheia() {
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
            ShowInTaskbar = false;
        }

        private void AplicarTravas(ConfiguracaoHub c) {
            // Windows, Alt+Tab, Ctrl+Esc: SEMPRE bloqueados (ninguém sai do hub).
            _kioskKeyboardService.BloquearAtalhos = true;

            // Rodando pelo Visual Studio (depurador) não liga o guardião,
            // para não reabrir o hub enquanto você programa.
            if (c.ModoAdmin && c.ReabrirSeFechar && !System.Diagnostics.Debugger.IsAttached) {
                QuiosqueService.IniciarGuardiao();
            } else {
                QuiosqueService.AutorizarSaida(); // guardião antigo (se houver) não reabre
            }
        }

        public void ConfiguracoesAlteradas() {
            ConfiguracaoHub c = ViewModel.Configuracao;
            _ociosidade.Limite = TimeSpan.FromMinutes(Math.Max(1, c.MinutosParaOcioso));
        }

        // Depois de salvar as configurações: liga/desliga o guardião.
        public void ReaplicarTravas() {
            AplicarTravas(ViewModel.Configuracao);
            ConfiguracoesAlteradas();
        }

        // Algo tirou o hub da frente (janela de aviso, explorador...)? Volta.
        private void ManterNaFrente() {
            ConfiguracaoHub c = ViewModel.Configuracao;

            if (c.ModoAdmin && c.ManterNaFrente && !ViewModel.JogoEmExecucao && OwnedWindows.Count == 0 && !IsActive) {
                DarFocoAoHub();
            }

            if (WindowState != WindowState.Maximized && !ViewModel.JogoEmExecucao) {
                WindowState = WindowState.Maximized;
            }
        }

        private void DarFocoAoHub() {
            if (WindowState == WindowState.Minimized) {
                WindowState = WindowState.Maximized;
            }

            Show();
            Topmost = true;
            Activate();
            Focus();
            Topmost = false;
            FocarJogoSelecionado();
        }

        // Teclado: o foco fica no jogo selecionado da lista (setas trocam, Enter joga, Tab passa para os botões).
        private void FocarJogoSelecionado() {
            Dispatcher.BeginInvoke(() => {
                if (listaJogos.SelectedItem != null && listaJogos.ItemContainerGenerator.ContainerFromItem(listaJogos.SelectedItem) is ListBoxItem item) {
                    item.Focus();
                } else {
                    listaJogos.Focus();
                }
            }, DispatcherPriority.Input);
        }

        private void JogoEmExecucaoMudou(bool rodando) {
            // Enquanto um jogo roda: hub quieto (sem animação, navegador com pouca memória).
            if (rodando) {
                Animacoes.PararPulso(EnvoltorioJogar);
            } else {
                Animacoes.Pulsar(EnvoltorioJogar);
            }

            // (Antes o navegador interno ia para "pouca memória" durante o jogo,
            // mas na volta ele recarregava tudo e o hub travava uns segundos.)
        }

        // =====================================================
        // MODO OCIOSO (vitrine + manutenção)
        // =====================================================

        private void EntrarModoOcioso() {
            TelemetriaService.Registrar("Sistema", "Entrou em modo ocioso");

            FecharTelaAvaliacao();   // ninguém mexendo: avaliação aberta conta como pulada
            ViewModel.SortearCapas();
            AbrirTelaPrincipal();

            MostrarWebView(false);
            TelaOciosa.Visibility = Visibility.Visible;
            TelaOciosa.Opacity = 1;
            TrocarVitrine();
            _timerVitrine.Start();
            Animacoes.PulsarChamada(ChamadaVitrine);
            Animacoes.Girar(GiroVitrine);

            _manutencaoCts = new CancellationTokenSource();
            _ = VitrineVideos.MedirNovosAsync(ViewModel.Jogos, _manutencaoCts.Token);
            _ = ManutencaoOciosaAsync(_manutencaoCts.Token);
        }

        private void SairModoOcioso() {
            TelemetriaService.Registrar("Sistema", "Saiu do modo ocioso");

            _manutencaoCts?.Cancel();
            _timerVitrine.Stop();
            PararVideoVitrine();
            Animacoes.PararVitrine(ImagemVitrine, ChamadaVitrine, GiroVitrine);

            Animacoes.Sumir(TelaOciosa, () => {
                TelaOciosa.Visibility = Visibility.Collapsed;
                MostrarWebView(true);
            });
        }

        // Enquanto ninguém usa: atualiza o hub, os jogos e manda os dados.
        // Repete a cada 30 min se continuar ocioso.
        private async Task ManutencaoOciosaAsync(CancellationToken ct) {
            try {
                while (!ct.IsCancellationRequested) {
                    StatusVitrine.Text = "Procurando versão nova do hub";
                    try {
                        bool pronta = await _atualizacao.BaixarEmSegundoPlanoAsync(
                            new Progress<ProgressoAtualizacao>(p => StatusVitrine.Text = p.Porcentagem is int n ? $"Baixando hub {p.VersaoNova}: {n}%" : p.Texto),
                            ct);

                        // Ninguém mexendo e versão pronta: instala agora.
                        if (pronta && _ociosidade.Ocioso && !ViewModel.JogoEmExecucao) {
                            await MostrarTelaAtualizacaoEInstalarAsync(focar: false);
                            return;
                        }
                    } catch (Exception ex) when (ex is not OperationCanceledException) {
                        TelemetriaService.Registrar("Erro", "Erro ao atualizar no ocioso", detalhes: ex.GetBaseException().Message);
                    }

                    StatusVitrine.Text = "Atualizando jogos do Drive";
                    await ViewModel.SincronizarDriveAsync();
                    ct.ThrowIfCancellationRequested();

                    StatusVitrine.Text = "Enviando avaliações e logs";
                    StatusVitrine.Text = await ViewModel.EnviarDadosAsync(new Progress<string>(t => StatusVitrine.Text = t));

                    await Task.Delay(TimeSpan.FromMinutes(30), ct);
                    ViewModel.SortearCapas();
                }
            } catch (OperationCanceledException) {
            }
        }

        private string? _videoAtual;

        private void TrocarVitrine() {
            List<Game> jogos = ViewModel.Jogos.ToList();
            if (jogos.Count == 0 || TelaOciosa.Visibility != Visibility.Visible) {
                return;
            }

            (Game jogo, string? video) = VitrineVideos.Sortear(jogos);
            NomeVitrine.Text = jogo.NomeGame;

            if (video != null && File.Exists(video)) {
                // vídeo roda inteiro: a troca vem no fim dele (MediaEnded), não pelo timer
                _timerVitrine.Stop();
                _videoAtual = video;
                ImagemVitrine.Visibility = Visibility.Collapsed;
                VeuVitrine.Opacity = 0.2;
                VideoVitrine.Source = new Uri(video);
                VideoVitrine.Visibility = Visibility.Visible;
                VideoVitrine.Play();
                TelemetriaService.Registrar("Vitrine", "Video", detalhes: jogo.NomeGame, dados: new() { ["video"] = Path.GetFileName(video) });
                Animacoes.VitrineNome(NomeVitrine);
                VideoVitrine.Opacity = 0.75;
                return;
            }

            PararVideoVitrine();
            _timerVitrine.Start();
            ImagemVitrine.Source = new CaminhoImagemConverter().Convert(jogo.IconeGame!, typeof(ImageSource), "1280", System.Globalization.CultureInfo.InvariantCulture) as ImageSource;
            Animacoes.Vitrine(ImagemVitrine, NomeVitrine);
        }

        private void PararVideoVitrine() {
            _videoAtual = null;
            VideoVitrine.Stop();
            VideoVitrine.Source = null;
            VideoVitrine.Visibility = Visibility.Collapsed;
            ImagemVitrine.Visibility = Visibility.Visible;
            VeuVitrine.Opacity = 0.45;
        }

        // =====================================================
        // ATUALIZAÇÃO (tela cheia só quando ninguém está usando
        // ou quando alguém pede "Focar na atualização")
        // =====================================================

        public async Task<string> FocarAtualizacaoAsync() {
            if (!_atualizacao.Instalado) {
                return "A atualização automática só funciona na versão instalada pelo Setup.";
            }

            return await MostrarTelaAtualizacaoEInstalarAsync(focar: true);
        }

        private async Task<string> MostrarTelaAtualizacaoEInstalarAsync(bool focar) {
            if (_atualizando || ViewModel.JogoEmExecucao) {
                return "Agora não dá: tem um jogo aberto.";
            }

            _atualizando = true;
            MostrarWebView(false);
            TelaAtualizacao.Visibility = Visibility.Visible;
            Animacoes.EntrarAtualizacao(TelaAtualizacao, ListrasAtualizacao);
            VersoesAtualizacao.Text = $"v{_atualizacao.VersaoAtual}  →  v{AtualizacaoService.VersaoPronta ?? "?"}";

            try {
                Progress<ProgressoAtualizacao> progresso = new Progress<ProgressoAtualizacao>(p => {
                    TextoAtualizacao.Text = p.Texto;
                    if (p.VersaoNova != null) {
                        VersoesAtualizacao.Text = $"v{_atualizacao.VersaoAtual}  →  v{p.VersaoNova}";
                    }
                    if (p.Porcentagem is int n) {
                        Animacoes.Porcentagem(PorcentagemAtualizacao, BarraAtualizacao, n);
                    }
                });

                using CancellationTokenSource limite = new CancellationTokenSource(TimeSpan.FromMinutes(focar ? 30 : 10));
                bool vaiReiniciar = await _atualizacao.FocarAsync(progresso, limite.Token);

                if (!vaiReiniciar) {
                    return $"Já está na versão mais nova ({_atualizacao.VersaoAtual}).";
                }

                return "Reiniciando com a versão nova";
            } catch (Exception ex) {
                TelemetriaService.Registrar("Erro", "Erro na atualizacao", detalhes: ex.GetBaseException().Message);
                return "Não foi possível atualizar agora: " + ex.GetBaseException().Message;
            } finally {
                _atualizando = false;
                Animacoes.Sumir(TelaAtualizacao, () => {
                    TelaAtualizacao.Visibility = Visibility.Collapsed;
                    ListrasAtualizacao.BeginAnimation(TranslateTransform.XProperty, null);
                    if (TelaOciosa.Visibility != Visibility.Visible) {
                        MostrarWebView(true);
                    }
                });
            }
        }

        // =====================================================
        // CONFIGURAÇÕES
        // =====================================================

        private void AbrirTelaConfiguracoes() {
            SenhaSaidaWindow janelaSenha = new SenhaSaidaWindow("Acessar configurações") { Owner = this };

            if (janelaSenha.ShowDialog() != true || !janelaSenha.SenhaCorreta) {
                return;
            }

            new ConfiguracaoWindow(ViewModel, this) { Owner = this }.ShowDialog();
            ConfiguracoesAlteradas();
            DarFocoAoHub();
        }

        // =====================================================
        // ANIMAÇÕES DA TELA PRINCIPAL
        // =====================================================

        private DateTime _listaAtualizadaEm = DateTime.Now;

        private void LinhaJogo_Loaded(object sender, RoutedEventArgs e) {
            if (sender is not ListBoxItem linha) {
                return;
            }

            bool emCascata = (DateTime.Now - _listaAtualizadaEm).TotalMilliseconds < 700;
            int indice = listaJogos.ItemContainerGenerator.IndexFromContainer(linha);

            Animacoes.EntrarDaEsquerda(linha, emCascata ? Math.Min(indice, 12) * 35 : 0);
        }

        // Enter na lista = jogar (dá para usar o hub só com Tab, setas, Enter e Esc).
        private void ListaJogos_KeyDown(object sender, KeyEventArgs e) {
            if (e.Key == Key.Enter && ViewModel.JogarCommand.CanExecute(null)) {
                ViewModel.JogarCommand.Execute(null);
                e.Handled = true;
            }
        }

        private void EnvoltorioJogar_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) {
            if (!buttonJogar.IsEnabled) {
                Animacoes.Tremer(EnvoltorioJogar);
            }
        }

        private void MostrarMensagem(string mensagem) {
            TextoAviso.Text = mensagem;
            Animacoes.MostrarAviso(Aviso, Frase);
        }

        // =====================================================
        // TELAS (página do jogo / avaliação)
        // =====================================================

        private void AbrirTelaPrincipal() {
            FramePrincipal.Visibility = Visibility.Collapsed;
            if (TelaOciosa.Visibility != Visibility.Visible && TelaAtualizacao.Visibility != Visibility.Visible) {
                MostrarWebView(true);
            }
        }

        private AvaliacaoWindow? _janelaAvaliacao;

        private void AbrirTelaAvaliacao() {
            if (_janelaAvaliacao != null) {
                return;
            }

            // depois do fluxo de quem chamou (fim do jogo), para não travar no ShowDialog
            Dispatcher.BeginInvoke(() => {
                if (_janelaAvaliacao != null || TelaOciosa.Visibility == Visibility.Visible) {
                    return;
                }

                _janelaAvaliacao = new AvaliacaoWindow(ViewModel) { Owner = this };
                _janelaAvaliacao.ShowDialog();
                _janelaAvaliacao = null;
                AbrirTelaPrincipal();
                DarFocoAoHub();
            });
        }

        private void FecharTelaAvaliacao() => _janelaAvaliacao?.Close();

        private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e) {
            if (e.PropertyName == nameof(MainViewModel.Sincronizando)) {
                if (ViewModel.Sincronizando) {
                    Animacoes.Girar(GiroStatus);
                } else {
                    GiroStatus.BeginAnimation(RotateTransform.AngleProperty, null);
                    _listaAtualizadaEm = DateTime.Now;
                }

                return;
            }

            if (e.PropertyName != nameof(MainViewModel.JogoSelecionado)) {
                return;
            }

            Animacoes.TrocarCabecalho(Cabecalho);
            CarregarJogoSelecionado(ViewModel);
        }

        // =====================================================
        // PÁGINA DO JOGO: HTML local/padrão na hora e o site
        // em segundo plano (só troca se o site responder)
        // =====================================================

        private void CarregarJogoSelecionado(MainViewModel viewModel) {
            Game? jogo = viewModel.JogoSelecionado;

            if (jogo == null || !_webViewPronto) {
                return;
            }

            _verificacaoSiteCts?.Cancel();
            _verificacaoSiteCts?.Dispose();
            _verificacaoSiteCts = null;
            _navegacaoInicialSiteId = null;
            _urlSiteSendoCarregada = null;
            _jogoCarregadoNoWebView = jogo;

            CarregarHtmlLocalOuPadrao(jogo);

            if (Uri.TryCreate(jogo.SiteGame, UriKind.Absolute, out Uri? site)
                && (site.Scheme == Uri.UriSchemeHttp || site.Scheme == Uri.UriSchemeHttps)) {
                _verificacaoSiteCts = new CancellationTokenSource();
                _ = TentarAbrirSiteAsync(jogo, site, _verificacaoSiteCts.Token);
            }
        }

        private async Task TentarAbrirSiteAsync(Game jogo, Uri site, CancellationToken ct) {
            try {
                using HttpResponseMessage resposta = await _httpClientSite.GetAsync(site, HttpCompletionOption.ResponseHeadersRead, ct);

                if (!resposta.IsSuccessStatusCode || ct.IsCancellationRequested) {
                    return;
                }

                // Enquanto esperava, a pessoa pode ter trocado de jogo.
                if (_jogoCarregadoNoWebView == null
                    || !_jogoCarregadoNoWebView.PastaGame.Equals(jogo.PastaGame, StringComparison.OrdinalIgnoreCase)) {
                    return;
                }

                _origemConteudoAtual = OrigemConteudoWeb.Site;
                _urlSiteSendoCarregada = site.AbsoluteUri;
                _navegacaoInicialSiteId = null;
                GameWebView.CoreWebView2.Navigate(site.AbsoluteUri);
            } catch {
                // Sem internet/proxy: o HTML local continua na tela.
            }
        }

        private void CarregarHtmlLocalOuPadrao(Game jogo) {
            if (!string.IsNullOrWhiteSpace(jogo.HtmlGame) && File.Exists(jogo.HtmlGame)) {
                try {
                    _origemConteudoAtual = OrigemConteudoWeb.HtmlLocal;
                    GameWebView.Source = new Uri(jogo.HtmlGame, UriKind.Absolute);
                    return;
                } catch {
                }
            }

            _origemConteudoAtual = OrigemConteudoWeb.HtmlPadrao;
            GameWebView.NavigateToString(jogo.ConteudoHtmlGame);
        }

        private void GameWebView_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e) {
            e.Handled = true;

            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out Uri? endereco)
                && (endereco.Scheme == Uri.UriSchemeHttp || endereco.Scheme == Uri.UriSchemeHttps)) {
                GameWebView.CoreWebView2.Navigate(endereco.AbsoluteUri);
            }
        }

        private void GameWebView_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e) {
            // Não deixa a página abrir programas externos (mailto:, steam: ...).
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out Uri? endereco)) {
                string[] permitidos = { Uri.UriSchemeHttp, Uri.UriSchemeHttps, Uri.UriSchemeFile, "about", "data", "blob" };
                if (!permitidos.Contains(endereco.Scheme)) {
                    e.Cancel = true;
                    return;
                }
            }

            if (_origemConteudoAtual == OrigemConteudoWeb.Site
                && _navegacaoInicialSiteId == null
                && _urlSiteSendoCarregada != null
                && e.Uri.Equals(_urlSiteSendoCarregada, StringComparison.OrdinalIgnoreCase)) {
                _navegacaoInicialSiteId = e.NavigationId;
            }
        }

        private void GameWebView_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e) {
            // a página do jogo pega o foco ao carregar: devolve para a lista (teclado continua navegando o hub)
            if (IsActive && _janelaAvaliacao == null) {
                FocarJogoSelecionado();
            }

            if (_origemConteudoAtual != OrigemConteudoWeb.Site
                || _navegacaoInicialSiteId == null
                || e.NavigationId != _navegacaoInicialSiteId.Value) {
                return;
            }

            _navegacaoInicialSiteId = null;

            // O site falhou de verdade: volta para o HTML local/padrão.
            if ((!e.IsSuccess || e.HttpStatusCode >= 400) && _jogoCarregadoNoWebView != null) {
                CarregarHtmlLocalOuPadrao(_jogoCarregadoNoWebView);
            }
        }

        // =====================================================
        // ESC ESC ESC
        // =====================================================

        private void EncerrarJogoComEsc() {
            // Prioridade máxima: o hub aparece NA HORA por cima do jogo,
            // e o jogo é fechado em segundo plano (sem travar a tela).
            Dispatcher.BeginInvoke(DispatcherPriority.Send, () => {
                if (ViewModel.JogoEmExecucao) {
                    ViewModel.EncerrarJogoAtual();
                    DarFocoAoHub();
                }
            });
        }

        // =====================================================
        // FECHAR (só com senha)
        // =====================================================

        private void MainWindow_Closing(object? sender, CancelEventArgs e) {
            if (_podeFechar) {
                return;
            }

            SenhaSaidaWindow janelaSenha = new SenhaSaidaWindow { Owner = this };

            if (janelaSenha.ShowDialog() == true && janelaSenha.SenhaCorreta) {
                TelemetriaService.Registrar("Sistema", "Hub fechado com senha");

                List<string> pendencias = ViewModel.PendenciasAoSair();
                if (pendencias.Count > 0) {
                    // Pergunta e envia depois que este evento termina (não dá para abrir janela dentro do Closing).
                    e.Cancel = true;
                    Dispatcher.BeginInvoke(() => {
                        PendenciasWindow janela = new PendenciasWindow(pendencias, ViewModel.EnviarPendenciasAsync) { Owner = this };
                        janela.ShowDialog();
                        TelemetriaService.Registrar("Sistema", "Pendências ao sair", detalhes: janela.Enviou ? "enviadas" : "ficaram para depois");
                        FinalizarSaida();
                        Close();
                    });
                    return;
                }

                FinalizarSaida();
                return;
            }

            e.Cancel = true;
        }

        // Avisa o guardião, devolve o Windows ao normal e,
        // se houver versão baixada, instala depois de fechar.
        private void FinalizarSaida() {
            _podeFechar = true;
            QuiosqueService.AutorizarSaida();
            QuiosqueService.DesfazerAoSair(ViewModel.Configuracao, new ConfiguracaoService());
            _atualizacao.InstalarAoSair();
        }

        private void MainWindow_Closed(object? sender, EventArgs e) {
            _kioskKeyboardService.EscPressionadoTresVezes -= EncerrarJogoComEsc;
            _kioskKeyboardService.Parar();
            _timerFrente.Stop();
            QuiosqueService.ImpedirSuspensao(false);
        }

        private void Window_StateChanged(object sender, EventArgs e) {
            if (!ViewModel.JogoEmExecucao && WindowState != WindowState.Maximized) {
                WindowState = WindowState.Maximized;
            }
        }
    }
}
