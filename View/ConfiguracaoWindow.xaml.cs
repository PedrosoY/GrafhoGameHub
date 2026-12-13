using System.IO;
using System.Windows;
using GrafhoGameHub.Model;
using GrafhoGameHub.Service;
using GrafhoGameHub.Service.Drive;
using GrafhoGameHub.ViewModel;
using Microsoft.Win32;

namespace GrafhoGameHub.View {
    public partial class ConfiguracaoWindow : Window {
        private readonly MainViewModel _viewModel;
        private readonly MainWindow _principal;
        private readonly ConfiguracaoService _configuracaoService = new ConfiguracaoService();
        private ConfiguracaoHub _configuracao;
        private bool _ocupado;

        public ConfiguracaoWindow(MainViewModel viewModel, MainWindow principal) {
            InitializeComponent();

            _viewModel = viewModel;
            _principal = principal;
            _configuracao = _configuracaoService.Carregar();

            CarregarConfiguracoes();
        }

        // =====================================================
        // CARREGAR
        // =====================================================

        private void CarregarConfiguracoes() {
            ConfiguracaoHub c = _configuracao;

            MaquinaTexto.Text = MaquinaService.Identificador;
            PastaJogosTextBox.Text = c.PastaJogos;
            SenhaBox.Password = c.SenhaSaida;

            ModoAdminCheck.IsChecked = c.ModoAdmin;
            BloquearGerenciadorCheck.IsChecked = c.BloquearGerenciadorTarefas;
            ManterNaFrenteCheck.IsChecked = c.ManterNaFrente;
            ReabrirCheck.IsChecked = c.ReabrirSeFechar;
            IniciarWindowsCheck.IsChecked = c.IniciarComWindows;
            ImpedirSuspensaoCheck.IsChecked = c.ImpedirSuspensao;

            ProxyEnderecoBox.Text = c.ProxyEndereco;
            ProxyUsuarioBox.Text = c.ProxyUsuario;
            ProxySenhaBox.Password = RedeService.LerSenhaProxy(c);
            (c.ProxyModo switch { "manual" => ProxyManual, "nenhum" => ProxyNenhum, _ => ProxyAuto }).IsChecked = true;

            EnviarDadosCheck.IsChecked = c.EnviarDados;
            SugerirAvaliacaoCheck.IsChecked = c.SugerirAvaliacao;
            TesteABCheck.IsChecked = c.TesteAB;
            MinutosOciosoBox.Text = c.MinutosParaOcioso.ToString();

            OpcoesAbertura[Math.Clamp(c.Abertura, 0, OpcoesAbertura.Length - 1)].IsChecked = true;
            SomAberturaCheck.IsChecked = c.SomAbertura;

            AtualizacaoService atualizacao = new AtualizacaoService();
            VersaoTexto.Text = $"Versão {atualizacao.VersaoAtual}"
                               + (atualizacao.Instalado ? "" : " (rodando pelo Visual Studio: não se atualiza)")
                               + (AtualizacaoService.VersaoPronta is string nova ? $"  ·  v{nova} já baixada, esperando o modo ocioso" : "");

            Segredos segredos = SegredosService.Carregar();
            IFonteDrive? fonte = SincronizadorJogos.CriarFontePadrao();
            FonteDriveTexto.Text = string.IsNullOrWhiteSpace(segredos.DrivePastaId)
                ? "Pasta do Drive não configurada (segredos.json)."
                : $"{fonte?.Descricao}  ·  pasta {segredos.DrivePastaId}";

            ListaJogosLocais.ItemsSource = _viewModel.Jogos;
            ListaJogosLocais.SelectedItem = _viewModel.JogoSelecionado;

            if (!EnviadorDrive.Configurado) {
                BotaoEnviar.IsEnabled = false;
            }

            AtualizarPendentes();
        }

