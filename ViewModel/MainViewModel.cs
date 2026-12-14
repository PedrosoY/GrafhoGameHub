using System.Text;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GrafhoGameHub.Commands;
using GrafhoGameHub.Model;
using GrafhoGameHub.Service;
using GrafhoGameHub.Service.Dados;
using GrafhoGameHub.Service.Drive;
using Microsoft.Win32;

namespace GrafhoGameHub.ViewModel {
    public class MainViewModel : INotifyPropertyChanged {
        public ObservableCollection<Game> Jogos { get; }
        public ObservableCollection<Game> JogosFiltrados { get; }
        public ObservableCollection<FiltroGenero> GenerosDisponiveis { get; }

        public ICommand JogarCommand { get; }
        public ICommand AvaliarCommand { get; }
        public ICommand VoltarCommand { get; }
        public ICommand SalvarAvaliacaoCommand { get; }
        public ICommand SelecionarGeneroCommand { get; }
        public ICommand SelecionarTodosCommand { get; }
        public ICommand OrdenarCommand { get; }
        public ICommand AtualizarJogosCommand { get; }
        public ICommand ConfiguracoesCommand { get; }
        public ICommand SairCommand { get; }

        public event Action? SolicitarFocoJanelaPrincipal;
        public event Action? SolicitarTelaAvaliacao;
        public event Action? SolicitarTelaPrincipal;
        public event Action? SolicitarTelaConfiguracoes;
        public event Action? SolicitarSaida;
        public event Action<string>? SolicitarMensagem;
        public event Action<bool>? JogoEmExecucaoMudou;

        private readonly GameService _gameService;
        private readonly ConfiguracaoService _configuracaoService = new ConfiguracaoService();
        private AvaliacaoService _avaliacaoService;
        private Process? _processoJogoAtual;
        private bool _encerradoComEsc;
        private bool _encerradoPorTravar;
        private const int SegundosParaTravado = 30; // janela sem responder por 30 s = travou (carregamento longo não conta)

        public ConfiguracaoHub Configuracao { get; private set; }

        public string Versao { get; } = "v" + new AtualizacaoService().VersaoAtual;
        public string PastaJogos => _gameService.PastaJogos;

        public MainViewModel() {
            Configuracao = _configuracaoService.Carregar();
            TelemetriaService.Versao = Versao.TrimStart('v');
            TelemetriaService.Ativa = Configuracao.EnviarDados;

            _gameService = new GameService();
            _avaliacaoService = new AvaliacaoService(_gameService.PastaJogos);

            Jogos = new ObservableCollection<Game>(_gameService.PegarListaJogos().OrderBy(j => j.NomeGame));
            GenerosDisponiveis = new ObservableCollection<FiltroGenero>();
            AtualizarGenerosDisponiveis();
            JogosFiltrados = new ObservableCollection<Game>(Jogos);

            JogarCommand = new RelayCommand(Jogar, PodeJogar);
            SalvarAvaliacaoCommand = new RelayCommand(SalvarAvaliacao, PodeSalvarAvaliacao);
            AvaliarCommand = new RelayCommand(() => AbrirAvaliacao(sugerida: false), () => JogoSelecionado != null);
            VoltarCommand = new RelayCommand(VoltarTelaPrincipal);
            SelecionarGeneroCommand = new RelayCommand<FiltroGenero>(SelecionarGenero);
            SelecionarTodosCommand = new RelayCommand(SelecionarTodos);
            OrdenarCommand = new RelayCommand<string>(Ordenar);
            AtualizarJogosCommand = new RelayCommand(async () => await SincronizarDriveAsync());
            ConfiguracoesCommand = new RelayCommand(AbrirConfiguracoes);
            SairCommand = new RelayCommand(Sair);

            _timerBusca.Tick += (_, _) => RegistrarBusca();

            JogoSelecionado = Jogos.FirstOrDefault();

            TelemetriaService.Registrar("Sistema", "Hub iniciado", dados: InformacoesDaMaquina());
        }

        // =====================================================
        // SELEÇÃO (com tempo na página e capa exibida)
        // =====================================================

        public bool TodosSelecionado => string.IsNullOrWhiteSpace(GeneroSelecionado) && Ordenacao == null;
        public bool MaisJogadosSelecionado => Ordenacao == "jogados";
        public bool MaisAvaliadosSelecionado => Ordenacao == "avaliados";

