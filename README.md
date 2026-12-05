# TraduzPrint

> Captura de tela que lê o texto da área marcada, traduz do inglês para o
> português e escreve a tradução **no lugar do original** — mesma fonte, mesmo
> corpo, mesma cor.

![antes e depois](docs/antes-depois.png)

Nada de tirar print, abrir o tradutor, copiar e colar: aperta `PrtScr`, arrasta
a área, `Enter`. A tradução aparece dentro da imagem, como se a tela já estivesse
em português.

## Como usar

1. `PrtScr` ou um clique no ícone da bandeja abrem a captura da tela inteira. O atalho da
   área de trabalho abre as **configurações** (pasta dos prints, iniciar com o Windows, tecla de
   captura, chave da API) — a tecla de captura é escolhida lá e fica salva no `config.json`.
2. Arraste para marcar a área; solte e a barra de botões aparece.
3. `Enter` ou **Traduzir** lê, traduz e escreve por cima; o botão vira
   **Original** e alterna entre as duas versões a cada clique.

| Tecla | O que faz |
| --- | --- |
| arrastar | marca; depois de marcado, arrastar dentro move a caixa |
| Enter / Ctrl+T | traduzir (ou alternar traduzido/original) |
| Ctrl+C | copiar a imagem e fechar |
| Ctrl+Shift+C | copiar o texto (original => tradução) |
| Ctrl+S | salvar com diálogo |
| Ctrl+Shift+S | salvar direto na pasta escolhida |
| Esc / botão direito | fechar sem salvar |

**Tentar de novo** apaga a tradução e deixa marcar outra vez sobre a mesma
captura congelada — nada é capturado de novo, então dá para refinar a área sem
perder o momento.

## Bandeja

- **Capturar agora**
- **Salvar em:** troca a pasta dos prints
- **Abrir a pasta dos prints**
- **Iniciar com o Windows**: liga/desliga a entrada em `HKCU\...\Run` (sem admin)
- **Sair**

## Tradução

Três camadas, nesta ordem:

1. **Sua chave**, se você configurou uma (Google Cloud Translation v2).
2. **Google livre** — o mesmo endpoint sem chave que as extensões de tradução do
   navegador usam. É o padrão e o que dá a tradução boa e rápida.
3. **MyMemory** — reserva automática quando o Google falha.

Para usar a chave própria, cole no campo **Chave da API** da janela de configurações e clique em
**Salvar chave** (ou edite `%APPDATA%\TraduzPrint\config.json` na mão):

```json
{
  "pasta_salvar": "C:\\Users\\voce\\Pictures\\Prints",
  "chave_api": "SUA_CHAVE_AQUI"
}
```

Ou, sem editar arquivo, defina a variável de ambiente `TRADUZPRINT_CHAVE`.

Tradução já feita fica em `%APPDATA%\TraduzPrint\cache-traducao.json`: o mesmo
texto nunca é pedido duas vezes, o que deixa o **Tentar de novo** instantâneo e
reduz o risco de o serviço limitar as requisições.

Se nenhuma camada responder, o app **não estraga o print**: as linhas que não
traduziram mantêm os pixels originais e a tela avisa "não consegui traduzir agora".

## Privacidade

O OCR e a pintura acontecem no seu computador. Só o **texto da área marcada**
vai para o serviço de tradução; a imagem inteira, os arquivos e o resto da tela
nunca saem da máquina. Quem usa chave própria manda o texto só para o provedor
escolhido.

## Onde ficam as coisas

| O que | Onde |
| --- | --- |
| configuração | `%APPDATA%\TraduzPrint\config.json` (`pasta_salvar`, `chave_api`) |
| cache de tradução | `%APPDATA%\TraduzPrint\cache-traducao.json` |
| registro de eventos | `eventos.log`, ao lado do executável |
| prints | `print-AAAA-MM-DD-HHMMSS.png`; com tradução na tela, junto vai um `.txt` com `original => tradução` |

## Baixar

Pegue o `TraduzPrint-<versão>-win-x64.zip` na aba **Releases** e rode o
`TraduzPrint.exe` — é um arquivo só, não precisa instalar o .NET.

Precisa de Windows 10 versão 2004 (build 19041) ou mais novo, 64 bits.

O executável não tem assinatura digital, então na primeira vez o Windows pode
dizer **"O Windows protegeu o seu PC"**: clique em *Mais informações* e depois em
*Executar assim mesmo*.

## Compilar

Precisa do SDK do .NET 8.

```powershell
# desenvolvimento
dotnet build .\TraduzPrint.csproj -c Debug
.\bin\Debug\net8.0-windows10.0.19041.0\TraduzPrint.exe

# executável único + zip do release
.\build.ps1
```

## Testes sem teclado e sem mouse

A janela e os caminhos de leitura/tradução/pintura podem ser exercitados pela
linha de comando, sem simular teclas:

```powershell
$exe = ".\bin\Debug\net8.0-windows10.0.19041.0\TraduzPrint.exe"
& $exe --traduzir-teste=testdata/_crop_teste.png                # lê, traduz, pinta, salva -pt.png e mede os tempos
& $exe --traduzir-teste=testdata/_crop_teste.png --ocr-teste    # só o OCR, gravando .ocr.txt
& $exe --traduzir-teste=testdata/_crop_teste.png --sem-rede     # ensaia a falha de tradução
& $exe --teste-editor=testdata/_crop_teste.png                  # abre o editor, traduz e salva -editor.png + .txt
& $exe --editor-teste=testdata/_crop_teste.png                  # abre o editor parado, para olhar
& $exe --salvar-teste=_saida.png                       # testa o caminho de salvar
& $exe --bench                                         # mede quadros por segundo da janela
```

`testdata/_entrada.png` (tela inteira, 25 linhas) e `testdata/_crop_teste.png` (painel, 11 linhas)
ficam na pasta como material de comparação.

## Arquivos

| Arquivo | Papel |
| --- | --- |
| `src/Program.cs` | entrada, argumentos de teste, atalho global, bandeja, registro |
| `src/JanelaCaptura.cs` | janela única: seleção, barra, tradução, copiar/salvar |
| `src/Selecao.cs` | desenha a tela escurecida com o buraco claro e a moldura |
| `src/Barra.cs` | barra de botões (modelo visual e estados) |
| `src/Tela.cs` | captura da tela (GDI, sem System.Drawing) e escurecimento |
| `src/Ocr.cs` | Windows.Media.Ocr, com ampliação 2x antes de ler |
| `src/Bancada.cs` | modo de teste e releitura da faixa que o OCR cortou |
| `src/Pintura.cs` | apaga o original coluna por coluna e escreve a tradução |
| `src/Traducao.cs` | chave própria, Google livre e MyMemory, nesta ordem |
| `src/CacheTraducao.cs` | traduções já feitas, em disco |
| `src/Linha.cs` | uma linha lida: caixa, texto, tradução |
| `src/Atalho.cs` | atalho global de captura (RegisterHotKey), padrão `PrtScr`, trocável na janela de configurações |
| `src/Bandeja.cs`, `src/Inicio.cs`, `src/Config.cs` | ícone ao lado do relógio, autostart, configuração |
| `src/JanelaConfig.cs` | a janela de configurações que o atalho da área de trabalho abre: pasta, início com o Windows, tecla de captura, chave da API |
| `src/Tema.cs` | cores, fontes e estilos dessa janela (XAML em texto, sem arquivos `.xaml`) |

## Licença

MIT — use, copie, modifique e distribua à vontade. Veja `LICENSE`.
