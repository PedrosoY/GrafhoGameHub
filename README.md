# GRAFHO Game Hub

Quiosque dos jogos da GraFHO para as feiras da FHO. Ele:

1. abre na hora com os jogos que já estão na máquina;
2. em segundo plano, baixa os jogos novos do Google Drive e a versão nova do hub;
3. só instala a versão nova quando ninguém está usando (modo ocioso) ou ao sair — quem está jogando nunca espera;
4. mantém os jogos que só existem na máquina (nada local é apagado);
5. guarda avaliações e logs mesmo sem internet e manda para a pasta do Drive quando der.

## Usar numa máquina da feira (sem instalar)

1. Baixe o `GrafhoGameHub.exe` da [última versão](https://github.com/PedrosoY/GrafhoGameHub/releases/latest), coloque numa pasta sua (Área de Trabalho, pendrive...) e dê dois cliques. É um arquivo só: não instala nada e não pede senha de administrador.
2. O hub abre em tela cheia e já baixa os jogos.
3. Para sair ou abrir as configurações: senha da feira (ESC 3x fecha um jogo travado).

Os jogos ficam em `Área de Trabalho\Jogos` (dá para mudar em Configurações).
Configurações e avaliações ficam fora da pasta do programa, então atualizar não apaga nada.

## Jogos no Drive

- Uma pasta por jogo dentro da pasta do Drive (ou dentro de uma subpasta `Jogos`).
- Também vale `.zip`, `.rar` ou `.7z` com o nome do jogo. Se existir pasta e compactado com o mesmo nome, vale o mais novo; na dúvida, a pasta.
- Dentro do jogo, opcional: `jogo.ini` (Nome, Executavel, Icone, Site, Html, Generos, CriteriosAvaliacao), `icon.png`/`cover.png` e `index.html`.
- **Teste A/B de capas**: coloque 2+ imagens numa pasta `capas` dentro do jogo (ou `capa1.png`, `capa2.png`…, ou `Capas=a.png,b.png` no `jogo.ini`). A capa é sorteada ao abrir e a cada modo ocioso; o resumo mostra qual capa leva mais gente a jogar.
- Em Configurações há o botão **Enviar para o Drive**, que sobe um jogo da máquina (pede login Google na primeira vez).

## Segredos (nunca vão para o git)

Copie `segredos.exemplo.json` para `segredos.json` e preencha. Ele entra embutido no build ao publicar.

| Campo | Para quê |
|---|---|
| `DrivePastaId` | link ou ID da pasta do Drive |
| `DriveApiKey` | baixar com data/md5 (detecta jogo atualizado). Sem ela, só baixa o que falta |
| `OAuthClientId` / `OAuthClientSecret` | botão Enviar para o Drive |
| `SenhaMestre` | senha que sempre abre as configurações e fecha o hub |
| `ScriptUrl` / `ScriptToken` | envio de avaliações e logs para o Drive (veja abaixo) |

Criar as chaves (uma vez, console.cloud.google.com com a conta dona da pasta):
1. Novo projeto → APIs e serviços → ativar **Google Drive API**.
2. Credenciais → **Chave de API** → restringir à Google Drive API → `DriveApiKey`.
3. Tela de consentimento OAuth (Externo, modo teste, adicione seu e-mail como testador) → Credenciais → **ID do cliente OAuth** tipo *App para computador* → `OAuthClientId` e `OAuthClientSecret`.

Se a pasta do Drive ficar **restrita**: crie uma conta de serviço, compartilhe a pasta com o e-mail dela e salve a chave como `conta-servico.json` ao lado do `segredos.json`.

## Avaliações e logs no Drive (Apps Script)

As máquinas não têm login Google, então um script pequeno grava na pasta com a sua conta:

1. Abra [script.google.com](https://script.google.com) → **Novo projeto** e cole o conteúdo de `apps-script/Codigo.gs`.
2. No topo, troque `PASTA_RAIZ_ID` (ID da pasta do Drive) e `TOKEN` (invente um texto secreto).
3. **Implantar → Nova implantação → App da Web**: *Executar como*: você; *Quem pode acessar*: **Qualquer pessoa**. Autorize.
4. Copie a URL (termina em `/exec`) para `ScriptUrl` e o texto secreto para `ScriptToken` no `segredos.json`.
5. Opcional: em **Acionadores**, crie um diário para `gerarResumo` (planilha "Resumo para os devs" na pasta: sessões, tempo jogado, falhas, teste A/B das capas, horários de pico).

Cada máquina manda lotes com nome único (nome da máquina + GUID); lote repetido é ignorado e avaliação repetida é descartada pelo `Id`. Sem internet, tudo fica em `%LocalAppData%\GrafhoGameHub\dados` e vai depois (ao abrir, no modo ocioso ou no botão **Enviar avaliações e logs agora**).

## Configurações (senha)

- **Travas da feira**: Windows, Alt+Tab e Ctrl+Esc ficam sempre bloqueados. O **Modo admin** já vem ligado (abriu, está pronto para a feira): tira o Gerenciador de Tarefas do Ctrl+Alt+Del, mantém em tela cheia na frente, reabre se fechar e abre com o Windows — cada um com sua caixinha. Tudo é desfeito ao sair com a senha. Rodando pelo Visual Studio (com depurador) o guardião e o bloqueio do Gerenciador não ligam.
- **Rede e proxy**: automático (proxy do Windows), manual ou sem proxy. O botão **Usar proxy da faculdade (RA)** preenche `proxylab2.uniararas.br:8080`; digite RA e senha. O login fica só na máquina (protegido pelo Windows) e o hub nunca pede sozinho.
- **Abertura**: 6 aberturas animadas com som (`Abertura/aberturas.html`): Duelo (ação), Forja (épico), Galáxia (espacial), Fitas (estilo Xbox 360), Cubinho (estilo GameCube) e Pesadelo (terror). Sorteadas a cada vez que o hub abre (sem repetir a anterior) ou uma fixa; botão **Assistir** nas configs. Clique ou tecla pula.
- **Editor de aberturas** (`Abertura/editor.html`, abre direto no navegador): arraste espada, escudo, nome e câmera, marque quadros-chave, coloque sons e efeitos na linha do tempo. **Mandar para o hub** baixa o `minhas-aberturas.js`: coloque na pasta `Abertura` do hub e elas entram no sorteio. Espada e escudo também estão separados em `espada.svg` e `escudo.svg`.
- **Jogos de navegador**: pasta do jogo sem `.exe` e com um `.html` (ou `Executavel=meujogo.html` no jogo.ini) abre dentro do hub, em tela cheia, sem barra do navegador. Jogos `.exe` que abrem em janela viram tela cheia sem bordas (Unity já abre em tela cheia).
- **ESC ESC ESC** fecha qualquer jogo na hora (inclusive .html e jogos que abrem por um lançador).
- **Focar na atualização**: baixa e instala a versão nova agora, com a tela de progresso.
- O hub nunca deixa o PC dormir/hibernar enquanto está aberto. Depois de 5 min sem ninguém mexer (ajustável), vira vitrine e aproveita para atualizar tudo.

## Publicar uma versão nova

```powershell
.\publicar.ps1 1.2.0
```

Gera o `GrafhoGameHub.exe` único (o mesmo que o "Publicar" do Visual Studio com arquivo único) e cria o release no GitHub com ele e o `versao.txt`. Sempre aumente o número. As máquinas baixam o .exe novo em segundo plano (ao lado do atual, então a pasta precisa deixar gravar) e trocam no próximo modo ocioso, ao sair ou no botão "Focar na atualização".