        private void AtualizarPendentes() {
            bool scriptOk = !string.IsNullOrWhiteSpace(SegredosService.Carregar().ScriptUrl);
            PendentesTexto.Text = scriptOk
                ? $"Esperando envio: {_viewModel.AvaliacoesPendentes} avaliação(ões) e {_viewModel.EventosPendentes} registro(s) de uso. Sem internet, fica guardado e vai depois."
                : "Envio para o Drive desligado: falta o ScriptUrl no segredos.json (veja o README). Tudo fica guardado na máquina.";
        }

        private void MostrarStatus(StatusSincronizacao status) {
            StatusTexto.Text = status.Texto;
            StatusProgresso.Visibility = Visibility.Visible;
            StatusProgresso.IsIndeterminate = status.Porcentagem == null;
            StatusProgresso.Value = status.Porcentagem ?? 0;
        }

        // =====================================================
        // REDE / PROXY
        // =====================================================

        private void ModoProxy_Checked(object sender, RoutedEventArgs e) {
            if (CamposProxy != null) {
                CamposProxy.IsEnabled = ProxyManual.IsChecked == true;
                CamposProxy.Opacity = CamposProxy.IsEnabled ? 1 : 0.4;
            }
        }

        private void ProxyFaculdade_Click(object sender, RoutedEventArgs e) {
            ProxyManual.IsChecked = true;
            ProxyEnderecoBox.Text = RedeService.ProxyFaculdade;
            RedeTexto.Text = "Digite o RA e a senha da faculdade e clique em Testar conexão (ou Salvar).";
            ProxyUsuarioBox.Focus();
        }

        private void EsquecerLogin_Click(object sender, RoutedEventArgs e) {
            ProxyUsuarioBox.Text = string.Empty;
            ProxySenhaBox.Password = string.Empty;
            ProxyAuto.IsChecked = true;
            RedeTexto.Text = "Login apagado ao salvar. O hub volta a usar o proxy do Windows.";
        }

        private async void TestarConexao_Click(object sender, RoutedEventArgs e) {
            if (_ocupado) {
                return;
            }

            _ocupado = true;
            RedeTexto.Text = "Testando…";

            try {
                // Testa com o que está na tela (sem salvar ainda).
                RedeService.Aplicar(MontarConfiguracao());
                var resultado = await RedeService.TestarAsync();
                RedeTexto.Text = string.Join("   ·   ", resultado.Select(r => $"{(r.Ok ? "✔" : "✖")} {r.Nome}: {r.Detalhe}"));
            } catch (Exception ex) {
                RedeTexto.Text = "Falhou: " + ex.Message;
            } finally {
                RedeService.Aplicar(_configuracao); // volta ao salvo até clicar em Salvar
                _ocupado = false;
            }
        }

        // =====================================================
        // DRIVE
        // =====================================================

        private async void SincronizarAgora_Click(object sender, RoutedEventArgs e) {
            if (_ocupado) {
                return;
            }

            _ocupado = true;
            StatusTexto.Text = "Sincronizando… acompanhe na tela principal.";

            try {
                await _viewModel.SincronizarDriveAsync();
                StatusTexto.Text = _viewModel.TextoStatus;
            } finally {
                _ocupado = false;
            }
        }

        // =====================================================
        // ADICIONAR JOGO
        // =====================================================

        private void AdicionarArquivo_Click(object sender, RoutedEventArgs e) {
            Microsoft.Win32.OpenFileDialog dialogo = new() {
                Title = "Escolha o jogo (.html, .exe ou .zip)",
                Filter = "Jogos (*.html;*.htm;*.exe;*.zip)|*.html;*.htm;*.exe;*.zip",
                InitialDirectory = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
                Multiselect = true
            };

            if (dialogo.ShowDialog(this) == true) {
                _ = AdicionarAsync(dialogo.FileNames);
            }
        }

        private void AdicionarPasta_Click(object sender, RoutedEventArgs e) {
            Microsoft.Win32.OpenFolderDialog dialogo = new() { Title = "Escolha a pasta do jogo", Multiselect = true };

            if (dialogo.ShowDialog(this) == true) {
                _ = AdicionarAsync(dialogo.FolderNames);
            }
        }

