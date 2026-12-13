using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace GrafhoGameHub.Converter {
    public class CaminhoImagemConverter : IValueConverter {
        public object? Convert(
            object value,
            Type targetType,
            object parameter,
            CultureInfo culture) {
            if (value is not string caminhoImagem) {
                return null;
            }

            if (string.IsNullOrWhiteSpace(caminhoImagem)) {
                return null;
            }

            if (!File.Exists(caminhoImagem)) {
                return null;
            }

            try {
                BitmapImage imagem =
                    new BitmapImage();

                imagem.BeginInit();

                imagem.CacheOption =
                    BitmapCacheOption.OnLoad;

                // Capas aparecem pequenas: decodificar menor
                // poupa memória e CPU em máquina fraca.
                imagem.DecodePixelWidth =
                    int.TryParse(parameter as string, out int largura) ? largura : 320;

                imagem.UriSource =
                    new Uri(
                        caminhoImagem,
                        UriKind.Absolute
                    );

                imagem.EndInit();

                imagem.Freeze();

                return imagem;
            } catch {
                return null;
            }
        }

        public object ConvertBack(
            object value,
            Type targetType,
            object parameter,
            CultureInfo culture) {
            throw new NotSupportedException();
        }
    }
}