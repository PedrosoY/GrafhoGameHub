using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using GrafhoGameHub.Commands;
using GrafhoGameHub.Model;
using GrafhoGameHub.Service;
using GrafhoGameHub.Service.Drive;

namespace GrafhoGameHub.ViewModel {
    public class MainViewModel : INotifyPropertyChanged {
        public ObservableCollection<Game> Jogos { get; set; }
        public ObservableCollection<Game> JogosFiltrados { get; set; }
        public ObservableCollection<FiltroGenero> GenerosDisponiveis { get; set; }

        public ICommand JogarCommand { get; }
        public ICommand AvaliarCommand { get; }
        public ICommand VoltarCommand { get; }

        public ICommand SalvarAvaliacaoCommand { get; }
        public ICommand SelecionarGeneroCommand { get; }

        public ICommand SelecionarTodosCommand { get; }
        public ICommand AtualizarJogosCommand { get; }
        public ICommand ConfiguracoesCommand { get; }
        public ICommand SairCommand { get; }
        public event Action? SolicitarFocoJanelaPrincipal;
        public event Action? SolicitarTelaAvaliacao;
        public event Action? SolicitarTelaPrincipal;
        public event Action? SolicitarTelaConfiguracoes;
        public event Action? SolicitarSaida;
        public event Action<string>? SolicitarMensagem;
        private readonly GameService _gameService;
        private AvaliacaoService _avaliacaoService;
        private LoggerService _loggerService;
        private Process? _processoJogoAtual;
        public bool TodosSelecionado =>
                    string.IsNullOrWhiteSpace(
                        GeneroSelecionado
                    );
        private Game? _jogoSelecionado;

        public Game? JogoSelecionado {
            get => _jogoSelecionado;

            set {
                if (_jogoSelecionado == value) {
                    return;
                }

                _jogoSelecionado =
                    value;

                OnPropertyChanged();

                OnPropertyChanged(
                    nameof(TextoBotaoJogar)
                );

                AtualizarNotaMediaJogoSelecionado();

                if (_jogoSelecionado != null) {
                    _loggerService.Registrar(
                        "Navegacao",
                        "Jogo selecionado",
                        _jogoSelecionado.NomeGame
                    );
                }

                CommandManager
                    .InvalidateRequerySuggested();
            }
        }

        private string? _generoSelecionado;

        public string? GeneroSelecionado {
            get => _generoSelecionado;

            set {
                _generoSelecionado = value;

                OnPropertyChanged();

                OnPropertyChanged(
                    nameof(TodosSelecionado)
                );

                AplicarFiltros();
            }
        }
        private string _textoPesquisa = string.Empty;

        public string TextoPesquisa {
            get => _textoPesquisa;

            set {
                _textoPesquisa =
                    value;

                OnPropertyChanged();

                AplicarFiltros();

                if (!string.IsNullOrWhiteSpace(
                    value)) {
                    _loggerService.Registrar(
                        "Pesquisa",
                        "Pesquisa realizada"
                    );
                }
            }
        }
        public string TextoBotaoJogar {
            get {
                if (JogoEmExecucao) {
                    return "EM EXECUÇÃO";
                }

                if (JogoSelecionadoSincronizando) {
                    return "ATUALIZANDO";
                }

                if (JogoSelecionado == null) {
                    return "JOGAR";
                }

                if (string.IsNullOrWhiteSpace(
                    JogoSelecionado.ExecutavelGame)) {
                    return "INDISPONÍVEL";
                }

                if (!File.Exists(
                    JogoSelecionado.ExecutavelGame)) {
                    return "INDISPONÍVEL";
                }

                return "JOGAR";
            }
        }
        private bool _jogoEmExecucao;

        public bool JogoEmExecucao {
            get => _jogoEmExecucao;

            private set {
                if (_jogoEmExecucao == value) {
                    return;
                }

                _jogoEmExecucao = value;

                OnPropertyChanged();
                OnPropertyChanged(nameof(TextoBotaoJogar));

                CommandManager.InvalidateRequerySuggested();
            }
        }
        private string _comentarioAvaliacao = string.Empty;

        public string ComentarioAvaliacao {
            get => _comentarioAvaliacao;

            set {
                _comentarioAvaliacao = value;

                OnPropertyChanged();
            }
        }
        private string _notaMediaJogoSelecionado = "-";

