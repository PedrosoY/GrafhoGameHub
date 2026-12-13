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
        private readonly ConfiguracaoService _configuracaoService;
        private bool _ocupado;

        public ConfiguracaoWindow(MainViewModel viewModel) {
            InitializeComponent();

            _viewModel = viewModel;
            _configuracaoService = new ConfiguracaoService();

            CarregarConfiguracoes();
        }

        // =====================================================
        // CARREGAR
        // =====================================================

        private void CarregarConfiguracoes() {
            ConfiguracaoHub configuracao = _configuracaoService.Carregar();

            PastaJogosTextBox.Text = configuracao.PastaJogos;
            SenhaBox.Password = configuracao.SenhaSaida;

            AtualizacaoService atualizacao = new AtualizacaoService();
            VersaoTexto.Text = $"versão {atualizacao.VersaoAtual}" + (atualizacao.Instalado ? "" : " (sem instalador)");

            Segredos segredos = SegredosService.Carregar();
            IFonteDrive? fonte = SincronizadorJogos.CriarFontePadrao();

            FonteDriveTexto.Text = string.IsNullOrWhiteSpace(segredos.DrivePastaId)
                ? "Pasta do Drive não configurada (segredos.json)."
                : $"{fonte?.Descricao}  ·  pasta {segredos.DrivePastaId}";

            ListaJogosLocais.ItemsSource = _viewModel.Jogos;
            ListaJogosLocais.SelectedItem = _viewModel.JogoSelecionado;

            if (!EnviadorDrive.Configurado) {
                BotaoEnviar.IsEnabled = false;
                StatusTexto.Text = "Para enviar jogos, falta o login do Google (OAuth) no segredos.json. Veja o README.";
            }
        }

        private void MostrarStatus(StatusSincronizacao status) {
            StatusTexto.Text = status.Texto;
            StatusProgresso.Visibility = Visibility.Visible;
            StatusProgresso.IsIndeterminate = status.Porcentagem == null;
            StatusProgresso.Value = status.Porcentagem ?? 0;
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
                string resultado = await _viewModel.EnviarJogoParaDriveAsync(
                    jogo,
                    new Progress<StatusSincronizacao>(MostrarStatus));

                StatusTexto.Text = resultado;
            } finally {
                StatusProgresso.Visibility = Visibility.Collapsed;
                BotaoEnviar.IsEnabled = true;
                _ocupado = false;
                Activate(); // volta para frente depois do navegador do login
            }
        }

        private async void ProcurarAtualizacao_Click(object sender, RoutedEventArgs e) {
            AtualizacaoService atualizacao = new AtualizacaoService();

            if (!atualizacao.Instalado) {
                StatusTexto.Text = "Atualização automática só funciona na versão instalada pelo Setup.";
                return;
            }

            try {
                bool vaiReiniciar = await atualizacao.VerificarEAplicarAsync(
                    new Progress<string>(t => StatusTexto.Text = t),
                    CancellationToken.None);

                if (!vaiReiniciar) {
                    StatusTexto.Text = $"Já está na versão mais nova ({atualizacao.VersaoAtual}).";
                }
            } catch (Exception ex) {
                StatusTexto.Text = "Não foi possível verificar: " + ex.Message;
            }
        }

        // =====================================================
        // PASTA / SALVAR
        // =====================================================

        private void SelecionarPasta_Click(object sender, RoutedEventArgs e) {
            OpenFolderDialog janela = new OpenFolderDialog {
                Title = "Selecione a pasta dos jogos",
                Multiselect = false
            };

            if (Directory.Exists(PastaJogosTextBox.Text)) {
                janela.InitialDirectory = PastaJogosTextBox.Text;
            }

            if (janela.ShowDialog() == true) {
                PastaJogosTextBox.Text = janela.FolderName;
            }
        }

        private void Salvar_Click(object sender, RoutedEventArgs e) {
            string pasta = PastaJogosTextBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(pasta)) {
                StatusTexto.Text = "Escolha uma pasta para os jogos.";
                Animacoes.Tremer(PastaJogosTextBox);
                return;
            }

            try {
                Directory.CreateDirectory(pasta);

                string senha = SenhaBox.Password;

                if (string.IsNullOrWhiteSpace(senha)) {
                    senha = ConfiguracaoService.SenhaPadrao;
                }

                ConfiguracaoHub configuracao = new ConfiguracaoHub {
                    PastaJogos = pasta,
                    SenhaSaida = senha
                };

                _configuracaoService.Salvar(configuracao);
                _viewModel.AplicarConfiguracoes(configuracao);

                Close();
            } catch (Exception ex) {
                StatusTexto.Text = "Não foi possível salvar: " + ex.Message;
            }
        }

        private void Fechar_Click(object sender, RoutedEventArgs e) {
            Close();
        }
    }
}
