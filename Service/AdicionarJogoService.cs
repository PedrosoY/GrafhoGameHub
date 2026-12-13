using System.IO;
using System.IO.Compression;

namespace GrafhoGameHub.Service {
    /// <summary>
    /// Botão "Adicionar jogo": copia um jogo de fora (Downloads, pendrive...)
    /// para a pasta de jogos. Aceita .html, .exe, .zip ou uma pasta.
    /// Os que ainda não foram para o Drive ficam numa lista e vão
    /// assim que der (na hora, ou na próxima sincronização).
    /// </summary>
    public static class AdicionarJogoService {
        private static string ArquivoPendentes => Path.Combine(SegredosService.PastaDados, "jogos-para-enviar.txt");
        private static readonly object Trava = new();

        // Devolve o nome da pasta criada na pasta de jogos.
        public static string Adicionar(string origem, string pastaJogos) {
            Directory.CreateDirectory(pastaJogos);

            if (Directory.Exists(origem)) {
                string nome = NomeBonito(Path.GetFileName(origem.TrimEnd('\\', '/')));
                CopiarPasta(origem, Path.Combine(pastaJogos, nome));
                return nome;
            }

            string ext = Path.GetExtension(origem).ToLowerInvariant();

            if (ext == ".zip") {
                string nome = NomeBonito(Path.GetFileNameWithoutExtension(origem));
                string destino = Path.Combine(pastaJogos, nome);
                string temp = Path.Combine(Path.GetTempPath(), "grafho-zip-" + Guid.NewGuid().ToString("N"));
                ZipFile.ExtractToDirectory(origem, temp);
                // zip com uma pasta só dentro: usa o conteúdo dela
                string raiz = Directory.GetFiles(temp).Length == 0 && Directory.GetDirectories(temp).Length == 1 ? Directory.GetDirectories(temp)[0] : temp;
                CopiarPasta(raiz, destino);
                try { Directory.Delete(temp, true); } catch { }
                return nome;
            }

            if (ext is ".html" or ".htm") {
                string nome = NomeBonito(Path.GetFileNameWithoutExtension(origem));
                string destino = Path.Combine(pastaJogos, nome);
                Directory.CreateDirectory(destino);
                File.Copy(origem, Path.Combine(destino, Path.GetFileName(origem)), overwrite: true);
                return nome;
            }

            if (ext == ".exe") {
                string pastaExe = Path.GetDirectoryName(origem)!;
                // .exe solto em Downloads/Área de Trabalho: copia só ele, não a pasta inteira
                if (EhPastaPessoal(pastaExe)) {
                    string nome = NomeBonito(Path.GetFileNameWithoutExtension(origem));
                    string destino = Path.Combine(pastaJogos, nome);
                    Directory.CreateDirectory(destino);
                    File.Copy(origem, Path.Combine(destino, Path.GetFileName(origem)), overwrite: true);
                    return nome;
                }

                string nomePasta = NomeBonito(Path.GetFileName(pastaExe));
                CopiarPasta(pastaExe, Path.Combine(pastaJogos, nomePasta));
                return nomePasta;
            }

            throw new InvalidOperationException("Escolha um .html, .exe, .zip ou uma pasta de jogo.");
        }

        public static bool EhPastaPessoal(string pasta) {
            string p = Path.GetFullPath(pasta).TrimEnd('\\');
            string perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] pessoais = {
                perfil, Path.Combine(perfil, "Downloads"),
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            };
            return pessoais.Any(x => string.Equals(p, x.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) || Path.GetPathRoot(p)!.TrimEnd('\\') == p;
        }

        // "Santa_Gear_Christmas_Cup_v12" → "Santa Gear Christmas Cup v12"
        public static string NomeBonito(string nome) {
            string limpo = string.Join(" ", nome.Replace('_', ' ').Replace('-', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));
            foreach (char c in Path.GetInvalidFileNameChars()) limpo = limpo.Replace(c, ' ');
            return string.IsNullOrWhiteSpace(limpo) ? "Jogo novo" : limpo.Trim();
        }

        private static void CopiarPasta(string origem, string destino) {
            if (Path.GetFullPath(destino).StartsWith(Path.GetFullPath(origem).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) {
                throw new InvalidOperationException("A pasta de jogos fica dentro dessa pasta; escolha a pasta do jogo.");
            }

            foreach (string arquivo in Directory.GetFiles(origem, "*", SearchOption.AllDirectories)) {
                string alvo = Path.Combine(destino, Path.GetRelativePath(origem, arquivo));
                Directory.CreateDirectory(Path.GetDirectoryName(alvo)!);
                File.Copy(arquivo, alvo, overwrite: true);
            }
        }

        // ---- lista dos que faltam ir para o Drive ----
        public static List<string> Pendentes() {
            lock (Trava) {
                return File.Exists(ArquivoPendentes)
                    ? File.ReadAllLines(ArquivoPendentes).Where(l => !string.IsNullOrWhiteSpace(l)).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                    : new();
            }
        }

        public static void MarcarPendente(string nome) {
            lock (Trava) {
                List<string> l = Pendentes();
                if (!l.Contains(nome, StringComparer.OrdinalIgnoreCase)) File.AppendAllLines(ArquivoPendentes, new[] { nome });
            }
        }

        public static void MarcarEnviado(string nome) {
            lock (Trava) {
                File.WriteAllLines(ArquivoPendentes, Pendentes().Where(n => !n.Equals(nome, StringComparison.OrdinalIgnoreCase)));
            }
        }
    }
}
