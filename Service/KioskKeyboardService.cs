using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GrafhoGameHub.Service {
    /// <summary>
    /// Teclado do quiosque: bloqueia Windows/Alt+Tab/Ctrl+Esc e conta ESC ESC ESC.
    ///
    /// Por que roda numa thread própria: o Windows REMOVE em silêncio um hook de
    /// teclado que demora para responder. Se o hook ficasse na thread da janela
    /// (ocupada com WebView, sincronização, prioridade baixa durante o jogo), ele
    /// sumia e o ESC ESC ESC parava de funcionar. Aqui ele tem uma thread só dele,
    /// é reinstalado de tempos em tempos e ainda há uma leitura direta da tecla
    /// ESC (GetAsyncKeyState) como reserva, para jogos que "engolem" o teclado.
    /// </summary>
    public class KioskKeyboardService {
        public event Action? EscPressionadoTresVezes;

        // false = só conta o ESC ESC ESC; Windows, Alt+Tab etc. funcionam.
        public bool BloquearAtalhos { get; set; } = true;

        // Liga a leitura de reserva (usado enquanto um jogo roda).
        public bool VigiarEsc { get; set; }

        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const uint WM_QUIT = 0x0012;
        private const uint WM_REINSTALAR = 0x0400 + 77;
        private const int VK_ESCAPE = 0x1B, VK_TAB = 0x09, VK_LWIN = 0x5B, VK_RWIN = 0x5C;
        private const int VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12;
        private const uint LLKHF_INJECTED = 0x10, LLKHF_ALTDOWN = 0x20;

        private readonly LowLevelKeyboardProc _procedimentoHook;
        private readonly object _trava = new();
        private IntPtr _hookId = IntPtr.Zero;
        private uint _idThreadHook;
        private System.Threading.Timer? _timerReinstalar;
        private volatile bool _rodando;

        private int _quantidadeEsc;
        private DateTime _ultimoEsc = DateTime.MinValue;

        public KioskKeyboardService() {
            _procedimentoHook = ProcessarTecla;
        }

        public void Iniciar() {
            if (_rodando) {
                return;
            }

            _rodando = true;

            new Thread(LacoDoHook) { IsBackground = true, Name = "Teclado do quiosque", Priority = ThreadPriority.Highest }.Start();

            // Reserva: lê a tecla ESC direto, a cada 25 ms, enquanto um jogo roda.
            new Thread(LacoReserva) { IsBackground = true, Name = "ESC reserva", Priority = ThreadPriority.AboveNormal }.Start();

            // Reinstala o hook a cada 15 s (se o Windows tiver tirado, volta).
            _timerReinstalar = new System.Threading.Timer(_ => Postar(WM_REINSTALAR), null, 15000, 15000);
        }

        public void Parar() {
            if (!_rodando) {
                return;
            }

            _rodando = false;
            _timerReinstalar?.Dispose();
            Postar(WM_QUIT);
        }

        private void Postar(uint mensagem) {
            if (_idThreadHook != 0) {
                PostThreadMessage(_idThreadHook, mensagem, IntPtr.Zero, IntPtr.Zero);
            }
        }

        // =====================================================
        // THREAD DO HOOK (com laço de mensagens próprio)
        // =====================================================

        private void LacoDoHook() {
            _idThreadHook = GetCurrentThreadId();
            Instalar();

            while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0) {
                if (msg.message == WM_REINSTALAR) {
                    Desinstalar();
                    Instalar();
                    continue;
                }

                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }

            Desinstalar();
        }

        private void Instalar() {
            using Process processo = Process.GetCurrentProcess();
            using ProcessModule modulo = processo.MainModule!;
            _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _procedimentoHook, GetModuleHandle(modulo.ModuleName), 0);
        }

        private void Desinstalar() {
            if (_hookId != IntPtr.Zero) {
                UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
        }

        private static bool Apertada(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

        private IntPtr ProcessarTecla(int nCode, IntPtr wParam, IntPtr lParam) {
            if (nCode >= 0 && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN)) {
                KBDLLHOOKSTRUCT info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                int vk = (int)info.vkCode;
                bool alt = (info.flags & LLKHF_ALTDOWN) != 0 || Apertada(VK_MENU);
                bool ctrl = Apertada(VK_CONTROL);

                if (BloquearAtalhos) {
                    if (vk == VK_LWIN || vk == VK_RWIN) return (IntPtr)1;   // Windows
                    if (vk == VK_TAB && alt) return (IntPtr)1;               // Alt+Tab
                    if (vk == VK_ESCAPE && (ctrl || alt)) return (IntPtr)1;  // Ctrl+Esc, Alt+Esc, Ctrl+Shift+Esc
                }

                // Com a reserva ligada, quem conta o ESC é ela (evita contar duas vezes).
                if (vk == VK_ESCAPE && !alt && !ctrl && !VigiarEsc && (info.flags & LLKHF_INJECTED) == 0 && ContarEsc()) {
                    return (IntPtr)1;
                }
            }

            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        // =====================================================
        // RESERVA: lê o estado da tecla ESC direto
        // =====================================================

        private void LacoReserva() {
            bool estavaApertada = false;

            while (_rodando) {
                Thread.Sleep(25);

                if (!VigiarEsc) {
                    estavaApertada = false;
                    continue;
                }

                bool apertada = Apertada(VK_ESCAPE);

                if (apertada && !estavaApertada && !Apertada(VK_MENU) && !Apertada(VK_CONTROL)) {
                    ContarEsc();
                }

                estavaApertada = apertada;
            }
        }

        // true quando chegou no terceiro ESC seguido (dentro de 2 s).
        private bool ContarEsc() {
            lock (_trava) {
                DateTime agora = DateTime.Now;

                if ((agora - _ultimoEsc).TotalSeconds > 2) {
                    _quantidadeEsc = 0;
                }

                _ultimoEsc = agora;
                _quantidadeEsc++;

                if (_quantidadeEsc < 3) {
                    return false;
                }

                _quantidadeEsc = 0;
            }

            try { EscPressionadoTresVezes?.Invoke(); } catch { }
            return true;
        }

        // =====================================================
        // WIN32
        // =====================================================

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT {
            public uint vkCode, scanCode, flags, time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam, lParam;
            public uint time;
            public int ptX, ptY;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc procedimento, IntPtr modulo, uint threadId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hookId);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hookId, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        private static extern int GetMessage(out MSG msg, IntPtr hwnd, uint min, uint max);

        [DllImport("user32.dll")]
        private static extern bool TranslateMessage(ref MSG msg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref MSG msg);

        [DllImport("user32.dll")]
        private static extern bool PostThreadMessage(uint threadId, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr GetModuleHandle(string? nomeModulo);
    }
}
