# Third-party components / Componentes de terceiros

Juba is distributed under the MIT License (see `LICENSE`). The Windows app includes the
following third-party components, each under its own terms. Fonts and libraries are copied
into the app at build time (`scripts/vendor.js`), so the app works without internet.

A Juba é distribuída sob a licença MIT (veja `LICENSE`). O app para Windows inclui os
componentes de terceiros abaixo, cada um sob os seus próprios termos. Fontes e bibliotecas são
copiadas para dentro do app na compilação (`scripts/vendor.js`), então ele funciona sem internet.

| Component | Version | Author | License | Used for |
|---|---|---|---|---|
| [Inter](https://github.com/rsms/inter) (font) | — | Rasmus Andersson | SIL Open Font License 1.1 | Interface text |
| [DM Mono](https://github.com/googlefonts/dm-mono) (font) | — | Colophon Foundry | SIL Open Font License 1.1 | Numbers and measurements |
| [jsPDF](https://github.com/parallax/jsPDF) | 2.5.1 | James Hall and contributors | MIT | "Save PDF" |
| [PDF.js](https://github.com/mozilla/pdf.js) | 3.11.174 | Mozilla Foundation | Apache License 2.0 | Opening PDF files as images |
| [Electron](https://github.com/electron/electron) | 45.7.0 | OpenJS Foundation and Electron contributors | MIT (Chromium and its components: see `LICENSES.chromium.html` in the installed app) | Desktop app window |

## Colour test image / Imagem de teste de cor

The "Sublimation Test Sheet" image (A4, 300 dpi, converted from CMYK to RGB) embedded in
`app/index.html` comes from <https://colortest.page/sublimation-printer-test-page/>.
The site offers it free of charge and does not state a license. It is used only as a
printer colour test page.

A imagem "Sublimation Test Sheet" (A4, 300 dpi, convertida de CMYK para RGB) embutida em
`app/index.html` vem de <https://colortest.page/sublimation-printer-test-page/>. O site a
oferece gratuitamente e não declara uma licença. Ela é usada apenas como folha de teste de
cor da impressora.
