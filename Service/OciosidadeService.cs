using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace GrafhoGameHub.Service {
    // =====================================================
    // OCIOSIDADE: ninguém mexe no mouse/teclado há X minutos.
    // Usa o relógio de entrada do Windows (vale para qualquer
    // janela), checado a cada 2 s: custo quase zero.
    // =====================================================
    public class OciosidadeService {
        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };

        public TimeSpan Limite { get; set; } = TimeSpan.FromMinutes(5);
        public bool Ocioso { get; private set; }

        // Enquanto um jogo roda, o jogador pode estar só olhando (cutscene): não conta.
        public Func<bool>? Pausado { get; set; }

        public event Action? EntrouOcioso;
        public event Action? SaiuOcioso;

        public OciosidadeService() {
            _timer.Tick += (_, _) => Verificar();
        }

        public void Iniciar() => _timer.Start();

        public static TimeSpan TempoSemEntrada() {
            LASTINPUTINFO info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            if (!GetLastInputInfo(ref info)) {
                return TimeSpan.Zero;
            }

            return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.dwTime));
        }

        private void Verificar() {
            if (Pausado?.Invoke() == true) {
                return;
            }

            bool agora = TempoSemEntrada() >= Limite;

            if (agora && !Ocioso) {
                Ocioso = true;
                EntrouOcioso?.Invoke();
            } else if (!agora && Ocioso) {
                Ocioso = false;
                SaiuOcioso?.Invoke();
            }
        }
    }
}
