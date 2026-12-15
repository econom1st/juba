# Juba

**English** · [Português](#português)

Juba lays out several photos on one sheet of paper (A4, A3 and other sizes) at their real size in
centimetres, and prints them straight to the chosen Windows printer with that printer's own paper and
quality settings. It was built for the quick-print counter of
[Lyons Store](https://www.lyonsstore.com.br/), a gift shop and print shop in Goiânia, Brazil, and is
simple enough for a trainee to use on their own. The interface is in Brazilian Portuguese.

Project page: **<https://lyonos.com.br/juba>**

![Juba main screen](docs/screenshot.jpg)

## Features

- Real-size layout in cm/mm, with ready-made photo and document formats (3×4, 10×15, ID cards and more)
- Fills the sheet to save paper; manual framing, cropping and rotation; crop marks and bleed
- Opens PDF files: each page becomes a sheet
- Several customers open at once, each in its own tab, kept for 24 hours
- Direct printing to Windows printers, with the driver's paper type and quality remembered per
  printer and paper; real size, fit to printable area or custom scale
- Calibration ruler and colour test page; colour correction per printer and paper
- "Save PDF" when no printer is at hand
- Works offline; the only connection is the update check (see [Privacy](PRIVACY.md))

## Download and install (Windows 10 or 11, 64-bit)

1. Download [`Juba-Setup.exe`](https://github.com/econom1st/juba/releases/latest/download/Juba-Setup.exe) from the [latest release](https://github.com/econom1st/juba/releases/latest).
2. Run it. Windows releases are not code-signed yet, so Windows may show "Windows protected your PC":
   click **More info**, then **Run anyway**. See the [code signing policy](CODE_SIGNING_POLICY.md).
3. The installer shows the privacy policy and the license, and installs Juba for the current Windows
   user (no administrator rights needed).

Installed copies update themselves from this repository's releases. The update check can be turned off
in *Ajustes*.

## How it is built

| Folder | What it is |
|---|---|
| `app/` | The Juba page (HTML, CSS and JavaScript in one file) |
| `desktop/` | The Electron app: window, local page server and the narrow bridge to the printer helper |
| `printer/` | `JubaPrint.exe`, a small C# (.NET Framework 4.8) helper that lists printers, opens the driver's Properties and prints sheets at real size |
| `scripts/` | Copies fonts and libraries into the app (`vendor.js`) and draws the app icon (`icon.js`) |
| `.github/workflows/` | Builds, tests and publishes everything on GitHub-hosted Windows runners |

To build it yourself on Windows: install Node.js 22 and the .NET SDK, then run

```
dotnet build printer/JubaPrint.csproj -c Release -o printer/out
npm ci
npm run dist
```

The installer is written to `dist/Juba-Setup.exe`.

## License

MIT, see [`LICENSE`](LICENSE). Third-party components are listed in
[`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md). Contributors follow the
[code of conduct](CODE_OF_CONDUCT.md).

---

## Português

A Juba monta várias fotos numa mesma folha (A4, A3 e outros tamanhos) no tamanho real em centímetros e
imprime direto na impressora do Windows escolhida, com o papel e a qualidade daquela impressora. Foi
feita para o balcão da gráfica rápida da [Lyons Store](https://www.lyonsstore.com.br/), em Goiânia, e é
simples o bastante para um estagiário usar sozinho.

Página do projeto: **<https://lyonos.com.br/juba>**

## Funções

- Montagem em tamanho real, em cm/mm, com formatos prontos de foto e documento (3×4, 10×15, RG, CNH e outros)
- Completa a folha para aproveitar o papel; enquadramento, recorte e giro manuais; marcas de corte e sangria
- Abre arquivos PDF: cada página vira uma folha
- Vários clientes abertos ao mesmo tempo, cada um numa aba, guardados por 24 horas
- Impressão direta nas impressoras do Windows, com o tipo de papel e a qualidade do driver memorizados
  por impressora e papel; tamanho real, ajuste à área imprimível ou escala personalizada
- Régua de calibração e folha de teste de cor; correção de cor por impressora e papel
- "Salvar PDF" quando não há impressora por perto
- Funciona sem internet; a única conexão é a busca por atualizações (veja a [Privacidade](PRIVACY.md#português))

## Baixar e instalar (Windows 10 ou 11, 64 bits)

1. Baixe o [`Juba-Setup.exe`](https://github.com/econom1st/juba/releases/latest/download/Juba-Setup.exe) da [versão mais recente](https://github.com/econom1st/juba/releases/latest).
2. Rode o arquivo. As versões para Windows ainda não são assinadas, então o Windows pode mostrar
   "O Windows protegeu o computador": clique em **Mais informações** e depois em **Executar assim mesmo**.
   Veja a [política de assinatura de código](CODE_SIGNING_POLICY.md).
3. O instalador mostra a política de privacidade e a licença e instala a Juba para o usuário atual do
   Windows (não precisa ser administrador).

**Trazendo os ajustes de outra instalação:** na Juba antiga, *Ajustes › Exportar configurações*; na
nova, *Ajustes › Importar configurações*.

A Juba instalada se atualiza sozinha a partir das versões publicadas aqui. A busca por atualizações
pode ser desligada em *Ajustes*.

## Licença

MIT, veja [`LICENSE`](LICENSE). Os componentes de terceiros estão em
[`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md). Quem contribui segue o
[código de conduta](CODE_OF_CONDUCT.md).
