using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GrafhoGameHub.Service {
    public static class WindowFocusService {
        private const int GWL_STYLE = -16;
        private const long WS_CAPTION = 0x00C00000L, WS_THICKFRAME = 0x00040000L, WS_SYSMENU = 0x00080000L,
                           WS_MINIMIZEBOX = 0x00020000L, WS_MAXIMIZEBOX = 0x00010000L, WS_POPUP = 0x80000000L;
        private const uint SWP_FRAMECHANGED = 0x0020, SWP_SHOWWINDOW = 0x0040;
        private const uint MONITOR_DEFAULTTONEAREST = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int cx, int cy, uint flags);

        // Se a janela do jogo não cobre o monitor inteiro, tira a borda/barra
        // de título e estica para a tela toda ("tela cheia sem bordas").
        // Jogos que já estão em tela cheia não são mexidos.
        public static void ForcarTelaCheia(IntPtr janela) {
            try {
                if (janela == IntPtr.Zero || !GetWindowRect(janela, out RECT r)) {
                    return;
                }

                MONITORINFO mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (!GetMonitorInfo(MonitorFromWindow(janela, MONITOR_DEFAULTTONEAREST), ref mi)) {
                    return;
                }

                RECT m = mi.rcMonitor;
                if (r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom) {
                    return; // já está em tela cheia
                }

                long estilo = GetWindowLongPtr(janela, GWL_STYLE).ToInt64();
                estilo &= ~(WS_CAPTION | WS_THICKFRAME | WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX);
                estilo |= WS_POPUP;
                SetWindowLongPtr(janela, GWL_STYLE, new IntPtr(estilo));
                SetWindowPos(janela, IntPtr.Zero, m.Left, m.Top, m.Right - m.Left, m.Bottom - m.Top, SWP_FRAMECHANGED | SWP_SHOWWINDOW);
            } catch {
            }
        }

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

                    // Jogo abriu em janela? Vira tela cheia sem bordas.
                    await Task.Delay(1500);
                    processo.Refresh();
                    if (!processo.HasExited) {
                        ForcarTelaCheia(processo.MainWindowHandle != IntPtr.Zero ? processo.MainWindowHandle : janela);
                    }

                    return;
                }

                await Task.Delay(100);
            }
        }
    }
}