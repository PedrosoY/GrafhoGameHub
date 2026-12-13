using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Drive.v3;
using Google.Apis.Services;

namespace GrafhoGameHub.Service.Drive {
    // Um arquivo ou pasta do Drive.
    public record ItemDrive(
        string Id,
        string Nome,
        bool EhPasta,
        DateTime? Modificado,
        string? Md5,
        long? Tamanho) {

        // O que usamos para saber se o arquivo mudou.
        public string Assinatura =>
            Md5 ?? Modificado?.ToUniversalTime().Ticks.ToString() ?? "sem-data";

        // Sem chave de API não temos data nem md5: só baixamos o que falta.
        public bool TemMetadados => Md5 != null || Modificado != null;
    }

    public interface IFonteDrive {
        string Descricao { get; }
        Task<List<ItemDrive>> ListarAsync(string pastaId, CancellationToken ct);
        Task BaixarAsync(ItemDrive arquivo, string destino, CancellationToken ct);
    }

    // =====================================================
    // API OFICIAL (chave de API para pasta pública ou
    // conta de serviço para pasta restrita)
    // =====================================================
    public class FonteDriveApi : IFonteDrive {
        private readonly DriveService _servico;

        public string Descricao { get; }

        public FonteDriveApi(string? apiKey, string? contaServicoJson) {
            BaseClientService.Initializer inicializador = new BaseClientService.Initializer {
                ApplicationName = "GrafhoGameHub"
            };

            if (!string.IsNullOrWhiteSpace(contaServicoJson)) {
#pragma warning disable CS0618
                inicializador.HttpClientInitializer = GoogleCredential
                    .FromJson(contaServicoJson)
                    .CreateScoped(DriveService.ScopeConstants.DriveReadonly);
#pragma warning restore CS0618
                Descricao = "Drive (conta de serviço)";
            } else {
                inicializador.ApiKey = apiKey;
                Descricao = "Drive (chave de API)";
            }

            _servico = new DriveService(inicializador);
        }

        public async Task<List<ItemDrive>> ListarAsync(string pastaId, CancellationToken ct) {
            List<ItemDrive> itens = new List<ItemDrive>();
            string? pagina = null;

            do {
                FilesResource.ListRequest pedido = _servico.Files.List();
                pedido.Q = $"'{pastaId}' in parents and trashed = false";
                pedido.Fields = "nextPageToken, files(id, name, mimeType, modifiedTime, md5Checksum, size)";
                pedido.PageSize = 1000;
                pedido.PageToken = pagina;
                pedido.SupportsAllDrives = true;
                pedido.IncludeItemsFromAllDrives = true;

                var resposta = await pedido.ExecuteAsync(ct);

                foreach (var arquivo in resposta.Files) {
                    bool ehPasta = arquivo.MimeType == "application/vnd.google-apps.folder";

                    // Docs/Planilhas do Google não são arquivos de jogo.
                    if (!ehPasta && arquivo.MimeType.StartsWith("application/vnd.google-apps.")) {
                        continue;
                    }

                    itens.Add(new ItemDrive(
                        arquivo.Id,
                        arquivo.Name,
                        ehPasta,
                        arquivo.ModifiedTimeDateTimeOffset?.UtcDateTime,
                        arquivo.Md5Checksum,
                        arquivo.Size));
                }

                pagina = resposta.NextPageToken;
            } while (pagina != null);

            return itens;
        }

        public async Task BaixarAsync(ItemDrive arquivo, string destino, CancellationToken ct) {
            await using FileStream saida = new FileStream(destino, FileMode.Create, FileAccess.Write, FileShare.None);

            FilesResource.GetRequest pedido = _servico.Files.Get(arquivo.Id);
            pedido.SupportsAllDrives = true;

            var progresso = await pedido.DownloadAsync(saida, ct);

            if (progresso.Exception != null) {
                throw progresso.Exception;
            }
        }
    }

    // =====================================================
    // SEM CHAVE (pasta pública): lê a página pública da
    // pasta. Não tem data/md5, então só baixa o que falta.
    // Serve para funcionar antes de criar a chave de API.
    // =====================================================
    public partial class FontePublicaSemChave : IFonteDrive {
        private static readonly HttpClient Http = new HttpClient(new HttpClientHandler {
            AllowAutoRedirect = true,
            AutomaticDecompression = DecompressionMethods.All
        }) {
            Timeout = TimeSpan.FromMinutes(30)
        };

        public string Descricao => "Drive (pasta pública, sem chave)";

        [GeneratedRegex("<div class=\"flip-entry\" id=\"entry-(?<id>[^\"]+)\".*?<a href=\"(?<href>[^\"]+)\".*?<div class=\"flip-entry-title\">(?<nome>[^<]*)</div>", RegexOptions.Singleline)]
        private static partial Regex RegexItem();

        public async Task<List<ItemDrive>> ListarAsync(string pastaId, CancellationToken ct) {
            string html = await Http.GetStringAsync(
                $"https://drive.google.com/embeddedfolderview?id={Uri.EscapeDataString(pastaId)}", ct);

            List<ItemDrive> itens = new List<ItemDrive>();

            foreach (Match m in RegexItem().Matches(html)) {
                string href = m.Groups["href"].Value;
                bool ehPasta = href.Contains("/drive/folders/");
                bool ehArquivo = href.Contains("/file/d/");

                if (!ehPasta && !ehArquivo) {
                    continue; // Docs, Planilhas etc.
                }

                itens.Add(new ItemDrive(
                    m.Groups["id"].Value,
                    WebUtility.HtmlDecode(m.Groups["nome"].Value).Trim(),
                    ehPasta,
                    null,
                    null,
                    null));
            }

            return itens;
        }

        public async Task BaixarAsync(ItemDrive arquivo, string destino, CancellationToken ct) {
            string url = $"https://drive.usercontent.google.com/download?id={Uri.EscapeDataString(arquivo.Id)}&export=download&confirm=t";

            using HttpResponseMessage resposta = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            resposta.EnsureSuccessStatusCode();

            if (resposta.Content.Headers.ContentType?.MediaType == "text/html"
                && resposta.Content.Headers.ContentDisposition == null) {
                throw new IOException($"O Drive não liberou o download de \"{arquivo.Nome}\" sem chave.");
            }

            await using Stream origem = await resposta.Content.ReadAsStreamAsync(ct);
            await using FileStream saida = new FileStream(destino, FileMode.Create, FileAccess.Write, FileShare.None);
            await origem.CopyToAsync(saida, ct);
        }
    }
}