        private async Task AdicionarAsync(string[] caminhos) {
            if (_ocupado) {
                return;
            }

            _ocupado = true;
            BotaoAdicionarArquivo.IsEnabled = BotaoAdicionarPasta.IsEnabled = BotaoEnviar.IsEnabled = false;

            try {
                List<string> resultados = new();
                foreach (string caminho in caminhos) {
                    resultados.Add(await _viewModel.AdicionarJogoAsync(caminho, new Progress<StatusSincronizacao>(MostrarStatus)));
                }

                StatusTexto.Text = string.Join("\n", resultados);
                ListaJogosLocais.ItemsSource = _viewModel.Jogos;
            } finally {
                StatusProgresso.Visibility = Visibility.Collapsed;
                BotaoAdicionarArquivo.IsEnabled = BotaoAdicionarPasta.IsEnabled = BotaoEnviar.IsEnabled = true;
                _ocupado = false;
            }
        }

        private async void EnviarJogo_Click(object sender, RoutedEventArgs e) {
            if (_ocupado) {
                return;
            }

            if (ListaJogosLocais.SelectedItem is not Game jogo) {
                StatusTexto.Text = "Escolha um jogo na lista.";
                Animacoes.Tremer(ListaJogosLocais);
                return;
            }

            _ocupado = true;
            BotaoEnviar.IsEnabled = false;

            try {
                StatusTexto.Text = await _viewModel.EnviarJogoParaDriveAsync(jogo, new Progress<StatusSincronizacao>(MostrarStatus));
            } finally {
                StatusProgresso.Visibility = Visibility.Collapsed;
                BotaoEnviar.IsEnabled = true;
                _ocupado = false;
                Activate(); // volta para frente depois do navegador do login
            }
        }

        // =====================================================
        // DADOS / ATUALIZAÇÃO
        // =====================================================

        private async void EnviarDados_Click(object sender, RoutedEventArgs e) {
            if (_ocupado) {
                return;
            }

            _ocupado = true;
            BotaoEnviarDados.IsEnabled = false;
            StatusProgresso.Visibility = Visibility.Visible;
            StatusProgresso.IsIndeterminate = true;

            try {
                StatusTexto.Text = await _viewModel.EnviarDadosAsync(new Progress<string>(t => StatusTexto.Text = t));
            } catch (Exception ex) {
                StatusTexto.Text = "Não foi possível enviar: " + ex.Message;
            } finally {
                StatusProgresso.Visibility = Visibility.Collapsed;
                BotaoEnviarDados.IsEnabled = true;
                _ocupado = false;
                AtualizarPendentes();
            }
        }

        private System.Windows.Controls.RadioButton[] OpcoesAbertura =>
            new[] { AberturaOpcao0, AberturaOpcao1, AberturaOpcao2, AberturaOpcao3, AberturaOpcao4, AberturaOpcao5, AberturaOpcao6 };

        private int AberturaEscolhida => Math.Max(0, Array.FindIndex(OpcoesAbertura, r => r.IsChecked == true));

        private async void AssistirAbertura_Click(object sender, RoutedEventArgs e) {
            int versao = AberturaEscolhida;
            Close();
            await _principal.MostrarAberturaAsync(versao);
        }

        private async void FocarAtualizacao_Click(object sender, RoutedEventArgs e) {
            if (_ocupado) {
                return;
            }

            // Fecha as configurações e mostra a tela de atualização em tela cheia.
            Close();
            string resultado = await _principal.FocarAtualizacaoAsync();
            _viewModel.MostrarAviso(resultado);
        }

        // =====================================================
        // PASTA / SALVAR
        // =====================================================

