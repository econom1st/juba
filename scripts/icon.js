// Draws build/icon.png (512 px) from the same lion the page uses, so the app icon and the page always match.
// Run: npm run icon
const fs = require("fs");
const path = require("path");
const { Resvg } = require("@resvg/resvg-js");

const html = fs.readFileSync(path.join(__dirname, "..", "app", "index.html"), "utf8");
// source of one function in the page: from its start to the end of the line that holds `endMark`
const grab = (start, endMark) => {
  const i = html.indexOf(start);
  if (i < 0) throw new Error("not found in app/index.html: " + start);
  return html.slice(i, html.indexOf("\n", html.indexOf(endMark, i)));
};
const starSrc = grab("function star(", "return p.join");
const lionSrc = grab("function lionSVG(", "`}");
// eslint-disable-next-line no-new-func
const lionSVG = new Function(`${starSrc}\n${lionSrc}\nreturn lionSVG;`)();

const svg = lionSVG("", true, false).replace("<svg ", '<svg xmlns="http://www.w3.org/2000/svg" ');
const png = new Resvg(svg, { fitTo: { mode: "width", value: 512 } }).render().asPng();
fs.mkdirSync(path.join(__dirname, "..", "build"), { recursive: true });
fs.writeFileSync(path.join(__dirname, "..", "build", "icon.png"), png);
console.log("build/icon.png", png.length, "bytes");
