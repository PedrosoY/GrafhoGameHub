using System.IO;
using GrafhoGameHub.Model;

namespace GrafhoGameHub.Service {
    public class GameService {
        public string PastaJogos { get; private set; }

        private readonly ConfiguracaoService _configuracaoService;
        public GameService() {
            _configuracaoService =
                new ConfiguracaoService();


            ConfiguracaoHub configuracao =
                _configuracaoService
                    .Carregar();


            PastaJogos =
                configuracao.PastaJogos;


            Directory.CreateDirectory(
                PastaJogos
            );
        }

        public void DefinirPastaJogos(string novaPasta) {
            if (string.IsNullOrWhiteSpace(
                novaPasta)) {
                return;
            }


            Directory.CreateDirectory(
                novaPasta
            );


            PastaJogos =
                novaPasta;
        }
        // =====================================================
        // PASTA DOS JOGOS
        // =====================================================
        private string? EncontrarArquivoIniValido(
    string pastaDoJogo,
    IniService iniService) {
            // =============================================
            // CHAVES QUE O NOSSO HUB ENTENDE
            // =============================================

            HashSet<string> chavesValidas =
                new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase
                )
                {
            "Nome",
            "Executavel",
            "Icone",
            "Site",
            "Html",
            "Generos",
            "CriteriosAvaliacao",
            "Capas",
            "LinkQr",
            "TextoQr"
                };


            // =============================================
            // 1. PRIORIDADE ABSOLUTA: jogo.ini
            // =============================================

            string jogoIni =
                Path.Combine(
                    pastaDoJogo,
                    "jogo.ini"
                );


            if (File.Exists(jogoIni)) {
                Dictionary<string, string> configuracoes =
                    iniService.LerArquivoIni(
                        jogoIni
                    );


                bool ehValido =
                    configuracoes
                        .Keys
                        .Any(chave =>
                            chavesValidas.Contains(
                                chave
                            )
                        );


                if (ehValido) {
                    return jogoIni;
                }
            }


            // =============================================
            // 2. PROCURAR OUTROS .INI
            // =============================================

            string[] arquivosIni;


            try {
                arquivosIni =
                    ArquivosLeves(pastaDoJogo, "*.ini");
            } catch {
                return null;
            }


            string? melhorArquivo =
                null;


            int melhorPontuacao =
                0;


            bool melhorEstaNaRaiz =
                false;


            foreach (string arquivoIni in arquivosIni) {
                // Já testamos jogo.ini.
                if (
                    arquivoIni.Equals(
                        jogoIni,
                        StringComparison.OrdinalIgnoreCase
                    )
                ) {
                    continue;
                }


                Dictionary<string, string> configuracoes =
                    iniService.LerArquivoIni(
                        arquivoIni
                    );


                // Conta quantas propriedades
                // conhecidas pelo Hub esse INI possui.

                int pontuacao =
                    configuracoes
                        .Keys
                        .Count(chave =>
                            chavesValidas.Contains(
                                chave
                            )
                        );


                // Não tem nenhuma chave nossa?
                // Provavelmente é configuração do jogo,
                // Unity, Unreal etc.
                if (pontuacao == 0) {
                    continue;
                }


                bool estaNaRaiz =
                    Path.GetDirectoryName(
                        arquivoIni
                    )!
                    .Equals(
                        pastaDoJogo,
                        StringComparison.OrdinalIgnoreCase
                    );


                // =============================================
                // ESCOLHE O MELHOR
                //
                // Mais chaves conhecidas vence.
                //
                // Em empate, o que está na raiz vence.
                // =============================================

                bool melhor =
                    pontuacao > melhorPontuacao
                    ||
                    (
                        pontuacao == melhorPontuacao
                        &&
                        estaNaRaiz
                        &&
                        !melhorEstaNaRaiz
                    );


                if (!melhor) {
                    continue;
                }


                melhorArquivo =
                    arquivoIni;


                melhorPontuacao =
                    pontuacao;


                melhorEstaNaRaiz =
                    estaNaRaiz;
            }


            return melhorArquivo;
        }

        // =====================================================
        // CARREGAR JOGOS
        // =====================================================

