using System.IO;
using System.Security.Cryptography;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Drive.v3;
using Google.Apis.Services;
using Google.Apis.Util.Store;
using ArquivoDrive = Google.Apis.Drive.v3.Data.File;

namespace GrafhoGameHub.Service.Drive {
    // =====================================================
    // ENVIA UM JOGO LOCAL PARA A PASTA DO DRIVE
    //
    // Pede login Google (abre o navegador) só na primeira
    // vez; o acesso fica salvo em %LocalAppData%.
    // A conta precisa ter permissão de edição na pasta.
    // =====================================================
    public class EnviadorDrive {
        private const string TipoPasta = "application/vnd.google-apps.folder";

        public static bool Configurado {
            get {
                Segredos s = SegredosService.Carregar();
                return !string.IsNullOrWhiteSpace(s.OAuthClientId)
                       && !string.IsNullOrWhiteSpace(s.OAuthClientSecret)
                       && !string.IsNullOrWhiteSpace(s.DrivePastaId);
            }
        }

        public async Task<int> EnviarJogoAsync(
            string pastaJogoLocal,
            IProgress<StatusSincronizacao>? progresso,
            CancellationToken ct) {

            Segredos segredos = SegredosService.Carregar();

            progresso?.Report(new StatusSincronizacao("Abrindo login do Google no navegador", null));

            UserCredential credencial = await GoogleWebAuthorizationBroker.AuthorizeAsync(
                new ClientSecrets {
                    ClientId = segredos.OAuthClientId,
                    ClientSecret = segredos.OAuthClientSecret
                },
                new[] { DriveService.ScopeConstants.Drive },
                "grafho",
                ct,
                new FileDataStore(Path.Combine(SegredosService.PastaDados, "login-google"), fullPath: true));

            using DriveService drive = new DriveService(new BaseClientService.Initializer {
                HttpClientInitializer = credencial,
                ApplicationName = "GrafhoGameHub"
            });

            // Mesma regra da sincronização: se houver subpasta "Jogos", envia para ela.
            string destinoRaiz = segredos.DrivePastaId;
            ArquivoDrive? subpasta = (await ListarAsync(drive, destinoRaiz, ct))
                .FirstOrDefault(a => a.MimeType == TipoPasta && a.Name.Equals("Jogos", StringComparison.OrdinalIgnoreCase));

            if (subpasta != null) {
                destinoRaiz = subpasta.Id;
            }

            string nomeJogo = Path.GetFileName(pastaJogoLocal.TrimEnd(Path.DirectorySeparatorChar));
            string pastaJogoId = await ObterOuCriarPastaAsync(drive, destinoRaiz, nomeJogo, ct);

            string[] arquivos = Directory.GetFiles(pastaJogoLocal, "*", SearchOption.AllDirectories)
                .Where(a => !a.EndsWith(".baixando", StringComparison.OrdinalIgnoreCase))
                .Where(a => !a.Split(Path.DirectorySeparatorChar).Any(p => p.EndsWith("_DoNotShip", StringComparison.OrdinalIgnoreCase)))
                .ToArray();

            Dictionary<string, string> cachePastas = new(StringComparer.OrdinalIgnoreCase) { [""] = pastaJogoId };
            Dictionary<string, List<ArquivoDrive>> cacheConteudo = new(StringComparer.OrdinalIgnoreCase);
            int enviados = 0;

            for (int i = 0; i < arquivos.Length; i++) {
                ct.ThrowIfCancellationRequested();

                string relativo = Path.GetRelativePath(pastaJogoLocal, arquivos[i]);
                string subcaminho = Path.GetDirectoryName(relativo) ?? "";
                string nomeArquivo = Path.GetFileName(relativo);

                progresso?.Report(new StatusSincronizacao(
                    $"Enviando {nomeJogo}: {i + 1}/{arquivos.Length}",
                    (i + 1) * 100.0 / arquivos.Length));

                string pastaId = await GarantirSubpastasAsync(drive, cachePastas, subcaminho, ct);

                if (!cacheConteudo.TryGetValue(pastaId, out List<ArquivoDrive>? conteudo)) {
                    conteudo = await ListarAsync(drive, pastaId, ct);
                    cacheConteudo[pastaId] = conteudo;
                }

                ArquivoDrive? existente = conteudo.FirstOrDefault(a => a.Name == nomeArquivo && a.MimeType != TipoPasta);

                await using FileStream fluxo = File.OpenRead(arquivos[i]);

                if (existente != null) {
                    string md5Local = Convert.ToHexStringLower(MD5.HashData(fluxo));
                    fluxo.Position = 0;

                    if (md5Local == existente.Md5Checksum) {
                        continue; // igual: não envia de novo
                    }

                    var atualizar = drive.Files.Update(new ArquivoDrive(), existente.Id, fluxo, "application/octet-stream");
                    atualizar.SupportsAllDrives = true;
                    var r = await atualizar.UploadAsync(ct);
                    if (r.Exception != null) throw r.Exception;
                } else {
                    var criar = drive.Files.Create(
                        new ArquivoDrive { Name = nomeArquivo, Parents = new List<string> { pastaId } },
                        fluxo,
                        "application/octet-stream");
                    criar.SupportsAllDrives = true;
                    var r = await criar.UploadAsync(ct);
                    if (r.Exception != null) throw r.Exception;
                }

                enviados++;
            }

            progresso?.Report(new StatusSincronizacao($"{nomeJogo} enviado ({enviados} arquivo(s) novos ou alterados)", 100));
            return enviados;
        }

        private static async Task<string> GarantirSubpastasAsync(
            DriveService drive, Dictionary<string, string> cache, string subcaminho, CancellationToken ct) {

            if (cache.TryGetValue(subcaminho, out string? id)) {
                return id;
            }

            string pai = await GarantirSubpastasAsync(drive, cache, Path.GetDirectoryName(subcaminho) ?? "", ct);
            id = await ObterOuCriarPastaAsync(drive, pai, Path.GetFileName(subcaminho), ct);
            cache[subcaminho] = id;
            return id;
        }

        private static async Task<string> ObterOuCriarPastaAsync(DriveService drive, string paiId, string nome, CancellationToken ct) {
            ArquivoDrive? existente = (await ListarAsync(drive, paiId, ct))
                .FirstOrDefault(a => a.MimeType == TipoPasta && a.Name == nome);

            if (existente != null) {
                return existente.Id;
            }

            var criar = drive.Files.Create(new ArquivoDrive {
                Name = nome,
                MimeType = TipoPasta,
                Parents = new List<string> { paiId }
            });
            criar.Fields = "id";
            criar.SupportsAllDrives = true;

            return (await criar.ExecuteAsync(ct)).Id;
        }

        private static async Task<List<ArquivoDrive>> ListarAsync(DriveService drive, string paiId, CancellationToken ct) {
            List<ArquivoDrive> itens = new();
            string? pagina = null;

            do {
                var pedido = drive.Files.List();
                pedido.Q = $"'{paiId}' in parents and trashed = false";
                pedido.Fields = "nextPageToken, files(id, name, mimeType, md5Checksum)";
                pedido.PageSize = 1000;
                pedido.PageToken = pagina;
                pedido.SupportsAllDrives = true;
                pedido.IncludeItemsFromAllDrives = true;

                var resposta = await pedido.ExecuteAsync(ct);
                itens.AddRange(resposta.Files);
                pagina = resposta.NextPageToken;
            } while (pagina != null);

            return itens;
        }
    }
}