        public string NotaMediaJogoSelecionado {
            get => _notaMediaJogoSelecionado;

            private set {
                _notaMediaJogoSelecionado = value;

                OnPropertyChanged();
            }
        }
        public MainViewModel() {
            _gameService = new GameService();
            _avaliacaoService = new AvaliacaoService(_gameService.PastaJogos);
            _loggerService = new LoggerService(_gameService.PastaJogos);
            Jogos =
            new ObservableCollection<Game>(
                _gameService
                    .PegarListaJogos()
                    .OrderBy(jogo =>
                        jogo.NomeGame)
            );

            GenerosDisponiveis = new ObservableCollection<FiltroGenero>();

            AtualizarGenerosDisponiveis();
            
            JogosFiltrados =
            new ObservableCollection<Game>(
                Jogos
            );
            JogoSelecionado = Jogos.FirstOrDefault();
            JogarCommand =
                new RelayCommand(
                    Jogar,
                    PodeJogar
                );
            SalvarAvaliacaoCommand =
                new RelayCommand(
                    SalvarAvaliacao,
                    PodeSalvarAvaliacao
                );
            AvaliarCommand =
            new RelayCommand(
                AbrirAvaliacao,
                PodeAvaliar
            );
            VoltarCommand =
            new RelayCommand(
                VoltarTelaPrincipal
            );
            SelecionarGeneroCommand =
            new RelayCommand<FiltroGenero>(
                SelecionarGenero
            );

            SelecionarTodosCommand =
                new RelayCommand(
                    SelecionarTodos
                );
            AtualizarJogosCommand =
            new RelayCommand(
                AtualizarJogos
            );
            ConfiguracoesCommand =
                new RelayCommand(
                    AbrirConfiguracoes
                );
            SairCommand =
                new RelayCommand(
                    Sair
                );
            _loggerService.Registrar(
                "Sistema",
                "Hub iniciado"
            );
        }

        private void Sair() {
            _loggerService.Registrar(
                "Sistema",
                "Tentativa de saida pelo botao"
            );

            SolicitarSaida?.Invoke();
        }