        public List<Game> PegarListaJogos() {
            List<Game> listaJogos =
                new List<Game>();

            IniService iniService =
                new IniService();

            string[] pastasDosJogos =
                Directory.GetDirectories(
                    PastaJogos
                );


            foreach (string pastaDoJogo in pastasDosJogos) {
                string? caminhoIni =
                EncontrarArquivoIniValido(
                    pastaDoJogo,
                    iniService
                );


                Dictionary<string, string> configuracoes;


                if (caminhoIni != null) {
                    configuracoes =
                        iniService.LerArquivoIni(
                            caminhoIni
                        );
                } else {
                    configuracoes =
                        new Dictionary<string, string>(
                            StringComparer.OrdinalIgnoreCase
                        );
                }


                Game jogo =
                    new Game {
                        PastaGame =
                            pastaDoJogo
                    };


                // =================================================
                // NOME
                // =================================================

                if (
                    configuracoes.TryGetValue(
                        "Nome",
                        out string? nomeGame
                    )
                    &&
                    !string.IsNullOrWhiteSpace(nomeGame)
                ) {
                    jogo.NomeGame =
                        nomeGame;
                } else {
                    jogo.NomeGame =
                        Path.GetFileName(
                            pastaDoJogo
                        );
                }


                // =================================================
                // EXECUTÁVEL
                // =================================================

                string? executavelEncontrado =
                    null;


                // Primeiro tenta o jogo.ini

                if (
                    configuracoes.TryGetValue(
                        "Executavel",
                        out string? executavelGame
                    )
                    &&
                    !string.IsNullOrWhiteSpace(
                        executavelGame
                    )
                ) {
                    string caminhoExecutavel =
                        Path.Combine(
                            pastaDoJogo,
                            executavelGame
                        );

                    if (
                        File.Exists(caminhoExecutavel)
                        &&
                        !ExecutavelDeveSerIgnorado(
                            caminhoExecutavel
                        )
                    ) {
                        executavelEncontrado =
                            caminhoExecutavel;
                    }
                }


                // Depois procura na pasta principal

                if (executavelEncontrado == null) {
                    executavelEncontrado =
                        Directory
                            .GetFiles(
                                pastaDoJogo,
                                "*.exe",
                                SearchOption.TopDirectoryOnly
                            )
                            .FirstOrDefault(executavel =>
                                !ExecutavelDeveSerIgnorado(
                                    executavel
                                )
                            );
                }


                // Depois procura nas subpastas

                if (executavelEncontrado == null) {
                    executavelEncontrado =
                        ArquivosLeves(pastaDoJogo, "*.exe")
                            .FirstOrDefault(executavel =>
                                !ExecutavelDeveSerIgnorado(
                                    executavel
                                )
                            );
                }


                // Sem .exe: pode ser um jogo de navegador (.html).
                // jogo.ini "Executavel=meujogo.html" também funciona.
                if (executavelEncontrado == null) {
                    executavelEncontrado = EncontrarJogoHtml(pastaDoJogo, configuracoes);
                }

                if (executavelEncontrado != null) {
                    jogo.ExecutavelGame =
                        executavelEncontrado;
                }


                // =================================================
                // ÍCONE
                // =================================================

                string? iconeEncontrado =
                    null;


                // Primeiro tenta o informado no INI

                if (
                    configuracoes.TryGetValue(
                        "Icone",
                        out string? iconeGame
                    )
                    &&
                    !string.IsNullOrWhiteSpace(
                        iconeGame
                    )
                ) {
                    string caminhoIcone =
                        Path.Combine(
                            pastaDoJogo,
                            iconeGame
                        );

                    if (File.Exists(caminhoIcone)) {
                        iconeEncontrado =
                            caminhoIcone;
                    }
                }


                // Depois tenta nomes padrão

                if (iconeEncontrado == null) {
                    string[] nomesPadrao =
                    {
                        "icon.png",
                        "icon.jpg",
                        "icon.jpeg",
                        "icon.bmp",
                        "icon.gif",
                        "icon.webp"
                    };


                    iconeEncontrado =
                        nomesPadrao
                            .Select(nome =>
                                Path.Combine(
                                    pastaDoJogo,
                                    nome
                                )
                            )
                            .FirstOrDefault(
                                File.Exists
                            );
                }


                // Depois qualquer imagem

                if (iconeEncontrado == null) {
                    iconeEncontrado =
                        EncontrarPrimeiraImagem(
                            pastaDoJogo
                        );
                }


                // =================================================
                // CAPAS PARA TESTE A/B
                // =================================================

                jogo.CapasVariantes =
                    EncontrarCapasVariantes(
                        pastaDoJogo,
                        configuracoes
                    );

                if (jogo.CapasVariantes.Count >= 2) {
                    iconeEncontrado =
                        jogo.CapasVariantes[Random.Shared.Next(jogo.CapasVariantes.Count)];
                }

                jogo.IconeGame =
                    iconeEncontrado;

                jogo.VideosGame = VitrineVideos.Encontrar(pastaDoJogo);

                if (configuracoes.TryGetValue("LinkQr", out string? linkQr)) jogo.LinkQr = linkQr.Trim();
                if (configuracoes.TryGetValue("TextoQr", out string? textoQr)) jogo.TextoQr = textoQr.Trim();


                // =================================================
                // GÊNEROS
                // =================================================

                if (
                    configuracoes.TryGetValue(
                        "Generos",
                        out string? generosGame
                    )
                    &&
                    !string.IsNullOrWhiteSpace(
                        generosGame
                    )
                ) {
                    jogo.GenerosGame =
                        generosGame
                            .Split(',')
                            .Select(genero =>
                                genero.Trim()
                            )
                            .Where(genero =>
                                !string.IsNullOrWhiteSpace(
                                    genero
                                )
                            )
                            .ToList();
                }


                // =================================================
                // CRITÉRIOS DE AVALIAÇÃO
                // =================================================

                if (
                    configuracoes.TryGetValue(
                        "CriteriosAvaliacao",
                        out string? criteriosAvaliacao
                    )
                    &&
                    !string.IsNullOrWhiteSpace(
                        criteriosAvaliacao
                    )
                ) {
                    jogo.CriteriosAvaliacao =
                        criteriosAvaliacao
                            .Split(',')
                            .Select(criterio =>
                                criterio.Trim()
                            )
                            .Where(criterio =>
                                !string.IsNullOrWhiteSpace(
                                    criterio
                                )
                            )
                            .Select(criterio =>
                                new CriterioAvaliacao {
                                    NomeCriterio =
                                        criterio,

                                    Nota =
                                        0
                                }
                            )
                            .ToList();
                } else {
                    jogo.CriteriosAvaliacao =
                        new List<CriterioAvaliacao>
                        {
                            new CriterioAvaliacao
                            {
                                NomeCriterio =
                                    "Graficos",

                                Nota =
                                    0
                            },

                            new CriterioAvaliacao
                            {
                                NomeCriterio =
                                    "Jogabilidade",

                                Nota =
                                    0
                            },

                            new CriterioAvaliacao
                            {
                                NomeCriterio =
                                    "Diversao",

                                Nota =
                                    0
                            }
                        };
                }


                // =================================================
                // SITE ONLINE
                // =================================================

                if (
                    configuracoes.TryGetValue(
                        "Site",
                        out string? siteGame
                    )
                    &&
                    !string.IsNullOrWhiteSpace(
                        siteGame
                    )
                ) {
                    if (
                        Uri.TryCreate(
                            siteGame,
                            UriKind.Absolute,
                            out Uri? enderecoSite
                        )
                    ) {
                        bool enderecoValido =
                            enderecoSite.Scheme ==
                            Uri.UriSchemeHttp
                            ||
                            enderecoSite.Scheme ==
                            Uri.UriSchemeHttps;


                        if (enderecoValido) {
                            jogo.SiteGame =
                                enderecoSite.ToString();
                        }
                    }
                }


                // =================================================
                // HTML LOCAL
                // =================================================

                string? htmlEncontrado =
                    null;


                // Primeiro tenta o HTML informado no INI

                if (
                    configuracoes.TryGetValue(
                        "Html",
                        out string? htmlGame
                    )
                    &&
                    !string.IsNullOrWhiteSpace(
                        htmlGame
                    )
                ) {
                    string caminhoHtml =
                        Path.Combine(
                            pastaDoJogo,
                            htmlGame
                        );

                    if (File.Exists(caminhoHtml)) {
                        htmlEncontrado =
                            caminhoHtml;
                    }
                }


                // Se não encontrou, procura index.html

                if (htmlEncontrado == null) {
                    htmlEncontrado =
                        ArquivosLeves(pastaDoJogo, "index.html")
                            .FirstOrDefault();
                }


                // (se o "index.html" é o próprio jogo, não vira a página de descrição)
                if (htmlEncontrado != null &&
                    !string.Equals(htmlEncontrado, jogo.ExecutavelGame, StringComparison.OrdinalIgnoreCase)) {
                    jogo.HtmlGame =
                        htmlEncontrado;
                }


                // =================================================
                // HTML PADRÃO
                // =================================================

                // IMPORTANTE:
                //
                // Agora sempre geramos o padrão.
                //
                // Site falhou
                //     ↓
                // HTML local falhou
                //     ↓
                // ainda temos esse HTML.

                jogo.ConteudoHtmlGame =
                    GerarHtmlPadrao(
                        jogo
                    );


                listaJogos.Add(
                    jogo
                );
            }


            return listaJogos;
        }


