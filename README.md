<p align="center"><img src="src/ScreenChat/Assets/logo.png" width="128" alt="Logo do Screen Chat"></p>

<h1 align="center">Screen Chat</h1>

<p align="center">Chat da Twitch, YouTube, Kick e TikTok numa janela transparente, sempre no topo, sem tirar o foco do jogo.<br>Para Windows 10 e 11 (64 bits).</p>

<p align="center">
  <a href="https://github.com/romulando/screen-chat/releases/latest/download/ScreenChat-win-Setup.exe"><img src="https://img.shields.io/badge/Baixar-Instalador_.exe-111111?style=for-the-badge" alt="Baixar o instalador"></a>
  <a href="https://github.com/romulando/screen-chat/releases/latest/download/ScreenChat-win-Portable.zip"><img src="https://img.shields.io/badge/Baixar-Port%C3%A1til_.zip-555555?style=for-the-badge" alt="Baixar a versão portátil"></a>
</p>

![Screen Chat com mensagens das três plataformas](docs/overlay.png)

| Modo transparente (`Ctrl + Alt + A`) | Configurações |
| --- | --- |
| <img src="docs/transparente.png" width="460" alt="Só as mensagens sobre a tela"> | <img src="docs/configuracoes.png" width="380" alt="Aba Canais das configurações"> |

<sub>Imagens com mensagens de exemplo.</sub>

## Instalação

- **Instalador:** rode o `ScreenChat-win-Setup.exe`. O app avisa quando houver versão nova.
- **Portátil:** extraia o `ScreenChat-win-Portable.zip` e abra o `Screen Chat.exe`.

Os arquivos não são assinados digitalmente, então o Windows SmartScreen pode avisar na primeira execução ("Mais informações" → "Executar assim mesmo"). Não precisa instalar o .NET.

## Uso

1. Abra o app e clique na engrenagem.
2. Preencha os canais (deixe em branco o que não usar) e salve.

| Atalho padrão | O que faz |
| --- | --- |
| `Ctrl + Alt + A` | Deixa o chat transparente e os cliques passam para o jogo. De novo, volta. |
| `Ctrl + Alt + F` | Modo Foco: esconde o chat e silencia o alerta. De novo, volta e reexibe as mensagens. |

O botão de minimizar manda a janela para a bandeja; clique no ícone para trazê-la de volta.

Em jogos, use o modo **janela sem borda**: a tela cheia exclusiva cobre qualquer overlay.

Os dois atalhos podem ser trocados na aba **Atalhos** das Configurações: clique no campo e aperte a combinação nova (com Ctrl ou Alt, ou uma tecla F).

## Configurações

| Aba | O que tem |
| --- | --- |
| **Geral** | Idioma (português ou inglês), som de alerta, tempo de exibição das mensagens e dos avisos, emotes do 7TV e do BetterTTV |
| **Canais** | Twitch, Kick, YouTube e TikTok (o TikTok ainda está em teste) |
| **Aparência** | Tamanho e espessura da fonte, cor e opacidade do fundo, círculo colorido no lugar do logo da plataforma |
| **Filtros** | Ignorar bots (lista editável) e ignorar usuários que você não quer ler, em qualquer plataforma |
| **Atalhos** | Modo transparente e Modo Foco |

| Geral | Aparência | Filtros |
| --- | --- | --- |
| <img src="docs/configuracoes-geral.png" width="280" alt="Aba Geral"> | <img src="docs/configuracoes-aparencia.png" width="280" alt="Aba Aparência"> | <img src="docs/configuracoes-filtros.png" width="280" alt="Aba Filtros"> |

Se você usa o Ingame Twitch Chat antigo, feche-o antes: os dois disputam os mesmos atalhos.

## Desenvolvimento

Requer o SDK do .NET 10.

```powershell
dotnet run --project src\ScreenChat
dotnet test ScreenChat.sln
```

| Pasta | Conteúdo |
| --- | --- |
| `src\ScreenChat\Chat` | Clientes e parsers da Twitch, YouTube, Kick e TikTok; filtros e emotes 7TV/BTTV |
| `src\ScreenChat\Services` | Configuração, idioma, atalhos, bandeja, som, atualização |
| `src\ScreenChat\Views` | Overlay, linha de mensagem e configurações |
| `tools\make-icon.ps1` | Recorta a logo e gera o ícone |

Configuração e log ficam em `%APPDATA%\Screen Chat`.

## Publicar uma versão

```powershell
dotnet tool install -g vpk
.\build.ps1 -Version 1.0.1
gh release create v1.0.1 (Get-ChildItem releases).FullName --title "Screen Chat 1.0.1"
```

Anexe **todo** o conteúdo de `releases\`: o app instalado usa esses arquivos para se atualizar. O endereço consultado está em `src\ScreenChat\Services\Updater.cs`.

## Observações

- YouTube e Kick não têm API pública para isso: o app usa os mesmos endereços que os sites usam. Se eles mudarem, o chat dessa plataforma pode parar até uma atualização.
- A Kick trocou a chave do chat em outubro de 2026. O app pergunta à Kick qual é a chave atual antes de conectar.

## Créditos

Reescrita em C# do [BooChat](https://github.com/0rogerinho/boo-chat-tw), de [devrogerinho.com](https://devrogerinho.com). Os logos da Twitch, YouTube, Kick e TikTok pertencem às respectivas empresas; este projeto não tem vínculo com elas.
