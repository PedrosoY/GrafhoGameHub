using System.IO;
using System.Reflection;

namespace GrafhoGameHub.Service {
    /// <summary>
    /// As aberturas (HTML/JS) vão DENTRO do .exe único. Ao abrir, são
    /// copiadas para a pasta de dados para o navegador interno ler.
    /// As aberturas feitas no editor: coloque o "minhas-aberturas.js"
    /// na mesma pasta do GrafhoGameHub.exe.
    /// </summary>
    public static class AberturaArquivos {
        private const string Prefixo = "GrafhoGameHub.Abertura/";
        private const string Minhas = "minhas-aberturas.js";

        public static string Pasta => Path.Combine(SegredosService.PastaDados, "Abertura");
        public static string Pagina => Path.Combine(Pasta, "aberturas.html");

        public static void Preparar() {
            try {
                Directory.CreateDirectory(Pasta);
                Assembly assembly = typeof(AberturaArquivos).Assembly;

                foreach (string nome in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefixo))) {
                    string destino = Path.Combine(Pasta, nome[Prefixo.Length..].Replace('/', Path.DirectorySeparatorChar));

                    using Stream origem = assembly.GetManifestResourceStream(nome)!;
                    using MemoryStream memoria = new();
                    origem.CopyTo(memoria);
                    byte[] bytes = memoria.ToArray();

                    // as do editor não são apagadas pela lista vazia que vem no .exe
                    if (Path.GetFileName(destino) == Minhas && File.Exists(destino)) {
                        continue;
                    }

                    if (!File.Exists(destino) || !File.ReadAllBytes(destino).AsSpan().SequenceEqual(bytes)) {
                        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
                        File.WriteAllBytes(destino, bytes);
                    }
                }

                // minhas-aberturas.js ao lado do .exe (ou numa pasta Abertura ao lado) tem prioridade
                string pastaExe = AppContext.BaseDirectory;
                foreach (string candidato in new[] { Path.Combine(pastaExe, Minhas), Path.Combine(pastaExe, "Abertura", Minhas) }) {
                    if (File.Exists(candidato) && !string.Equals(Path.GetFullPath(candidato), Path.GetFullPath(Path.Combine(Pasta, Minhas)), StringComparison.OrdinalIgnoreCase)) {
                        File.Copy(candidato, Path.Combine(Pasta, Minhas), overwrite: true);
                        break;
                    }
                }
            } catch {
                // sem as aberturas, o hub usa a animação simples
            }
        }
    }
}
