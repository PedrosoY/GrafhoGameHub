using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GrafhoGameHub.Service {
    public static class WindowFocusService {
        private const int SW_RESTORE = 9;

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(
            IntPtr hWnd
        );

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(
            IntPtr hWnd,
            int nCmdShow
        );

        public static async Task DarFocoAoProcesso(
            Process processo) {
            // Dá alguns segundos para a janela aparecer
            for (int tentativa = 0;
                 tentativa < 50;
                 tentativa++) {
                processo.Refresh();

                if (processo.HasExited) {
                    return;
                }

                IntPtr janela =
                    processo.MainWindowHandle;

                if (janela != IntPtr.Zero) {
                    ShowWindow(
                        janela,
                        SW_RESTORE
                    );

                    SetForegroundWindow(
                        janela
                    );

                    return;
                }

                await Task.Delay(100);
            }
        }
    }
}