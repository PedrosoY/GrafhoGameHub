using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using GrafhoGameHub.Service.Dados;

namespace GrafhoGameHub.Service.Drive {
    // =====================================================
    // LISTA O DRIVE PELO SCRIPT DE DADOS (com data e md5)
    //
    // Sem chave de API, a lista pública não diz o que mudou,
    // então um jogo atualizado nunca chegaria nas máquinas.
    // O script lista a pasta inteira de uma vez com md5; os
    // arquivos continuam sendo baixados pelo link público.
    // Se o script falhar (desatualizado/sem rede), usa a lista pública.
    // =====================================================
    public class FonteScript : IFonteDrive {
        private static readonly HttpClient Http = RedeService.CriarCliente(TimeSpan.FromMinutes(5));
        private readonly FontePublicaSemChave _publica = new();
        private readonly ConcurrentDictionary<string, List<ItemDrive>> _filhos = new();
        private bool _scriptFalhou;

        public string Descricao => _scriptFalhou ? _publica.Descricao : "Drive (lista pelo script, com md5)";

        public async Task<List<ItemDrive>> ListarAsync(string pastaId, CancellationToken ct) {
            if (_filhos.TryGetValue(pastaId, out List<ItemDrive>? prontos)) {
                return prontos;
            }

            if (!_scriptFalhou) {
                try {
                    await ListarArvoreAsync(pastaId, ct);
                    return _filhos.GetValueOrDefault(pastaId) ?? new();
                } catch (Exception ex) when (ex is not OperationCanceledException) {
                    _scriptFalhou = true;
                }
            }

            return await _publica.ListarAsync(pastaId, ct);
        }

        private async Task ListarArvoreAsync(string pastaId, CancellationToken ct) {
            Segredos s = SegredosService.Carregar();
            string url = $"{s.ScriptUrl}?acao=listar&token={Uri.EscapeDataString(s.ScriptToken)}&pasta={Uri.EscapeDataString(pastaId)}";
            string texto = await Http.GetStringAsync(url, ct);
            Resposta r = JsonSerializer.Deserialize<Resposta>(texto, FilaEnvio.Json) ?? new();

            if (!r.Ok || r.Itens == null) {
                throw new IOException(r.Erro ?? "lista inválida");
            }

            Dictionary<string, List<ItemDrive>> porPai = new() { [pastaId] = new() };
            foreach (Item i in r.Itens) {
                if (i.Pasta) porPai.TryAdd(i.Id, new());
                if (!porPai.TryGetValue(i.Pai, out List<ItemDrive>? lista)) porPai[i.Pai] = lista = new();
                lista.Add(new ItemDrive(i.Id, i.Nome, i.Pasta, i.Modificado, i.Md5, i.Tamanho));
            }

            foreach (var (pai, lista) in porPai) {
                _filhos[pai] = lista;
            }
        }

        public Task BaixarAsync(ItemDrive arquivo, string destino, CancellationToken ct) => _publica.BaixarAsync(arquivo, destino, ct);

        private class Resposta {
            public bool Ok { get; set; }
            public string? Erro { get; set; }
            public List<Item>? Itens { get; set; }
        }

        private class Item {
            public string Id { get; set; } = "";
            public string Nome { get; set; } = "";
            public bool Pasta { get; set; }
            public string Pai { get; set; } = "";
            public DateTime? Modificado { get; set; }
            public string? Md5 { get; set; }
            public long? Tamanho { get; set; }
        }
    }
}
