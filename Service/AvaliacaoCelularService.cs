using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media.Imaging;
using GrafhoGameHub.Model;
using QRCoder;

namespace GrafhoGameHub.Service {
    // QR code para avaliar pelo celular: a pessoa avalia no próprio telefone e libera a máquina.
    // O link abre uma página do script do Drive; vale por 2 h e é assinado com o token (não dá para forjar).
    public static class AvaliacaoCelularService {
        public static string? Link(Game jogo) {
            Segredos s = SegredosService.Carregar();
            if (string.IsNullOrWhiteSpace(s.ScriptUrl) || string.IsNullOrWhiteSpace(s.ScriptToken)) return null;

            string maquina = MaquinaService.Identificador;
            long expira = DateTimeOffset.UtcNow.AddHours(2).ToUnixTimeSeconds();
            string criterios = string.Join(",", jogo.CriteriosAvaliacao.Select(c => c.NomeCriterio));
            string assinatura = Assinar(s.ScriptToken, $"{jogo.NomeGame}|{maquina}|{expira}|{criterios}");

            return $"{s.ScriptUrl}{(s.ScriptUrl.Contains('?') ? '&' : '?')}acao=celular"
                   + $"&j={Uri.EscapeDataString(jogo.NomeGame)}&m={Uri.EscapeDataString(maquina)}&e={expira}"
                   + $"&cr={Uri.EscapeDataString(criterios)}&s={assinatura}"; // "c" é reservado pelo Google
        }

        // 24 hex (96 bits) bastam e deixam o QR menos denso
        public static string Assinar(string token, string texto) =>
            Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(token), Encoding.UTF8.GetBytes(texto)))[..24];

        public static BitmapImage? Qr(string? link) {
            if (link == null) return null;
            using QRCodeGenerator gerador = new QRCodeGenerator();
            using QRCodeData dados = gerador.CreateQrCode(link, QRCodeGenerator.ECCLevel.L);
            byte[] png = new PngByteQRCode(dados).GetGraphic(8, new byte[] { 7, 11, 15 }, new byte[] { 228, 246, 252 });

            BitmapImage imagem = new BitmapImage();
            using MemoryStream ms = new MemoryStream(png);
            imagem.BeginInit();
            imagem.CacheOption = BitmapCacheOption.OnLoad;
            imagem.StreamSource = ms;
            imagem.EndInit();
            imagem.Freeze();
            return imagem;
        }
    }
}