        // =====================================================
        // IGNORAR EXECUTÁVEIS
        // =====================================================

        // Jogo de navegador: um .html na pasta principal do jogo
        // (que não seja a página de descrição informada em "Html").
        private static string? EncontrarJogoHtml(string pastaDoJogo, Dictionary<string, string> configuracoes) {
            configuracoes.TryGetValue("Html", out string? descricao);

            List<string> candidatos = Directory
                .GetFiles(pastaDoJogo, "*.htm*", SearchOption.TopDirectoryOnly)
                .Where(c => c.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || c.EndsWith(".htm", StringComparison.OrdinalIgnoreCase))
                .Where(c => string.IsNullOrWhiteSpace(descricao) ||
                            !string.Equals(Path.GetFileName(c), Path.GetFileName(descricao), StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => Path.GetFileName(c).Equals("index.html", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
                .ToList();

            return candidatos.FirstOrDefault();
        }

        private bool ExecutavelDeveSerIgnorado(
            string caminhoExecutavel) {
            string nomeExecutavel =
                Path
                    .GetFileNameWithoutExtension(
                        caminhoExecutavel
                    )
                    .ToLowerInvariant();


            string[] nomesIgnorados =
            {
                "uninstall",
                "unins000",
                "unitycrashhandler64",
                "unitycrashhandler32",
                "crashhandler",
                "crashreporter"
            };


            return nomesIgnorados.Any(nome =>
                nomeExecutavel.Contains(
                    nome
                )
            );
        }


        // =====================================================
        // BUSCA LEVE DE ARQUIVOS
        //
        // Jogos Unity têm milhares de arquivos em *_Data.
        // Procurar em tudo a cada atualização pesava em HD
        // lento; aqui olhamos só até 2 níveis e pulamos as
        // pastas internas do motor.
        // =====================================================

        private static readonly string[] PastasPesadas = {
            "_Data", "MonoBleedingEdge", "_BurstDebugInformation_DoNotShip", "Engine", "node_modules", ".git"
        };

        private static string[] ArquivosLeves(string pasta, string padrao, int profundidade = 2) {
            List<string> encontrados = new List<string>();

            try {
                encontrados.AddRange(Directory.GetFiles(pasta, padrao, SearchOption.TopDirectoryOnly));

                if (profundidade > 0) {
                    foreach (string sub in Directory.GetDirectories(pasta)) {
                        string nome = Path.GetFileName(sub);

                        if (PastasPesadas.Any(p => nome.EndsWith(p, StringComparison.OrdinalIgnoreCase))) {
                            continue;
                        }

                        encontrados.AddRange(ArquivosLeves(sub, padrao, profundidade - 1));
                    }
                }
            } catch {
                // pasta sem permissão: ignora
            }

            return encontrados.ToArray();
        }

        private static readonly string[] ExtensoesImagem = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp" };

        private static bool EhImagem(string arquivo) =>
            ExtensoesImagem.Contains(Path.GetExtension(arquivo), StringComparer.OrdinalIgnoreCase);

        // Várias capas = teste A/B. Vale (nesta ordem):
        //   1. pasta "capas" com as imagens;
        //   2. Capas=a.png,b.png no jogo.ini;
        //   3. arquivos capa*.png / cover*.png na pasta do jogo.
        private static List<string> EncontrarCapasVariantes(string pastaDoJogo, Dictionary<string, string> configuracoes) {
            string pastaCapas = Path.Combine(pastaDoJogo, "capas");

            if (Directory.Exists(pastaCapas)) {
                List<string> daPasta = Directory.GetFiles(pastaCapas).Where(EhImagem).OrderBy(f => f).ToList();
                if (daPasta.Count > 0) {
                    return daPasta;
                }
            }

            if (configuracoes.TryGetValue("Capas", out string? lista) && !string.IsNullOrWhiteSpace(lista)) {
                List<string> doIni = lista.Split(',')
                    .Select(c => Path.Combine(pastaDoJogo, c.Trim()))
                    .Where(File.Exists)
                    .ToList();
                if (doIni.Count > 0) {
                    return doIni;
                }
            }

            return Directory.GetFiles(pastaDoJogo)
                .Where(EhImagem)
                .Where(f => {
                    string nome = Path.GetFileName(f).ToLowerInvariant();
                    return nome.StartsWith("capa") || nome.StartsWith("cover");
                })
                .OrderBy(f => f)
                .ToList();
        }

        // =====================================================
        // PROCURAR IMAGEM
        // =====================================================

        private string? EncontrarPrimeiraImagem(
            string pastaDoJogo) {
            string[] extensoesPermitidas =
            {
                ".png",
                ".jpg",
                ".jpeg",
                ".bmp",
                ".gif",
                ".webp"
            };


            return ArquivosLeves(pastaDoJogo, "*.*")
                .FirstOrDefault(arquivo =>
                    extensoesPermitidas.Contains(
                        Path.GetExtension(
                            arquivo
                        ),
                        StringComparer.OrdinalIgnoreCase
                    )
                );
        }


        // =====================================================
        // HTML PADRÃO
        // =====================================================

        private string GerarHtmlPadrao(
            Game jogo) {
            string generos =
                jogo.GenerosGame.Count > 0
                    ? string.Join(
                        "  /  ",
                        jogo.GenerosGame
                    )
                    : "Sem gênero informado";


            string imagem =
                string.Empty;


            if (
                !string.IsNullOrWhiteSpace(
                    jogo.IconeGame
                )
                &&
                File.Exists(
                    jogo.IconeGame
                )
            ) {
                imagem =
                    new Uri(
                        jogo.IconeGame
                    )
                    .AbsoluteUri;
            }


            string imagemHtml = string.IsNullOrWhiteSpace(imagem)
                ? $"<div class=\"capa vazia\">{System.Net.WebUtility.HtmlEncode(jogo.NomeGame[..Math.Min(2, jogo.NomeGame.Length)])}</div>"
                : $"<img class=\"capa\" src=\"{imagem}\">";

            string nome = System.Net.WebUtility.HtmlEncode(jogo.NomeGame);
            string generosHtml = System.Net.WebUtility.HtmlEncode(generos);

            return $$"""
            <!DOCTYPE html>
            <html lang="pt-BR">
            <head>
            <meta charset="UTF-8">
            <style>
                * { box-sizing: border-box; }
                html, body { height: 100%; margin: 0; }
                body {
                    background: #0D151B;
                    color: #E4F6FC;
                    font-family: Bahnschrift, "Segoe UI", sans-serif;
                    display: grid;
                    place-items: center;
                    overflow: hidden;
                }
                .bloco {
                    display: grid;
                    grid-template-columns: auto 1fr;
                    gap: 48px;
                    align-items: center;
                    width: min(86%, 980px);
                    animation: entra .45s cubic-bezier(.2,.9,.3,1.25) both;
                }
                .capa {
                    width: 260px; height: 260px;
                    object-fit: cover;
                    border-radius: 4px;
                    box-shadow: 10px 10px 0 #16C6F2;
                }
                .capa.vazia {
                    display: grid; place-items: center;
                    background: #13212A;
                    font: 600 120px/1 "Bahnschrift SemiBold Condensed", Bahnschrift, sans-serif;
                    color: #486371;
                }
                .rotulo {
                    font-size: 13px; letter-spacing: .18em; text-transform: uppercase;
                    color: #86A6B3;
                }
                h1 {
                    margin: 10px 0 14px;
                    font: 600 clamp(48px, 7vw, 92px)/0.95 "Bahnschrift SemiBold Condensed", Bahnschrift, sans-serif;
                }
                .traco { width: 64px; height: 5px; background: #16C6F2; margin: 22px 0; }
                p { color: #86A6B3; font-size: 17px; line-height: 1.6; max-width: 460px; margin: 0; }
                @keyframes entra {
                    from { opacity: 0; transform: translateY(18px) scale(.98); }
                    to   { opacity: 1; transform: none; }
                }
            </style>
            </head>
            <body>
                <div class="bloco">
                    {{imagemHtml}}
                    <div>
                        <div class="rotulo">{{generosHtml}}</div>
                        <h1>{{nome}}</h1>
                        <div class="traco"></div>
                        <p>Este jogo ainda não tem uma página própria. Aperte JOGAR para começar.</p>
                    </div>
                </div>
            </body>
            </html>
            """;
        }
    }
}