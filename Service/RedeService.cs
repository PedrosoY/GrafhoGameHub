using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using GrafhoGameHub.Model;

namespace GrafhoGameHub.Service {
    // =====================================================
    // REDE / PROXY DA FACULDADE
    //
    // Todo HttpClient do programa (Drive, GitHub, Velopack,
    // envio de dados) usa HttpClient.DefaultProxy, então
    // configurar aqui vale para tudo.
    //  - auto:   proxy do Windows (inclusive PAC) com o
    //            login do Windows (NTLM/Kerberos);
    //  - manual: endereço/usuário/senha informados;
    //  - nenhum: conexão direta.
    // =====================================================
    public static class RedeService {
        // Proxy dos laboratórios (o mesmo do "Configurar Proxy Node.bat"), login = RA.
        public const string ProxyFaculdade = "proxylab2.uniararas.br:8080";

        // Proxy do Windows, guardado antes de qualquer troca.
        private static readonly IWebProxy ProxySistema = HttpClient.DefaultProxy;

        public static void Aplicar(ConfiguracaoHub configuracao) {
            try {
                switch (configuracao.ProxyModo) {
                    case "manual" when !string.IsNullOrWhiteSpace(configuracao.ProxyEndereco):
                        string endereco = configuracao.ProxyEndereco.Trim();
                        if (!endereco.Contains("://")) {
                            endereco = "http://" + endereco;
                        }

                        WebProxy proxy = new WebProxy(endereco) { BypassProxyOnLocal = true };

                        string senha = LerSenhaProxy(configuracao);
                        proxy.Credentials = string.IsNullOrWhiteSpace(configuracao.ProxyUsuario)
                            ? CredentialCache.DefaultNetworkCredentials
                            : new NetworkCredential(configuracao.ProxyUsuario, senha);

                        HttpClient.DefaultProxy = proxy;
                        break;

                    case "nenhum":
                        HttpClient.DefaultProxy = new WebProxy();
                        break;

                    default:
                        IWebProxy sistema = ProxySistema;
                        sistema.Credentials = CredentialCache.DefaultNetworkCredentials;
                        HttpClient.DefaultProxy = sistema;
                        break;
                }
            } catch {
                // Configuração inválida: segue com o padrão do Windows.
            }
        }

        public static string ProtegerSenha(string senha) {
            if (string.IsNullOrEmpty(senha)) {
                return string.Empty;
            }

            byte[] protegido = ProtectedData.Protect(Encoding.UTF8.GetBytes(senha), null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(protegido);
        }

        public static string LerSenhaProxy(ConfiguracaoHub configuracao) {
            try {
                if (string.IsNullOrEmpty(configuracao.ProxySenhaProtegida)) {
                    return string.Empty;
                }

                byte[] dados = ProtectedData.Unprotect(
                    Convert.FromBase64String(configuracao.ProxySenhaProtegida), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(dados);
            } catch {
                return string.Empty;
            }
        }

        // HttpClient compartilhado (com tempo limite) para chamadas curtas.
        public static HttpClient CriarCliente(TimeSpan? limite = null, bool seguirRedirecionamento = true) {
            HttpClient cliente = new HttpClient(new SocketsHttpHandler {
                AllowAutoRedirect = seguirRedirecionamento,
                AutomaticDecompression = DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                ConnectTimeout = TimeSpan.FromSeconds(15)
            }) {
                Timeout = limite ?? TimeSpan.FromSeconds(60)
            };
            cliente.DefaultRequestHeaders.UserAgent.ParseAdd("GrafhoGameHub/1.0");
            return cliente;
        }

        // "Testar conexão" das configurações: mostra o que passa no proxy.
        public static async Task<List<(string Nome, bool Ok, string Detalhe)>> TestarAsync() {
            (string Nome, string Url)[] alvos = {
                ("Google Drive", "https://www.googleapis.com/discovery/v1/apis/drive/v3/rest"),
                ("Download do Drive", "https://drive.usercontent.google.com/"),
                ("GitHub (atualizações)", AtualizacaoService.UrlAtualizacoes + "/releases.win.json"),
                ("Script de dados", SegredosService.Carregar().ScriptUrl)
            };

            using HttpClient cliente = CriarCliente(TimeSpan.FromSeconds(20));
            List<(string, bool, string)> resultado = new();

            foreach (var (nome, url) in alvos) {
                if (string.IsNullOrWhiteSpace(url)) {
                    resultado.Add((nome, false, "não configurado"));
                    continue;
                }

                try {
                    using HttpResponseMessage r = await cliente.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                    bool ok = (int)r.StatusCode < 500 && r.StatusCode != HttpStatusCode.ProxyAuthenticationRequired;
                    resultado.Add((nome, ok, r.StatusCode == HttpStatusCode.ProxyAuthenticationRequired
                        ? "o proxy pediu login (use o RA)"
                        : $"HTTP {(int)r.StatusCode}"));
                } catch (Exception ex) {
                    resultado.Add((nome, false, ex.GetBaseException().Message));
                }
            }

            return resultado;
        }
    }
}