        private void SelecionarPasta_Click(object sender, RoutedEventArgs e) {
            OpenFolderDialog janela = new OpenFolderDialog { Title = "Selecione a pasta dos jogos", Multiselect = false };

            if (Directory.Exists(PastaJogosTextBox.Text)) {
                janela.InitialDirectory = PastaJogosTextBox.Text;
            }

            if (janela.ShowDialog() == true) {
                PastaJogosTextBox.Text = janela.FolderName;
            }
        }

        private ConfiguracaoHub MontarConfiguracao() {
            ConfiguracaoHub c = _configuracao;

            string senha = string.IsNullOrWhiteSpace(SenhaBox.Password) ? ConfiguracaoService.SenhaPadrao : SenhaBox.Password;

            return new ConfiguracaoHub {
                PastaJogos = PastaJogosTextBox.Text.Trim(),
                SenhaSaida = senha,

                ModoAdmin = ModoAdminCheck.IsChecked == true,
                BloquearGerenciadorTarefas = BloquearGerenciadorCheck.IsChecked == true,
                ManterNaFrente = ManterNaFrenteCheck.IsChecked == true,
                ReabrirSeFechar = ReabrirCheck.IsChecked == true,
                IniciarComWindows = IniciarWindowsCheck.IsChecked == true,
                ImpedirSuspensao = ImpedirSuspensaoCheck.IsChecked == true,

                EnviarDados = EnviarDadosCheck.IsChecked == true,
                SugerirAvaliacao = SugerirAvaliacaoCheck.IsChecked == true,
                TesteAB = TesteABCheck.IsChecked == true,
                Abertura = AberturaEscolhida,
                SomAbertura = SomAberturaCheck.IsChecked == true,
                UltimaAbertura = c.UltimaAbertura,
                MinutosParaOcioso = int.TryParse(MinutosOciosoBox.Text, out int m) ? Math.Clamp(m, 1, 120) : 5,

                ProxyModo = ProxyManual.IsChecked == true ? "manual" : ProxyNenhum.IsChecked == true ? "nenhum" : "auto",
                ProxyEndereco = ProxyEnderecoBox.Text.Trim(),
                ProxyUsuario = ProxyUsuarioBox.Text.Trim(),
                ProxySenhaProtegida = RedeService.ProtegerSenha(ProxySenhaBox.Password),

                GerenciadorBloqueadoPeloHub = c.GerenciadorBloqueadoPeloHub
            };
        }

        private void Salvar_Click(object sender, RoutedEventArgs e) {
            if (string.IsNullOrWhiteSpace(PastaJogosTextBox.Text)) {
                StatusTexto.Text = "Escolha uma pasta para os jogos.";
                Animacoes.Tremer(PastaJogosTextBox);
                return;
            }

            try {
                Directory.CreateDirectory(PastaJogosTextBox.Text.Trim());

                ConfiguracaoHub nova = MontarConfiguracao();
                _configuracaoService.Salvar(nova);
                _viewModel.AplicarConfiguracoes(nova);
                _principal.ReaplicarTravas();

                Close();
            } catch (Exception ex) {
                StatusTexto.Text = "Não foi possível salvar: " + ex.Message;
            }
        }

        private void Painel_Click(object sender, RoutedEventArgs e) {
            Segredos s = SegredosService.Carregar();
            if (string.IsNullOrWhiteSpace(s.ScriptUrl)) {
                StatusTexto.Text = "Configure o script do Drive (ScriptUrl) para ver o painel.";
                return;
            }

            string url = $"{s.ScriptUrl}{(s.ScriptUrl.Contains('?') ? '&' : '?')}acao=painel&token={Uri.EscapeDataString(s.ScriptToken)}";
            try {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
                StatusTexto.Text = "Painel aberto no navegador (o primeiro carregamento pode levar alguns segundos).";
            } catch (Exception ex) {
                StatusTexto.Text = "Não deu para abrir o navegador: " + ex.Message;
            }
        }

        private void Fechar_Click(object sender, RoutedEventArgs e) {
            Close();
        }
    }
}