        private void AbrirConfiguracoes() {
            _loggerService.Registrar(
                "Configuracao",
                "Tela de configuracoes aberta"
            );


            SolicitarTelaConfiguracoes?.Invoke();
        }
        public void AplicarConfiguracoes(
    ConfiguracaoHub configuracao) {
            string pastaAnterior =
                _gameService.PastaJogos;


            _gameService.DefinirPastaJogos(
                configuracao.PastaJogos
            );


            // Avaliações e logs passam a acompanhar
            // a nova pasta de jogos.

            _avaliacaoService =
                new AvaliacaoService(
                    _gameService.PastaJogos
                );


            _loggerService =
                new LoggerService(
                    _gameService.PastaJogos
                );


            AtualizarJogos();


            _loggerService.Registrar(
                "Configuracao",
                "Configuracoes aplicadas",
                detalhes:
                    $"Pasta anterior: {pastaAnterior} | " +
                    $"Nova pasta: {_gameService.PastaJogos}"
            );
        }
        private void AtualizarNotaMediaJogoSelecionado() {
            if (JogoSelecionado == null) {
                NotaMediaJogoSelecionado = "-";
                return;
            }

            List<double> notas =
                _avaliacaoService
                    .CarregarAvaliacoes()
                    .Where(avaliacao =>
                        avaliacao.NomeGame.Equals(
                            JogoSelecionado.NomeGame,
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    .SelectMany(avaliacao =>
                        avaliacao.Criterios
                    )
                    .Where(criterio =>
                        criterio.Nota > 0
                    )
                    .Select(criterio =>
                        criterio.Nota
                    )
                    .ToList();


            if (notas.Count == 0) {
                NotaMediaJogoSelecionado = "-";
                return;
            }


            double media =
                notas.Average();


            NotaMediaJogoSelecionado =
                media.ToString("0.0");
        }
        private async void AtualizarJogos() {
            await SincronizarDriveAsync();
        }

        // =====================================================
        // STATUS (barra de sincronização)
        // =====================================================

        private string _textoStatus = string.Empty;

        public string TextoStatus {
            get => _textoStatus;
            private set { _textoStatus = value; OnPropertyChanged(); }
        }

        private double _progressoStatus;

        public double ProgressoStatus {
            get => _progressoStatus;
            private set { _progressoStatus = value; OnPropertyChanged(); }
        }

        private bool _progressoIndeterminado;

        public bool ProgressoIndeterminado {
            get => _progressoIndeterminado;
            private set { _progressoIndeterminado = value; OnPropertyChanged(); }
        }

        private bool _sincronizando;

        public bool Sincronizando {
            get => _sincronizando;
            private set {
                _sincronizando = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TextoBotaoJogar));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public string Versao { get; } = "v" + new AtualizacaoService().VersaoAtual;

        public string PastaJogos => _gameService.PastaJogos;

        private bool JogoSelecionadoSincronizando =>
            Sincronizando
            && JogoSelecionado != null
            && string.Equals(Path.GetFileName(JogoSelecionado.PastaGame), _jogoSincronizando, StringComparison.OrdinalIgnoreCase);

        // Pasta do jogo que está sendo baixado agora (só ele fica bloqueado).
        private string? _jogoSincronizando;

        private void MostrarStatus(StatusSincronizacao status) {
            if (!string.Equals(_jogoSincronizando, status.Jogo, StringComparison.OrdinalIgnoreCase)) {
                _jogoSincronizando = status.Jogo;
                OnPropertyChanged(nameof(TextoBotaoJogar));
                CommandManager.InvalidateRequerySuggested();
            }

            TextoStatus = status.Texto;
            ProgressoIndeterminado = status.Porcentagem == null;
            ProgressoStatus = status.Porcentagem ?? 0;
        }

        // =====================================================
        // SINCRONIZAR COM O DRIVE
        // =====================================================

        public async Task SincronizarDriveAsync() {
            if (Sincronizando) {
                return;
            }

            string pastaId = SegredosService.Carregar().DrivePastaId;

            if (string.IsNullOrWhiteSpace(pastaId)) {
                MostrarStatus(new StatusSincronizacao("Drive não configurado", 0));
                AtualizarListaJogos();
                return;
            }

            IFonteDrive? fonte = SincronizadorJogos.CriarFontePadrao();

            if (fonte == null) {
                return;
            }

            Sincronizando = true;

            Progress<StatusSincronizacao> progresso = new Progress<StatusSincronizacao>(MostrarStatus);

            try {
                SincronizadorJogos sincronizador = new SincronizadorJogos(fonte, _gameService.PastaJogos);

                ResultadoSincronizacao resultado = await Task.Run(() =>
                    sincronizador.SincronizarAsync(pastaId, progresso, CancellationToken.None));

                _loggerService.Registrar(
                    "Drive",
                    "Sincronizacao concluida",
                    detalhes:
                        $"{fonte.Descricao} | jogos: {resultado.JogosNoDrive} | baixados: {resultado.ArquivosBaixados} | " +
                        $"removidos: {resultado.ArquivosRemovidos} | erros: {string.Join(" ; ", resultado.Erros)}"
                );

                MostrarStatus(new StatusSincronizacao(
                    resultado.Erros.Count == 0
                        ? $"{resultado.JogosNoDrive} jogos do Drive em dia"
                        : $"Drive: {resultado.Erros.Count} jogo(s) com erro",
                    100));

                if (resultado.Erros.Count > 0) {
                    SolicitarMensagem?.Invoke("Alguns jogos não atualizaram: " + resultado.Erros[0]);
                }
            } catch (Exception ex) {
                _loggerService.Registrar(
                    "Erro",
                    "Erro ao sincronizar com o Drive",
                    detalhes: ex.Message
                );

                // Sem internet: segue com os jogos que já estão na máquina.
                MostrarStatus(new StatusSincronizacao("Sem conexão com o Drive. Usando jogos locais", 0));
            } finally {
                _jogoSincronizando = null;
                Sincronizando = false;
                AtualizarListaJogos();
            }
        }

        // =====================================================
        // ENVIAR JOGO LOCAL PARA O DRIVE
        // =====================================================

        public async Task<string> EnviarJogoParaDriveAsync(Game jogo, IProgress<StatusSincronizacao> progresso) {
            try {
                int enviados = await new EnviadorDrive().EnviarJogoAsync(jogo.PastaGame, progresso, CancellationToken.None);

                _loggerService.Registrar("Drive", "Jogo enviado", jogo.NomeGame, $"Arquivos: {enviados}");

                return $"{jogo.NomeGame} enviado. {enviados} arquivo(s) novos ou alterados.";
            } catch (Exception ex) {
                _loggerService.Registrar("Erro", "Erro ao enviar jogo", jogo.NomeGame, ex.Message);
                return $"Não foi possível enviar: {ex.Message}";
            }
        }

        private void AtualizarListaJogos() {
            string? nomeJogoSelecionado =
                JogoSelecionado?.NomeGame;


            List<Game> jogosAtualizados =
                _gameService
                    .PegarListaJogos()
                    .OrderBy(jogo =>
                        jogo.NomeGame
                    )
                    .ToList();


            Jogos.Clear();


            foreach (
                Game jogo
                in jogosAtualizados) {

                Jogos.Add(
                    jogo
                );
            }


            AtualizarGenerosDisponiveis();

            AplicarFiltros();


            JogoSelecionado =
                JogosFiltrados
                    .FirstOrDefault(jogo =>
                        jogo.NomeGame.Equals(
                            nomeJogoSelecionado,
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                ??
                JogosFiltrados
                    .FirstOrDefault();


            _loggerService.Registrar(
                "Sistema",
                "Lista de jogos atualizada",
                detalhes:
                    $"Quantidade de jogos: {Jogos.Count}"
            );
        }
        private void AtualizarGenerosDisponiveis() {
            GenerosDisponiveis.Clear();

            var generos =
                Jogos
                    .SelectMany(jogo =>
                        jogo.GenerosGame)
                    .GroupBy(
                        genero => genero,
                        StringComparer.OrdinalIgnoreCase
                    )
                    .Select(grupo =>
                        new FiltroGenero {
                            NomeGenero =
                                grupo.Key,

                            QuantidadeJogos =
                                Jogos.Count(jogo =>
                                    jogo.GenerosGame.Any(genero =>
                                        genero.Equals(
                                            grupo.Key,
                                            StringComparison.OrdinalIgnoreCase
                                        )
                                    )
                                )
                        })
                    .OrderBy(filtro =>
                        filtro.NomeGenero);

            foreach (FiltroGenero genero in generos) {
                GenerosDisponiveis.Add(genero);
            }
        }
        private void SelecionarTodos() {
            GeneroSelecionado =
                null;

            _loggerService.Registrar(
                "Filtro",
                "Todos selecionado"
            );
        }

        private void SelecionarGenero(FiltroGenero? filtro) {
            GeneroSelecionado =
                filtro?.NomeGenero;

            _loggerService.Registrar(
                "Filtro",
                "Genero selecionado",
                detalhes:
                    filtro?.NomeGenero
            );
        }
        private void AplicarFiltros() {
            IEnumerable<Game> jogosFiltrados =
                Jogos;

            // =========================
            // FILTRO POR GÊNERO
            // =========================

            if (!string.IsNullOrWhiteSpace(
                GeneroSelecionado)) {
                jogosFiltrados =
                    jogosFiltrados.Where(
                        jogo =>
                            jogo.GenerosGame.Any(
                                genero =>
                                    genero.Equals(
                                        GeneroSelecionado,
                                        StringComparison.OrdinalIgnoreCase
                                    )
                            )
                    );
            }

            // =========================
            // FILTRO POR NOME
            // =========================

            if (!string.IsNullOrWhiteSpace(
                TextoPesquisa)) {
                jogosFiltrados =
                    jogosFiltrados.Where(
                        jogo =>
                            jogo.NomeGame.Contains(
                                TextoPesquisa,
                                StringComparison.OrdinalIgnoreCase
                            )
                    );
            }

            JogosFiltrados.Clear();

            foreach (Game jogo in jogosFiltrados) {
                JogosFiltrados.Add(jogo);
            }
        }
        private void VoltarTelaPrincipal() {
            SolicitarTelaPrincipal?.Invoke();
        }

        public event PropertyChangedEventHandler? PropertyChanged;


        protected void OnPropertyChanged(
            [CallerMemberName] string? nomePropriedade = null) {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(nomePropriedade)
            );
        }

        private bool PodeSalvarAvaliacao() {
            if (JogoSelecionado == null) {
                return false;
            }

            return JogoSelecionado
                .CriteriosAvaliacao
                .Any(criterio =>
                    criterio.Nota > 0
                );
        }

        private void SalvarAvaliacao() {
            if (JogoSelecionado == null) {
                return;
            }
            
            Avaliacao avaliacao =
            new Avaliacao {
                NomeGame =
                    JogoSelecionado.NomeGame,

                DataAvaliacao =
                    DateTime.Now,

                Comentario =
                    ComentarioAvaliacao,

                Criterios =
                    JogoSelecionado
                        .CriteriosAvaliacao
                        .Select(criterio =>
                            new CriterioAvaliacao {
                                NomeCriterio =
                                    criterio.NomeCriterio,

                                Nota =
                                    criterio.Nota
                            })
                        .ToList()
            };

            _avaliacaoService.SalvarAvaliacao(avaliacao);
            _loggerService.Registrar(
                "Avaliacao",
                "Avaliacao salva",
                JogoSelecionado.NomeGame
            );
            AtualizarNotaMediaJogoSelecionado();

            foreach (CriterioAvaliacao criterio in JogoSelecionado.CriteriosAvaliacao) {
                criterio.Nota = 0;
            }
            ComentarioAvaliacao = string.Empty;
            SolicitarTelaPrincipal?.Invoke();

            SolicitarMensagem?.Invoke(
                "Avaliação salva com sucesso!"
            );
        }
        private bool PodeJogar() {
            if (JogoEmExecucao || JogoSelecionadoSincronizando) {
                return false;
            }

            if (JogoSelecionado == null) {
                return false;
            }

            if (string.IsNullOrWhiteSpace(
                JogoSelecionado.ExecutavelGame)) {
                return false;
            }

            return File.Exists(
                JogoSelecionado.ExecutavelGame
            );
        }
        private async void Jogar() {
            if (JogoSelecionado == null) {
                return;
            }

            if (JogoEmExecucao) {
                return;
            }

            Game jogoExecutado =
                JogoSelecionado;

            string executavel =
                jogoExecutado.ExecutavelGame;

            if (!File.Exists(executavel)) {
                return;
            }

            DateTime inicioJogo =
                DateTime.Now;

            try {
                JogoEmExecucao =
                    true;


                _loggerService.Registrar(
                    "Jogo",
                    "Jogo iniciado",
                    jogoExecutado.NomeGame
                );


                _processoJogoAtual =
                    Process.Start(
                        new ProcessStartInfo {
                            FileName =
                                executavel,

                            WorkingDirectory =
                                Path.GetDirectoryName(
                                    executavel
                                )!,

                            UseShellExecute =
                                true
                        }
                    );


                if (_processoJogoAtual == null) {
                    return;
                }


                await WindowFocusService
                    .DarFocoAoProcesso(
                        _processoJogoAtual
                    );


                await _processoJogoAtual
                    .WaitForExitAsync();
            } catch (Exception ex) {
                _loggerService.Registrar(
                    "Erro",
                    "Erro ao executar jogo",
                    jogoExecutado.NomeGame,
                    ex.Message
                );

                SolicitarMensagem?.Invoke(
                    $"Não foi possível iniciar o jogo.\n\n{ex.Message}"
                );
            } finally {
                TimeSpan tempoJogado =
                    DateTime.Now -
                    inicioJogo;


                _loggerService.Registrar(
                    "Jogo",
                    "Jogo encerrado",
                    jogoExecutado.NomeGame,
                    $"Tempo: {tempoJogado.TotalSeconds:0} segundos"
                );


                _processoJogoAtual =
                    null;

                JogoEmExecucao =
                    false;

                SolicitarTelaPrincipal?.Invoke();

                SolicitarFocoJanelaPrincipal?.Invoke();
            }
        }
        private void AbrirAvaliacao() {
            _loggerService.Registrar(
                "Avaliacao",
                "Tela de avaliacao aberta",
                JogoSelecionado?.NomeGame
            );

            SolicitarTelaAvaliacao?.Invoke();
        }

        private bool PodeAvaliar() {
            return JogoSelecionado != null;
        }

        public void EncerrarJogoAtual() {
            if (_processoJogoAtual == null) {
                return;
            }

            if (_processoJogoAtual.HasExited) {
                return;
            }

            try {
                _loggerService.Registrar(
                    "Jogo",
                    "Encerramento solicitado por ESC ESC ESC",
                    JogoSelecionado?.NomeGame
                );


                _processoJogoAtual.Kill(
                    entireProcessTree: true
                );
            } catch (Exception ex) {
                _loggerService.Registrar(
                    "Erro",
                    "Erro ao encerrar jogo",
                    JogoSelecionado?.NomeGame,
                    ex.Message
                );


                SolicitarMensagem?.Invoke(
                    $"Não foi possível encerrar o jogo.\n\n{ex.Message}"
                );
            }
        }
    }
}