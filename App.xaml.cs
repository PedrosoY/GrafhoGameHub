using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GrafhoGameHub {
    public partial class App : Application {
        public App() {
            // PC fraco (vídeo integrado antigo / sem aceleração):
            // todas as animações rodam a 30 quadros/s. Continua
            // bonito e usa quase metade da CPU/GPU.
            int nivelVideo = RenderCapability.Tier >> 16;

            Timeline.DesiredFrameRateProperty.OverrideMetadata(
                typeof(Timeline),
                new FrameworkPropertyMetadata(nivelVideo >= 2 ? 60 : 30));
        }
    }
}
