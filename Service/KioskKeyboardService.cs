using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Input;

namespace GrafhoGameHub.Service {
    public class KioskKeyboardService {
        public event Action? EscPressionadoTresVezes;

        // false = só conta o ESC ESC ESC; Windows, Alt+Tab etc. funcionam.
        public bool BloquearAtalhos { get; set; } = true;
        private int _quantidadeEsc;

        private DateTime _ultimoEsc =
            DateTime.MinValue;
        private const int WH_KEYBOARD_LL = 13;

        private const int WM_KEYDOWN = 0x0100;
        private const int WM_SYSKEYDOWN = 0x0104;

        private IntPtr _hookId = IntPtr.Zero;

        private readonly LowLevelKeyboardProc _procedimentoHook;


        public KioskKeyboardService() {
            _procedimentoHook =
                ProcessarTecla;
        }


        public void Iniciar() {
            if (_hookId != IntPtr.Zero) {
                return;
            }

            _hookId =
                InstalarHook(
                    _procedimentoHook
                );
        }


        public void Parar() {
            if (_hookId == IntPtr.Zero) {
                return;
            }

            UnhookWindowsHookEx(
                _hookId
            );

            _hookId =
                IntPtr.Zero;
        }


        // true quando chegou no terceiro ESC seguido.
        private bool ContarEsc() {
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
            EscPressionadoTresVezes?.Invoke();
            return true;
        }

        private IntPtr ProcessarTecla(int nCode, IntPtr wParam, IntPtr lParam) {
            if (nCode >= 0 &&
                (
                    wParam == (IntPtr)WM_KEYDOWN ||
                    wParam == (IntPtr)WM_SYSKEYDOWN
                )) {
                int codigoTecla =
                    Marshal.ReadInt32(
                        lParam
                    );


                Key tecla =
                    KeyInterop.KeyFromVirtualKey(
                        codigoTecla
                    );


                bool altPressionado =
                    Keyboard.IsKeyDown(
                        Key.LeftAlt
                    )
                    ||
                    Keyboard.IsKeyDown(
                        Key.RightAlt
                    );


                bool ctrlPressionado =
                    Keyboard.IsKeyDown(
                        Key.LeftCtrl
                    )
                    ||
                    Keyboard.IsKeyDown(
                        Key.RightCtrl
                    );


                bool shiftPressionado =
                    Keyboard.IsKeyDown(
                        Key.LeftShift
                    )
                    ||
                    Keyboard.IsKeyDown(
                        Key.RightShift
                    );


                if (!BloquearAtalhos) {
                    if (tecla == Key.Escape) {
                        ContarEsc();
                    }

                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                // =========================
                // TECLA WINDOWS
                // =========================

                if (
                    tecla == Key.LWin ||
                    tecla == Key.RWin
                ) {
                    return (IntPtr)1;
                }


                // =========================
                // ALT + TAB
                // =========================

                if (
                    tecla == Key.Tab &&
                    altPressionado
                ) {
                    return (IntPtr)1;
                }


                // =========================
                // CTRL + ESC
                // =========================

                if (
                    tecla == Key.Escape &&
                    ctrlPressionado
                ) {
                    return (IntPtr)1;
                }


                // =========================
                // ALT + ESC
                // =========================

                if (
                    tecla == Key.Escape &&
                    altPressionado
                ) {
                    return (IntPtr)1;
                }


                // =========================
                // CTRL + SHIFT + ESC
                // =========================

                if (
                    tecla == Key.Escape &&
                    ctrlPressionado &&
                    shiftPressionado
                ) {
                    return (IntPtr)1;
                }

                if (tecla == Key.Escape && ContarEsc()) {
                    return (IntPtr)1;
                }
            }


            return CallNextHookEx(
                _hookId,
                nCode,
                wParam,
                lParam
            );
        }


        private static IntPtr InstalarHook(
            LowLevelKeyboardProc procedimento) {
            using Process processoAtual =
                Process.GetCurrentProcess();

            using ProcessModule moduloAtual =
                processoAtual.MainModule!;


            return SetWindowsHookEx(
                WH_KEYBOARD_LL,
                procedimento,
                GetModuleHandle(
                    moduloAtual.ModuleName
                ),
                0
            );
        }


        private delegate IntPtr LowLevelKeyboardProc(
            int nCode,
            IntPtr wParam,
            IntPtr lParam
        );


        [DllImport(
            "user32.dll",
            CharSet = CharSet.Auto,
            SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(
            int idHook,
            LowLevelKeyboardProc procedimento,
            IntPtr modulo,
            uint threadId
        );


        [DllImport(
            "user32.dll",
            CharSet = CharSet.Auto,
            SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(
            IntPtr hookId
        );


        [DllImport(
            "user32.dll",
            CharSet = CharSet.Auto,
            SetLastError = true)]
        private static extern IntPtr CallNextHookEx(
            IntPtr hookId,
            int nCode,
            IntPtr wParam,
            IntPtr lParam
        );


        [DllImport(
            "kernel32.dll",
            CharSet = CharSet.Auto,
            SetLastError = true)]
        private static extern IntPtr GetModuleHandle(
            string? nomeModulo
        );
    }
}