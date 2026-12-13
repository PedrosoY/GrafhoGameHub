using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using GrafhoGameHub.Service.Dados;

namespace GrafhoGameHub.Service.Drive {
    // =====================================================
    // ENVIA UM JOGO PARA O DRIVE PELO SCRIPT DE DADOS
    //
    // Sem login: o Apps Script (com a conta dona da pasta) abre
    // um envio direto do Google para cada arquivo e o hub manda
    // os bytes em pedaços. Arquivo igual (md5) não é reenviado.
    // Vai para uma pasta temporária e só troca no fim (a versão
    // anterior vai para _antigos); duas máquinas não se misturam.
    // =====================================================
    public class EnviadorScript {
        // Dados que cada máquina gera dentro da pasta do jogo: não sobem como parte do jogo.
        private const int Lote = 40; // arquivos por chamada ao script

        private static readonly string[] PastasLocais = { "avaliacoes", "sessoes", "logs", "Saves" };

        private const int Pedaco = 8 * 1024 * 1024; // múltiplo de 256 KB (regra do Google)
        private static readonly HttpClient Script = RedeService.CriarCliente(TimeSpan.FromSeconds(90));
        private static readonly HttpClient Upload = RedeService.CriarCliente(TimeSpan.FromMinutes(10), seguirRedirecionamento: false);

        public static bool Configurado => new NuvemDadosService().Configurado;

        public async Task<int> EnviarJogoAsync(string pastaJogoLocal, IProgress<StatusSincronizacao>? progresso, CancellationToken ct) {
            Segredos segredos = SegredosService.Carregar();
            string nomeJogo = Path.GetFileName(pastaJogoLocal.TrimEnd(Path.DirectorySeparatorChar));

            string[] arquivos = Directory.GetFiles(pastaJogoLocal, "*", SearchOption.AllDirectories)
                .Where(a => !a.EndsWith(".baixando", StringComparison.OrdinalIgnoreCase))
                .Where(a => !Path.GetRelativePath(pastaJogoLocal, a).Split(Path.DirectorySeparatorChar).Any(p => p.EndsWith("_DoNotShip", StringComparison.OrdinalIgnoreCase)
                                                                          || p.StartsWith("analise ", StringComparison.OrdinalIgnoreCase)
                                                                          || PastasLocais.Contains(p, StringComparer.OrdinalIgnoreCase)))
                .Where(a => !Path.GetFileName(a).Equals("erros.txt", StringComparison.OrdinalIgnoreCase))
                .ToArray();

            int enviados = 0;
            await ChamarAsync(segredos, new { token = segredos.ScriptToken, acao = "iniciarJogo", jogo = nomeJogo, maquina = MaquinaService.Identificador }, ct);

            string[] relativos = arquivos.Select(a => Path.GetRelativePath(pastaJogoLocal, a).Replace('\\', '/')).ToArray();
            bool emLote = true; // script antigo não tem "subirVarios": aí vai um por um

            for (int i = 0; i < arquivos.Length;) {
                ct.ThrowIfCancellationRequested();
                progresso?.Report(new StatusSincronizacao($"Enviando {nomeJogo} para o Drive: {i + 1}/{arquivos.Length}", i * 100.0 / arquivos.Length));

                int quantos = emLote ? Math.Min(Lote, arquivos.Length - i) : 1;
                var itens = new List<(string arquivo, string caminho, long tamanho, string md5)>();
                for (int k = i; k < i + quantos; k++) {
                    await using FileStream f = File.OpenRead(arquivos[k]);
                    itens.Add((arquivos[k], relativos[k], f.Length, Convert.ToHexStringLower(await MD5.HashDataAsync(f, ct))));
                }

                List<RespostaScript> respostas;
                if (emLote) {
                    try {
                        RespostaScript r = await ChamarAsync(segredos, new {
                            token = segredos.ScriptToken, acao = "subirVarios", jogo = nomeJogo, maquina = MaquinaService.Identificador,
                            arquivos = itens.Select(x => new { caminho = x.caminho, tamanho = x.tamanho, md5 = x.md5 }).ToArray()
                        }, ct);
                        respostas = r.Resultados ?? new();
                    } catch (ScriptDesatualizadoException) {
                        emLote = false;
                        continue;
                    }
                } else {
                    var x = itens[0];
                    respostas = new() { await ChamarAsync(segredos, new {
                        token = segredos.ScriptToken, acao = "subirArquivo", jogo = nomeJogo, maquina = MaquinaService.Identificador,
                        caminho = x.caminho, tamanho = x.tamanho, md5 = x.md5 }, ct) };
                }

                if (respostas.Count == 0) throw new IOException("O script não respondeu nada para " + itens[0].caminho);

                // o script pode parar antes do fim do lote (limite de tempo): o resto vai na próxima volta
                for (int k = 0; k < respostas.Count; k++) {
                    RespostaScript r = respostas[k];
                    if (!r.Ok) throw new IOException($"O script recusou {itens[k].caminho}: {r.Erro}");
                    if (r.Igual) continue;
                    int indice = i + k;
                    await EnviarBytesAsync(r.Url!, itens[k].arquivo, itens[k].tamanho, p => progresso?.Report(new StatusSincronizacao(
                        $"Enviando {nomeJogo} para o Drive: {indice + 1}/{arquivos.Length}", (indice + p) * 100.0 / arquivos.Length)), ct);
                    enviados++;
                }
                i += respostas.Count;
            }

            // a lista faz o script apagar sobras de um envio anterior interrompido
            await ChamarAsync(segredos, new { token = segredos.ScriptToken, acao = "concluirJogo", jogo = nomeJogo, maquina = MaquinaService.Identificador, arquivos = relativos }, ct);
            progresso?.Report(new StatusSincronizacao($"{nomeJogo} está no Drive ({enviados} arquivo(s) enviados)", 100));
            return enviados;
        }

