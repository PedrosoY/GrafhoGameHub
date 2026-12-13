using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using GrafhoGameHub.Model;
using Microsoft.Win32;

namespace GrafhoGameHub.Service {
    // =====================================================
    // TRAVAS DO QUIOSQUE (modo admin) E "NUNCA DORMIR"
    //
    // Tudo por usuário (HKCU): não precisa de administrador
    // do Windows. Ctrl+Alt+Del não pode ser bloqueado por
    // programa nenhum, mas dá para tirar dele o Gerenciador
    // de Tarefas, Bloquear e Trocar senha.
    // =====================================================
    public static class QuiosqueService {
        private const string ChavePoliticas = @"Software\Microsoft\Windows\CurrentVersion\Policies\System";
        private const string ChaveIniciar = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string NomeIniciar = "GrafhoGameHub";

        private static readonly string[] ValoresPolitica = { "DisableTaskMgr", "DisableLockWorkstation", "DisableChangePassword" };

        public static string ArquivoSaidaAutorizada => Path.Combine(SegredosService.PastaDados, "saida-autorizada");

        // Aplica (ou desfaz) tudo conforme a configuração.
        public static void Aplicar(ConfiguracaoHub c, ConfiguracaoService servico) {
            bool travarGerenciador = c.ModoAdmin && c.BloquearGerenciadorTarefas && !Debugger.IsAttached;

            try {
                if (travarGerenciador) {
                    using RegistryKey chave = Registry.CurrentUser.CreateSubKey(ChavePoliticas);
                    foreach (string valor in ValoresPolitica) {
                        chave.SetValue(valor, 1, RegistryValueKind.DWord);
                    }

                    if (!c.GerenciadorBloqueadoPeloHub) {
                        c.GerenciadorBloqueadoPeloHub = true;
                        servico.Salvar(c);
                    }
                } else if (c.GerenciadorBloqueadoPeloHub) {
                    LiberarGerenciador();
                    c.GerenciadorBloqueadoPeloHub = false;
                    servico.Salvar(c);
                }
            } catch {
                // Política do domínio da faculdade pode impedir: segue sem.
            }

            try {
                using RegistryKey run = Registry.CurrentUser.CreateSubKey(ChaveIniciar);
                if (c.ModoAdmin && c.IniciarComWindows) {
                    run.SetValue(NomeIniciar, $"\"{CaminhoAtalhoEstavel()}\"");
                } else {
                    run.DeleteValue(NomeIniciar, throwOnMissingValue: false);
                }
            } catch {
            }

            ImpedirSuspensao(c.ImpedirSuspensao);
        }

        // Ao sair com a senha: devolve o Windows ao normal.
        public static void DesfazerAoSair(ConfiguracaoHub c, ConfiguracaoService servico) {
            if (c.GerenciadorBloqueadoPeloHub) {
                LiberarGerenciador();
                c.GerenciadorBloqueadoPeloHub = false;
                try { servico.Salvar(c); } catch { }
            }

            ImpedirSuspensao(false);
        }

        private static void LiberarGerenciador() {
            try {
                using RegistryKey? chave = Registry.CurrentUser.OpenSubKey(ChavePoliticas, writable: true);
                foreach (string valor in ValoresPolitica) {
                    chave?.DeleteValue(valor, throwOnMissingValue: false);
                }
            } catch {
            }
        }

        // O Velopack troca a pasta "current" a cada versão; o atalho
        // "GRAFHO Game Hub.exe" na raiz da instalação sempre abre a mais nova.
        public static string CaminhoAtalhoEstavel() {
            string exe = Environment.ProcessPath ?? "";
            string? pai = Path.GetDirectoryName(Path.GetDirectoryName(exe));

            if (pai != null) {
                string estavel = Path.Combine(pai, "GRAFHO Game Hub.exe");
                if (File.Exists(estavel)) {
                    return estavel;
                }
            }

            return exe;
        }

        // =====================================================
        // NUNCA DORMIR: avisa o Windows que o hub está em uso.
        // Não mexe no plano de energia; ao fechar volta ao normal.
        // =====================================================
        [Flags]
        private enum EstadoExecucao : uint {
            Continuo = 0x80000000,
            SistemaNecessario = 0x00000001,
            TelaNecessaria = 0x00000002
        }

        [DllImport("kernel32.dll")]
        private static extern EstadoExecucao SetThreadExecutionState(EstadoExecucao estado);

        private static Thread? _threadAcordado;
        private static volatile bool _manterAcordado;

        public static void ImpedirSuspensao(bool impedir) {
            _manterAcordado = impedir;

            // SetThreadExecutionState vale para a thread que chamou,
            // então uma thread própria segura o estado.
            if (impedir && _threadAcordado == null) {
                _threadAcordado = new Thread(() => {
                    while (_manterAcordado) {
                        SetThreadExecutionState(EstadoExecucao.Continuo | EstadoExecucao.SistemaNecessario | EstadoExecucao.TelaNecessaria);
                        Thread.Sleep(30_000);
                    }

                    SetThreadExecutionState(EstadoExecucao.Continuo);
                    _threadAcordado = null;
                }) { IsBackground = true, Name = "Acordado" };
                _threadAcordado.Start();
            }
        }

        // =====================================================
        // GUARDIÃO: processo pequeno que reabre o hub se ele for
        // fechado sem a senha (ou travar e morrer).
        // =====================================================
        public static void IniciarGuardiao() {
            try {
                File.Delete(ArquivoSaidaAutorizada);
                Process.Start(new ProcessStartInfo {
                    FileName = Environment.ProcessPath!,
                    Arguments = $"--guardiao {Environment.ProcessId}",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
            } catch {
            }
        }

        public static void AutorizarSaida() {
            try {
                Directory.CreateDirectory(SegredosService.PastaDados);
                File.WriteAllText(ArquivoSaidaAutorizada, DateTime.Now.ToString("O"));
            } catch {
            }
        }

        // Roda no processo "--guardiao <pid>" (sem janela).
        public static void RodarGuardiao(int pidHub) {
            try {
                using Process hub = Process.GetProcessById(pidHub);
                hub.WaitForExit();
            } catch {
                // já tinha fechado
            }

            Thread.Sleep(1500);

            if (File.Exists(ArquivoSaidaAutorizada)) {
                return; // saiu com senha ou para atualizar
            }

            // Já tem outro hub aberto? (ex.: reiniciou pela atualização)
            if (Process.GetProcessesByName("GrafhoGameHub").Any(p => p.Id != Environment.ProcessId)) {
                return;
            }

            Process.Start(new ProcessStartInfo { FileName = CaminhoAtalhoEstavel(), UseShellExecute = true });
        }
    }
}