        // null = ordem alfabética; "jogados" ou "avaliados" = ranking (mostra todos os jogos, o 1º no topo)
        private string? _ordenacao;
        public string? Ordenacao {
            get => _ordenacao;
            private set {
                _ordenacao = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TodosSelecionado));
                OnPropertyChanged(nameof(MaisJogadosSelecionado));
                OnPropertyChanged(nameof(MaisAvaliadosSelecionado));
            }
        }

        private void Ordenar(string? modo) {
            _generoSelecionado = null;
            foreach (FiltroGenero f in GenerosDisponiveis) f.Selecionado = false;
            OnPropertyChanged(nameof(GeneroSelecionado));
            Ordenacao = modo;
            TelemetriaService.Registrar("Filtro", "Ordenacao", detalhes: modo);
            AplicarFiltros();
            // vai para o 1º do ranking
            JogoSelecionado = JogosFiltrados.FirstOrDefault();
        }

        private Game? _jogoSelecionado;
        private DateTime _selecionadoEm = DateTime.Now;
        private bool _jogouDesdeSelecao;

        public Game? JogoSelecionado {
            get => _jogoSelecionado;
            set {
                if (_jogoSelecionado == value) {
                    return;
                }

                RegistrarTempoNaPagina();

                _jogoSelecionado = value;
                _selecionadoEm = DateTime.Now;
                _jogouDesdeSelecao = false;

                OnPropertyChanged();
                OnPropertyChanged(nameof(TextoBotaoJogar));
                AtualizarNotaMediaJogoSelecionado();

                if (_jogoSelecionado != null) {
                    TelemetriaService.Registrar("Navegacao", "Jogo selecionado", _jogoSelecionado.NomeGame, dados: new() {
                        ["capa"] = _jogoSelecionado.CapaNome,
                        ["testeAB"] = _jogoSelecionado.TemTesteAB
                    });
                }

                CommandManager.InvalidateRequerySuggested();
            }
        }

        // Quanto tempo a pessoa ficou olhando a página antes de jogar ou trocar.
        private void RegistrarTempoNaPagina() {
            if (_jogoSelecionado == null) {
                return;
            }

            double segundos = (DateTime.Now - _selecionadoEm).TotalSeconds;
            if (segundos < 1.5) {
                return; // só passou por cima
            }

            TelemetriaService.Registrar("Navegacao", "Tempo na pagina", _jogoSelecionado.NomeGame, dados: new() {
                ["segundos"] = Math.Round(segundos, 1),
                ["jogou"] = _jogouDesdeSelecao,
                ["capa"] = _jogoSelecionado.CapaNome
            });
        }

        // =====================================================
        // FILTROS E BUSCA
        // =====================================================

        private string? _generoSelecionado;

        public string? GeneroSelecionado {
            get => _generoSelecionado;
            set {
                _generoSelecionado = value;
                if (value != null) _ordenacao = null;
                OnPropertyChanged(nameof(MaisJogadosSelecionado));
                OnPropertyChanged(nameof(MaisAvaliadosSelecionado));
                foreach (FiltroGenero f in GenerosDisponiveis) {
                    f.Selecionado = f.NomeGenero.Equals(value, StringComparison.OrdinalIgnoreCase);
                }
                OnPropertyChanged();
                OnPropertyChanged(nameof(TodosSelecionado));
                AplicarFiltros();
            }
        }

        private readonly DispatcherTimer _timerBusca = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        private string _textoPesquisa = string.Empty;

        public string TextoPesquisa {
            get => _textoPesquisa;
            set {
                _textoPesquisa = value;
                OnPropertyChanged();
                AplicarFiltros();

                // Registra a busca só quando a pessoa para de digitar.
                _timerBusca.Stop();
                if (!string.IsNullOrWhiteSpace(value)) {
                    _timerBusca.Start();
                }
            }
        }

        private void RegistrarBusca() {
            _timerBusca.Stop();
            TelemetriaService.Registrar("Busca", "Busca", dados: new() {
                ["termo"] = TextoPesquisa.Trim(),
                ["resultados"] = JogosFiltrados.Count
            });
        }

        private void SelecionarTodos() {
            Ordenacao = null;
            GeneroSelecionado = null;
        }

        private void SelecionarGenero(FiltroGenero? filtro) {
            GeneroSelecionado = filtro?.NomeGenero;
            TelemetriaService.Registrar("Filtro", "Genero selecionado", detalhes: filtro?.NomeGenero);
        }

        private void AplicarFiltros() {
            IEnumerable<Game> filtrados = Jogos;

            if (!string.IsNullOrWhiteSpace(GeneroSelecionado)) {
                filtrados = filtrados.Where(j => j.GenerosGame.Any(g => g.Equals(GeneroSelecionado, StringComparison.OrdinalIgnoreCase)));
            }

            if (!string.IsNullOrWhiteSpace(TextoPesquisa)) {
                filtrados = filtrados.Where(j => j.NomeGame.Contains(TextoPesquisa, StringComparison.OrdinalIgnoreCase));
            }

            if (Ordenacao == "jogados") {
                Dictionary<string, int> jogadas = RankingService.Jogadas();
                filtrados = filtrados.OrderByDescending(j => jogadas.GetValueOrDefault(j.NomeGame)).ThenBy(j => j.NomeGame);
            } else if (Ordenacao == "avaliados") {
                Dictionary<string, double> notas = RankingService.Notas(_avaliacaoService.CarregarTodas());
                filtrados = filtrados.OrderByDescending(j => notas.GetValueOrDefault(j.NomeGame)).ThenBy(j => j.NomeGame);
            }

            List<Game> lista = filtrados.ToList();
            Game? anterior = JogoSelecionado;
            JogosFiltrados.Clear();
            foreach (Game jogo in lista) {
                JogosFiltrados.Add(jogo);
            }

            // Mantém o jogo se ele continua na lista; senão mostra o primeiro do filtro.
            JogoSelecionado = anterior != null && lista.Contains(anterior) ? anterior : lista.FirstOrDefault();
        }

        private void AtualizarGenerosDisponiveis() {
            GenerosDisponiveis.Clear();

            foreach (var grupo in Jogos.SelectMany(j => j.GenerosGame)
                         .GroupBy(g => g, StringComparer.OrdinalIgnoreCase)
                         .OrderBy(g => g.Key)) {
                GenerosDisponiveis.Add(new FiltroGenero {
                    NomeGenero = grupo.Key,
                    QuantidadeJogos = Jogos.Count(j => j.GenerosGame.Contains(grupo.Key, StringComparer.OrdinalIgnoreCase)),
                    Selecionado = grupo.Key.Equals(_generoSelecionado, StringComparison.OrdinalIgnoreCase)
                });
            }

            // o gênero escolhido sumiu (jogo removido): volta para Todos
            if (_generoSelecionado != null && !GenerosDisponiveis.Any(f => f.Selecionado)) {
                _generoSelecionado = null;
                OnPropertyChanged(nameof(GeneroSelecionado));
                OnPropertyChanged(nameof(TodosSelecionado));
            }
        }

        public void AtualizarListaJogos() {
            string? selecionado = JogoSelecionado?.NomeGame;

            List<Game> atualizados = _gameService.PegarListaJogos().OrderBy(j => j.NomeGame).ToList();

            Jogos.Clear();
            foreach (Game jogo in atualizados) {
                Jogos.Add(jogo);
            }

            AtualizarGenerosDisponiveis();
            AplicarFiltros();

            JogoSelecionado =
                JogosFiltrados.FirstOrDefault(j => j.NomeGame.Equals(selecionado, StringComparison.OrdinalIgnoreCase))
                ?? JogosFiltrados.FirstOrDefault();
        }

        // =====================================================
        // TESTE A/B DAS CAPAS
        // =====================================================

        // Sorteia de novo a capa dos jogos que têm mais de uma.
        public void SortearCapas() {
            if (!Configuracao.TesteAB) {
                return;
            }

            foreach (Game jogo in Jogos.Where(j => j.TemTesteAB)) {
                List<string> outras = jogo.CapasVariantes.Where(c => c != jogo.IconeGame).ToList();
                jogo.IconeGame = outras[Random.Shared.Next(outras.Count)];

                TelemetriaService.Registrar("TesteAB", "Capa sorteada", jogo.NomeGame, dados: new() {
                    ["capa"] = jogo.CapaNome,
                    ["variantes"] = jogo.CapasVariantes.Count
                });
            }
        }

        // =====================================================
        // BOTÃO JOGAR
        // =====================================================

        public string TextoBotaoJogar {
            get {
                if (JogoEmExecucao) return "EM EXECUÇÃO";
                if (JogoSelecionadoSincronizando) return "ATUALIZANDO";
                if (JogoSelecionado == null) return "JOGAR";
                if (string.IsNullOrWhiteSpace(JogoSelecionado.ExecutavelGame) || !File.Exists(JogoSelecionado.ExecutavelGame)) return "INDISPONÍVEL";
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
                JogoEmExecucaoMudou?.Invoke(value);
            }
        }

        private bool PodeJogar() {
            return !JogoEmExecucao
                   && !JogoSelecionadoSincronizando
                   && JogoSelecionado != null
                   && !string.IsNullOrWhiteSpace(JogoSelecionado.ExecutavelGame)
                   && File.Exists(JogoSelecionado.ExecutavelGame);
        }

        private async void Jogar() {
            if (JogoSelecionado == null || JogoEmExecucao || !File.Exists(JogoSelecionado.ExecutavelGame)) {
                return;
            }

            Game jogo = JogoSelecionado;
            string executavel = jogo.ExecutavelGame;
            DateTime inicio = DateTime.Now;
            int? codigoSaida = null;
            string? erro = null;
            long memoriaPico = 0;
            TimeSpan cpuTotal = TimeSpan.Zero;

            _encerradoComEsc = false;
            _encerradoPorTravar = false;
            _jogouDesdeSelecao = true;

            try {
                JogoEmExecucao = true;
                TelemetriaService.Registrar("Jogo", "Jogo iniciado", jogo.NomeGame, dados: new() { ["capa"] = jogo.CapaNome });

                // Jogo de navegador: roda dentro do hub, em tela cheia.
                if (jogo.EhJogoNavegador) {
                    if (AbrirJogoNavegador != null) {
                        await AbrirJogoNavegador(executavel);
                    }

                    return;
                }

                // O jogo ganha a máquina: hub com prioridade baixa enquanto isso.
                DefinirPrioridadeHub(ProcessPriorityClass.BelowNormal);

                // Jogos Unity: pede tela cheia já na abertura.
                string pastaExe = Path.GetDirectoryName(executavel)!;
                bool unity = File.Exists(Path.Combine(pastaExe, "UnityPlayer.dll"));

                _processoJogoAtual = Process.Start(new ProcessStartInfo {
                    FileName = executavel,
                    WorkingDirectory = pastaExe,
                    Arguments = unity ? "-screen-fullscreen 1 -window-mode borderless" : string.Empty,
                    UseShellExecute = true
                });

                if (_processoJogoAtual == null) {
                    return;
                }

                await WindowFocusService.DarFocoAoProcesso(_processoJogoAtual);

                _pastaJogoAtual = Path.GetDirectoryName(executavel);

                // Amostra memória/CPU do jogo a cada 5 s (dado útil para os devs)
                // e fecha o jogo se a janela parar de responder por muito tempo.
                DateTime? semResponderDesde = null;
                while (!_processoJogoAtual.HasExited) {
                    try {
                        _processoJogoAtual.Refresh();
                        memoriaPico = Math.Max(memoriaPico, _processoJogoAtual.PeakWorkingSet64);
                        cpuTotal = _processoJogoAtual.TotalProcessorTime;

                        if (_processoJogoAtual.MainWindowHandle != IntPtr.Zero && !_processoJogoAtual.Responding) {
                            semResponderDesde ??= DateTime.Now;
                            if ((DateTime.Now - semResponderDesde.Value).TotalSeconds >= SegundosParaTravado) {
                                TelemetriaService.Registrar("Jogo", "Jogo travou", jogo.NomeGame);
                                EncerrarJogoAtual();
                                _encerradoComEsc = false;
                                _encerradoPorTravar = true;
                                SolicitarMensagem?.Invoke($"{jogo.NomeGame} parou de responder e foi fechado.");
                            }
                        } else {
                            semResponderDesde = null;
                        }
                    } catch {
                    }

                    await Task.WhenAny(_processoJogoAtual.WaitForExitAsync(), Task.Delay(5000));
                }

                try { codigoSaida = _processoJogoAtual.ExitCode; } catch { }

                // Jogo que abre por um "lançador" (o .exe fecha e abre outro):
                // continua esperando enquanto houver programa rodando da pasta do jogo.
                while (true) {
                    List<Process> restantes = ProcessosDaPasta(_pastaJogoAtual);
                    restantes.ForEach(p => p.Dispose());

                    if (restantes.Count == 0) {
                        break;
                    }

                    await Task.Delay(500);
                }
            } catch (Exception ex) {
                erro = ex.Message;
                SolicitarMensagem?.Invoke($"Não foi possível iniciar o jogo. {ex.Message}");
            } finally {
                double segundos = (DateTime.Now - inicio).TotalSeconds;
                bool falhou = erro != null || _encerradoPorTravar || (segundos < 10 && codigoSaida is not null and not 0);

                TelemetriaService.Registrar("Jogo", "Sessao de jogo", jogo.NomeGame, erro, new() {
                    ["segundos"] = Math.Round(segundos),
                    ["codigoSaida"] = codigoSaida,
                    ["encerradoPor"] = _encerradoPorTravar ? "travou" : _encerradoComEsc ? "esc" : erro != null ? "erro" : "normal",
                    ["falhou"] = falhou,
                    ["memoriaPicoMb"] = memoriaPico / (1024 * 1024),
                    ["cpuSegundos"] = Math.Round(cpuTotal.TotalSeconds),
                    ["capa"] = jogo.CapaNome
                });

                _processoJogoAtual = null;
                _pastaJogoAtual = null;
                JogoEmExecucao = false;
                DefinirPrioridadeHub(ProcessPriorityClass.Normal);

                SolicitarFocoJanelaPrincipal?.Invoke();

                // Depois de jogar de verdade: sugere avaliar.
                // jogou de verdade (15 s ou mais): quem só abriu e fechou não é incomodado
                if (Configuracao.SugerirAvaliacao && !falhou && segundos >= 15) {
                    AbrirAvaliacao(sugerida: true);
                } else {
                    SolicitarTelaPrincipal?.Invoke();
                }
            }
        }

        private static void DefinirPrioridadeHub(ProcessPriorityClass prioridade) {
            try {
                Process.GetCurrentProcess().PriorityClass = prioridade;
            } catch {
            }
        }

        // Abre o jogo .html em tela cheia; termina quando a janela fecha.
        public Func<string, Task>? AbrirJogoNavegador { get; set; }
        public Action? FecharJogoNavegador { get; set; }

        public void EncerrarJogoAtual() {
            if (!JogoEmExecucao) {
                return;
            }

            _encerradoComEsc = true;

            if (JogoSelecionado?.EhJogoNavegador == true && _processoJogoAtual == null) {
                FecharJogoNavegador?.Invoke();
                return;
            }
            DefinirPrioridadeHub(ProcessPriorityClass.Normal);

            Process? principal = _processoJogoAtual;
            string? pasta = _pastaJogoAtual;
            string? nome = JogoSelecionado?.NomeGame;

            // Fecha em segundo plano: a tela do hub não espera.
            _ = Task.Run(() => {
                try {
                    if (principal != null && !principal.HasExited) {
                        principal.Kill(); // o principal primeiro (rápido)
                    }
                } catch (Exception ex) {
                    TelemetriaService.Registrar("Erro", "Erro ao encerrar jogo", nome, ex.Message);
                }

                // Depois o que o jogo abriu por fora (lançador → jogo de verdade).
                foreach (Process p in ProcessosDaPasta(pasta)) {
                    try { p.Kill(); } catch { }
                    p.Dispose();
                }
            });
        }

        private string? _pastaJogoAtual;

        // Programas rodando a partir da pasta do jogo (menos o próprio hub).
        // Lê só o caminho do .exe (rápido), sem abrir os módulos de cada processo.
        private static List<Process> ProcessosDaPasta(string? pasta) {
            List<Process> achados = new();

            if (string.IsNullOrEmpty(pasta)) {
                return achados;
            }

            string raiz = Path.GetFullPath(pasta).TrimEnd('\\') + "\\";
            int meuId = Environment.ProcessId;
            StringBuilder caminho = new(1024);

            foreach (Process p in Process.GetProcesses()) {
                bool achou = false;

                if (p.Id != meuId && p.Id > 4) {
                    IntPtr h = OpenProcess(0x1000 /* QUERY_LIMITED_INFORMATION */, false, p.Id);

                    if (h != IntPtr.Zero) {
                        int tamanho = caminho.Capacity;
                        caminho.Clear();
                        achou = QueryFullProcessImageName(h, 0, caminho, ref tamanho)
                                && caminho.ToString().StartsWith(raiz, StringComparison.OrdinalIgnoreCase);
                        CloseHandle(h);
                    }
                }

                if (achou) {
                    achados.Add(p);
                } else {
                    p.Dispose();
                }
            }

            return achados;
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern IntPtr OpenProcess(int acesso, bool herdar, int id);

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder texto, ref int tamanho);

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr h);

        // =====================================================
        // AVALIAÇÃO
        // =====================================================

        private string _comentarioAvaliacao = string.Empty;

        public string ComentarioAvaliacao {
            get => _comentarioAvaliacao;
            set { _comentarioAvaliacao = value; OnPropertyChanged(); }
        }

        private bool _avaliacaoSugerida;

        // true = tela aberta sozinha depois de jogar ("Curtiu? Dá uma nota").
        public bool AvaliacaoSugerida {
            get => _avaliacaoSugerida;
            private set { _avaliacaoSugerida = value; OnPropertyChanged(); }
        }

        private string _notaMediaJogoSelecionado = "-";

        public string NotaMediaJogoSelecionado {
            get => _notaMediaJogoSelecionado;
            private set { _notaMediaJogoSelecionado = value; OnPropertyChanged(); }
        }

        private int _quantidadeAvaliacoes;

        public int QuantidadeAvaliacoes {
            get => _quantidadeAvaliacoes;
            private set { _quantidadeAvaliacoes = value; OnPropertyChanged(); }
        }

        private void AtualizarNotaMediaJogoSelecionado() {
            if (JogoSelecionado == null) {
                NotaMediaJogoSelecionado = "-";
                QuantidadeAvaliacoes = 0;
                return;
            }

            // Todas as máquinas (o que já veio do Drive) + esta.
            List<Avaliacao> doJogo = _avaliacaoService.CarregarTodas()
                .Where(a => a.NomeGame.Equals(JogoSelecionado.NomeGame, StringComparison.OrdinalIgnoreCase))
                .ToList();

            List<double> notas = doJogo.SelectMany(a => a.Criterios).Where(c => c.Nota > 0).Select(c => c.Nota).ToList();

            QuantidadeAvaliacoes = doJogo.Count;
            NotaMediaJogoSelecionado = notas.Count == 0 ? "-" : notas.Average().ToString("0.0");
        }

        private void AbrirAvaliacao(bool sugerida) {
            if (JogoSelecionado == null) {
                return;
            }

            AvaliacaoSugerida = sugerida;
            TelemetriaService.Registrar("Avaliacao", sugerida ? "Avaliacao sugerida" : "Tela de avaliacao aberta", JogoSelecionado.NomeGame);
            SolicitarTelaAvaliacao?.Invoke();
        }

        private bool PodeSalvarAvaliacao() {
            return JogoSelecionado?.CriteriosAvaliacao.Any(c => c.Nota > 0) == true;
        }

        private void SalvarAvaliacao() {
            if (JogoSelecionado == null) {
                return;
            }

            _avaliacaoService.SalvarAvaliacao(new Avaliacao {
                NomeGame = JogoSelecionado.NomeGame,
                DataAvaliacao = DateTime.Now,
                Comentario = ComentarioAvaliacao,
                Capa = JogoSelecionado.CapaNome,
                SugeridaAposJogar = AvaliacaoSugerida,
                Criterios = JogoSelecionado.CriteriosAvaliacao
                    .Select(c => new CriterioAvaliacao { NomeCriterio = c.NomeCriterio, Nota = c.Nota })
                    .ToList()
            });

            TelemetriaService.Registrar("Avaliacao", "Avaliacao salva", JogoSelecionado.NomeGame, dados: new() {
                ["sugerida"] = AvaliacaoSugerida
            });

            AtualizarNotaMediaJogoSelecionado();
            LimparAvaliacao();
            SolicitarTelaPrincipal?.Invoke();
            SolicitarMensagem?.Invoke("Valeu! Sua avaliação foi registrada.");
        }

        // A janela de avaliação foi fechada sem enviar.
        public void FecharAvaliacao() => VoltarTelaPrincipal();

        private void VoltarTelaPrincipal() {
            if (AvaliacaoSugerida && JogoSelecionado != null) {
                TelemetriaService.Registrar("Avaliacao", "Avaliacao sugerida pulada", JogoSelecionado.NomeGame);
            }

            LimparAvaliacao();
            SolicitarTelaPrincipal?.Invoke();
        }

        private void LimparAvaliacao() {
            foreach (CriterioAvaliacao c in JogoSelecionado?.CriteriosAvaliacao ?? new()) {
                c.Nota = 0;
            }

            ComentarioAvaliacao = string.Empty;
            AvaliacaoSugerida = false;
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

        // Pasta do jogo que está sendo baixado agora (só ele fica bloqueado).
        private string? _jogoSincronizando;

        private bool JogoSelecionadoSincronizando =>
            Sincronizando
            && JogoSelecionado != null
            && string.Equals(Path.GetFileName(JogoSelecionado.PastaGame), _jogoSincronizando, StringComparison.OrdinalIgnoreCase);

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
        // DRIVE: JOGOS
        // =====================================================

        public async Task SincronizarDriveAsync() {
            if (Sincronizando) {
                return;
            }

            string pastaId = SegredosService.Carregar().DrivePastaId;

            if (string.IsNullOrWhiteSpace(pastaId)) {
                MostrarStatus(new StatusSincronizacao("Drive não configurado", 0));
                return;
            }

            IFonteDrive fonte = SincronizadorJogos.CriarFontePadrao()!;
            Sincronizando = true;
            Progress<StatusSincronizacao> progresso = new Progress<StatusSincronizacao>(MostrarStatus);

            try {
                SincronizadorJogos sincronizador = new SincronizadorJogos(fonte, _gameService.PastaJogos) {
                    // Não disputa disco/internet com um jogo rodando.
                    Pausar = () => _jogoEmExecucao,
                    Ignorar = nome => AdicionarJogoService.Pendentes().Contains(nome, StringComparer.OrdinalIgnoreCase)
                };

                ResultadoSincronizacao resultado = await Task.Run(() =>
                    sincronizador.SincronizarAsync(pastaId, progresso, CancellationToken.None));

                TelemetriaService.Registrar("Drive", "Sincronizacao concluida", dados: new() {
                    ["fonte"] = fonte.Descricao,
                    ["jogos"] = resultado.JogosNoDrive,
                    ["baixados"] = resultado.ArquivosBaixados,
                    ["removidos"] = resultado.ArquivosRemovidos,
                    ["erros"] = resultado.Erros
                });

                MostrarStatus(new StatusSincronizacao(
                    resultado.Erros.Count == 0
                        ? $"{resultado.JogosNoDrive} jogos do Drive em dia"
                        : $"Drive: {resultado.Erros.Count} jogo(s) com erro",
                    100));
            } catch (Exception ex) {
                TelemetriaService.Registrar("Erro", "Erro ao sincronizar com o Drive", detalhes: ex.Message);
                // Sem internet ou proxy bloqueando: segue com os jogos da máquina.
                MostrarStatus(new StatusSincronizacao("Sem conexão com o Drive. Usando jogos locais", 0));
            } finally {
                _jogoSincronizando = null;
                Sincronizando = false;

                if (!JogoEmExecucao) {
                    AtualizarListaJogos();
                }
            }

            if (AdicionarJogoService.Pendentes().Count > 0 && !JogoEmExecucao) {
                _ = EnviarJogosPendentesAsync();
            }
        }

        // =====================================================
        // DRIVE: AVALIAÇÕES E LOGS
        // =====================================================

        public async Task<string> EnviarDadosAsync(IProgress<string>? progresso = null) {
            NuvemDadosService nuvem = new NuvemDadosService();

            if (!nuvem.Configurado) {
                return "Script de dados não configurado (veja o README).";
            }

            ResultadoEnvioDados r = await Task.Run(() => nuvem.SincronizarAsync(progresso, CancellationToken.None));

            _avaliacaoService.InvalidarCache();
            AtualizarNotaMediaJogoSelecionado();

            if (r.Erro != null) {
                // o texto técnico vai para o log; na tela, uma frase curta
                TelemetriaService.Registrar("Erro", "Erro ao enviar dados", detalhes: r.Erro);
                return SemInternet(r.Erro)
                    ? "Sem internet agora. Avaliações e logs ficam guardados e vão depois."
                    : "Não deu para enviar agora. Fica guardado e vai depois.";
            }

            return $"Dados em dia: {r.LotesEnviados} lote(s) enviado(s), {r.AvaliacoesRecebidas} avaliação(ões) nova(s) de outras máquinas.";
        }

        private static bool SemInternet(string erro) {
            string e = erro.ToLowerInvariant();
            return new[] { "conex", "connection", "recus", "refused", "tempo limite", "timed out", "timeout", "host", "proxy", "página em vez", "rede", "network", "dns" }
                .Any(e.Contains);
        }

        // O que ainda não foi para o Drive (perguntado ao fechar o hub).
        public List<string> PendenciasAoSair() {
            List<string> lista = new();
            bool nuvem = new NuvemDadosService().Configurado;

            if (nuvem) {
                int avaliacoes = AvaliacoesPendentes;
                int eventos = Configuracao.EnviarDados ? EventosPendentes : 0;
                if (avaliacoes > 0) lista.Add(avaliacoes == 1 ? "1 avaliação" : $"{avaliacoes} avaliações");
                if (eventos > 0) lista.Add(eventos == 1 ? "1 registro de uso" : $"{eventos} registros de uso");
            }

            if (EnviadorScript.Configurado) {
                foreach (string jogo in AdicionarJogoService.Pendentes()) {
                    lista.Add($"o jogo {jogo} (adicionado nesta máquina)");
                }
            }

            return lista;
        }

        public async Task EnviarPendenciasAsync(IProgress<string> progresso) {
            if (EnviadorScript.Configurado && AdicionarJogoService.Pendentes().Count > 0) {
                await EnviarJogosPendentesAsync(new Progress<StatusSincronizacao>(s => progresso.Report(s.Texto)));
            }

            progresso.Report("Enviando avaliações e registros...");
            string r = await EnviarDadosAsync(progresso);
            progresso.Report(r);
        }

        public int AvaliacoesPendentes => FilaEnvio.ContarPendentes("avaliacoes");
        public int EventosPendentes => FilaEnvio.ContarPendentes("eventos");

        // =====================================================
        // ADICIONAR JOGO (de fora para a pasta local, depois para o Drive)
        // =====================================================

        public async Task<string> AdicionarJogoAsync(string origem, IProgress<StatusSincronizacao> progresso) {
            string nome;

            try {
                progresso.Report(new StatusSincronizacao("Copiando o jogo para a pasta de jogos", null));
                nome = await Task.Run(() => AdicionarJogoService.Adicionar(origem, _gameService.PastaJogos));
            } catch (Exception ex) {
                return "Não deu para adicionar: " + ex.Message;
            }

            TelemetriaService.Registrar("Drive", "Jogo adicionado", nome);
            AtualizarListaJogos();
            JogoSelecionado = Jogos.FirstOrDefault(j => j.NomeGame.Equals(nome, StringComparison.OrdinalIgnoreCase)) ?? JogoSelecionado;

            if (!EnviadorScript.Configurado && !EnviadorDrive.Configurado) {
                return $"{nome} adicionado (o envio para o Drive não está configurado).";
            }

            AdicionarJogoService.MarcarPendente(nome);
            string envio = await EnviarJogosPendentesAsync(progresso);
            return $"{nome} adicionado. {envio}";
        }

        private static readonly SemaphoreSlim EnvioJogos = new SemaphoreSlim(1, 1);

        // Manda para o Drive os jogos adicionados que ainda não foram (sem internet: fica para depois).
        public async Task<string> EnviarJogosPendentesAsync(IProgress<StatusSincronizacao>? progresso = null) {
            if (!EnviadorScript.Configurado || !await EnvioJogos.WaitAsync(0)) {
                return "";
            }

            List<string> mensagens = new();

            try {
                foreach (string nome in AdicionarJogoService.Pendentes()) {
                    string pasta = Path.Combine(_gameService.PastaJogos, nome);

                    if (!Directory.Exists(pasta)) {
                        AdicionarJogoService.MarcarEnviado(nome); // foi apagado da máquina
                        continue;
                    }

                    try {
                        int n = await Task.Run(() => new EnviadorScript().EnviarJogoAsync(pasta, progresso, CancellationToken.None));
                        AdicionarJogoService.MarcarEnviado(nome);
                        TelemetriaService.Registrar("Drive", "Jogo enviado", nome, $"Arquivos: {n}");
                        mensagens.Add($"{nome} já está no Drive.");
                    } catch (JogoOcupadoException ex) {
                        mensagens.Add($"{nome}: {ex.Message}; tento de novo depois.");
                    } catch (Exception ex) {
                        TelemetriaService.Registrar("Erro", "Erro ao enviar jogo", nome, ex.Message);
                        mensagens.Add($"{nome} vai para o Drive depois ({ex.GetBaseException().Message}).");
                    }
                }
            } finally {
                EnvioJogos.Release();
            }

            return string.Join(" ", mensagens);
        }

        public async Task<string> EnviarJogoParaDriveAsync(Game jogo, IProgress<StatusSincronizacao> progresso) {
            if (EnviadorScript.Configurado) {
                AdicionarJogoService.MarcarPendente(Path.GetFileName(jogo.PastaGame.TrimEnd(Path.DirectorySeparatorChar)));
                return await EnviarJogosPendentesAsync(progresso);
            }

            try {
                int enviados = await new EnviadorDrive().EnviarJogoAsync(jogo.PastaGame, progresso, CancellationToken.None);
                TelemetriaService.Registrar("Drive", "Jogo enviado", jogo.NomeGame, $"Arquivos: {enviados}");
                return $"{jogo.NomeGame} enviado. {enviados} arquivo(s) novos ou alterados.";
            } catch (Exception ex) {
                TelemetriaService.Registrar("Erro", "Erro ao enviar jogo", jogo.NomeGame, ex.Message);
                return $"Não foi possível enviar: {ex.Message}";
            }
        }

        // =====================================================
        // CONFIGURAÇÕES / SAIR
        // =====================================================

        private void AbrirConfiguracoes() {
            SolicitarTelaConfiguracoes?.Invoke();
        }

        public void AplicarConfiguracoes(ConfiguracaoHub configuracao) {
            bool mudouPasta = !string.Equals(configuracao.PastaJogos, _gameService.PastaJogos, StringComparison.OrdinalIgnoreCase);

            Configuracao = configuracao;
            TelemetriaService.Ativa = configuracao.EnviarDados;
            RedeService.Aplicar(configuracao);
            QuiosqueService.Aplicar(configuracao, _configuracaoService);

            if (mudouPasta) {
                _gameService.DefinirPastaJogos(configuracao.PastaJogos);
                _avaliacaoService = new AvaliacaoService(_gameService.PastaJogos);
                AtualizarListaJogos();
                _ = SincronizarDriveAsync();
            }

            OnPropertyChanged(nameof(Configuracao));
            TelemetriaService.Registrar("Configuracao", "Configuracoes aplicadas", dados: new() {
                ["modoAdmin"] = configuracao.ModoAdmin,
                ["proxy"] = configuracao.ProxyModo
            });
        }

        private void Sair() {
            SolicitarSaida?.Invoke();
        }

        public void MostrarAviso(string texto) => SolicitarMensagem?.Invoke(texto);

        // Dados da máquina, uma vez por abertura (ajuda a entender desempenho).
        private static Dictionary<string, object?> InformacoesDaMaquina() {
            string? cpu = null;
            try {
                cpu = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) as string;
            } catch {
            }

            return new() {
                ["cpu"] = cpu?.Trim(),
                ["nucleos"] = Environment.ProcessorCount,
                ["ramGb"] = Math.Round(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024d / 1024 / 1024, 1),
                ["tela"] = $"{SystemParameters.PrimaryScreenWidth:0}x{SystemParameters.PrimaryScreenHeight:0}",
                ["placaVideoNivel"] = RenderCapability.Tier >> 16,
                ["windows"] = Environment.OSVersion.VersionString
            };
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? nomePropriedade = null) {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nomePropriedade));
        }
    }
}