        private static async Task<RespostaScript> ChamarAsync(Segredos segredos, object corpo, CancellationToken ct) {
            using HttpResponseMessage resposta = await Script.PostAsJsonAsync(segredos.ScriptUrl, corpo, ct);
            resposta.EnsureSuccessStatusCode();

            RespostaScript r;
            try {
                r = JsonSerializer.Deserialize<RespostaScript>(await resposta.Content.ReadAsStringAsync(ct), FilaEnvio.Json) ?? new();
            } catch (JsonException) {
                throw new IOException("A rede devolveu uma página em vez dos dados (proxy bloqueando?)");
            }

            if (!r.Ok) {
                if (r.Ocupado) throw new JogoOcupadoException(r.Erro ?? "outra máquina está enviando esse jogo");
                if (r.Erro?.Contains("ação desconhecida") == true) throw new ScriptDesatualizadoException();
                throw new IOException("O script recusou: " + r.Erro);
            }

            return r;
        }

        private static async Task EnviarBytesAsync(string url, string arquivo, long tamanho, Action<double> progresso, CancellationToken ct) {
            await using FileStream f = File.OpenRead(arquivo);
            byte[] buffer = new byte[Pedaco];
            long enviado = 0;

            do {
                int n = 0, lido;
                while (n < Pedaco && (lido = await f.ReadAsync(buffer.AsMemory(n, Pedaco - n), ct)) > 0) n += lido;

                using HttpRequestMessage pedido = new HttpRequestMessage(HttpMethod.Put, url) {
                    Content = new ByteArrayContent(buffer, 0, n)
                };
                pedido.Content.Headers.ContentRange = tamanho == 0
                    ? new ContentRangeHeaderValue(0) { }
                    : new ContentRangeHeaderValue(enviado, enviado + n - 1, tamanho);

                if (tamanho == 0) {
                    pedido.Content.Headers.Remove("Content-Range");
                    pedido.Content.Headers.TryAddWithoutValidation("Content-Range", "bytes */0");
                }

                using HttpResponseMessage resposta = await Upload.SendAsync(pedido, ct);
                enviado += n;

                if ((int)resposta.StatusCode == 308) { // pedaço recebido, manda o próximo
                    progresso(tamanho == 0 ? 1 : enviado / (double)tamanho);
                    continue;
                }

                if (resposta.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created) {
                    return;
                }

                throw new IOException($"O Drive recusou o arquivo ({(int)resposta.StatusCode}): {Path.GetFileName(arquivo)}");
            } while (enviado < tamanho);

            throw new IOException("O envio terminou sem confirmação do Drive: " + Path.GetFileName(arquivo));
        }

        private class RespostaScript {
            public bool Ok { get; set; }
            public bool Igual { get; set; }
            public bool Ocupado { get; set; }
            public string? Url { get; set; }
            public string? Erro { get; set; }
            public List<RespostaScript>? Resultados { get; set; }
        }
    }

    public class JogoOcupadoException(string mensagem) : IOException(mensagem);

    public class ScriptDesatualizadoException() : IOException("O script do Drive está desatualizado: cole o Codigo.gs novo e implante uma nova versão (veja o README).");
}
