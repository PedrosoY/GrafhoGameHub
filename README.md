# GRAFHO Game Hub

Quiosque dos jogos da GraFHO para as feiras da FHO. Ao abrir, ele:

1. se atualiza sozinho (GitHub Releases deste repositório, via Velopack);
2. baixa e atualiza os jogos da pasta do Google Drive;
3. mantém os jogos que só existem na máquina (nada local é apagado).

## Instalar numa máquina da feira

1. Baixe o `GrafhoHub-win-Setup.exe` da [última versão](https://github.com/PedrosoY/GrafhoGameHub/releases/latest) e rode. Não pede administrador.
2. O hub abre em tela cheia e já baixa os jogos.
3. Para sair ou abrir as configurações: senha da feira (ESC 3x fecha um jogo travado).

Os jogos ficam em `Área de Trabalho\Jogos` (dá para mudar em Configurações).
Configurações e avaliações ficam fora da pasta do programa, então atualizar não apaga nada.

## Jogos no Drive

- Uma pasta por jogo dentro da pasta do Drive (ou dentro de uma subpasta `Jogos`).
- Também vale `.zip`, `.rar` ou `.7z` com o nome do jogo. Se existir pasta e compactado com o mesmo nome, vale o mais novo; na dúvida, a pasta.
- Dentro do jogo, opcional: `jogo.ini` (Nome, Executavel, Icone, Site, Html, Generos, CriteriosAvaliacao), `icon.png`/`cover.png` e `index.html`.
- Em Configurações há o botão **Enviar para o Drive**, que sobe um jogo da máquina (pede login Google na primeira vez).

## Segredos (nunca vão para o git)

Copie `segredos.exemplo.json` para `segredos.json` e preencha. Ele entra embutido no build ao publicar.

| Campo | Para quê |
|---|---|
| `DrivePastaId` | link ou ID da pasta do Drive |
| `DriveApiKey` | baixar com data/md5 (detecta jogo atualizado). Sem ela, só baixa o que falta |
| `OAuthClientId` / `OAuthClientSecret` | botão Enviar para o Drive |
| `SenhaMestre` | senha que sempre abre as configurações e fecha o hub |

Criar as chaves (uma vez, console.cloud.google.com com a conta dona da pasta):
1. Novo projeto → APIs e serviços → ativar **Google Drive API**.
2. Credenciais → **Chave de API** → restringir à Google Drive API → `DriveApiKey`.
3. Tela de consentimento OAuth (Externo, modo teste, adicione seu e-mail como testador) → Credenciais → **ID do cliente OAuth** tipo *App para computador* → `OAuthClientId` e `OAuthClientSecret`.

Se a pasta do Drive ficar **restrita**: crie uma conta de serviço, compartilhe a pasta com o e-mail dela e salve a chave como `conta-servico.json` ao lado do `segredos.json`.

## Publicar uma versão nova

```powershell
dotnet tool install -g vpk   # só na primeira vez
.\publicar.ps1 1.0.1
```

Sempre aumente o número. As máquinas pegam a versão nova na próxima vez que abrirem o hub.
