// Juba desktop app: one window with the Juba page, and a narrow bridge to the printer helper (JubaPrint.exe).
// The page never runs commands itself: it can only list printers, run a print job, save a file and read app info.
const { app, BrowserWindow, protocol, ipcMain, dialog, clipboard, Menu, shell } = require("electron");
const path = require("path");
const fs = require("fs");
const os = require("os");
const { execFile } = require("child_process");
const { autoUpdater } = require("electron-updater");

const APP_DIR = path.join(__dirname, "..", "app");
const HELPER = app.isPackaged
  ? path.join(process.resourcesPath, "JubaPrint.exe")
  : path.join(__dirname, "..", "printer", "out", "JubaPrint.exe");
const SMOKE = process.argv.includes("--smoke");

// Each version gets the name of a stage of the lion's life (shown in Settings).
const CODENAMES = ["Filhote", "Jovem", "Juba Cheia", "Rei da Savana"];
const codename = () => CODENAMES[Math.min(parseInt(app.getVersion(), 10) || 0, CODENAMES.length - 1)];

const CSP = [
  "default-src 'self'",
  "script-src 'self' 'unsafe-inline'",
  "style-src 'self' 'unsafe-inline'",
  "img-src 'self' data: blob:",
  "font-src 'self' data:",
  "connect-src 'self' data: blob:",
  "media-src 'self' data: blob:",
  "worker-src 'self' blob:",
  "object-src 'none'",
  "base-uri 'none'",
  "form-action 'none'",
].join("; ");

const MIME = {
  ".html": "text/html; charset=utf-8",
  ".js": "text/javascript; charset=utf-8",
  ".css": "text/css; charset=utf-8",
  ".woff2": "font/woff2",
  ".png": "image/png",
  ".svg": "image/svg+xml",
  ".json": "application/json",
};

// The page is served from app://juba/ so its saved settings (localStorage) and jobs (IndexedDB) have a fixed home.
protocol.registerSchemesAsPrivileged([
  { scheme: "app", privileges: { standard: true, secure: true, supportFetchAPI: true } },
]);

let win = null;
const recent = []; // last helper runs, for "Copiar diagnóstico"

// ---------- app settings (kept outside the page, so they survive reinstalls of the page data) ----------
const settingsFile = () => path.join(app.getPath("userData"), "juba-settings.json");
function readSettings() {
  try {
    return Object.assign({ checkUpdates: true }, JSON.parse(fs.readFileSync(settingsFile(), "utf8")));
  } catch {
    return { checkUpdates: true };
  }
}
function writeSettings(patch) {
  const next = Object.assign(readSettings(), patch);
  fs.writeFileSync(settingsFile(), JSON.stringify(next, null, 1));
  return next;
}

// ---------- updates: GitHub releases of econom1st/juba, downloaded in the background, installed on close ----------
let updateState = { status: "idle" };
function sendUpdate(state) {
  updateState = Object.assign({ at: new Date().toISOString() }, state);
  if (win && !win.isDestroyed()) win.webContents.send("juba:update", updateState);
}
function checkUpdates(manual) {
  if (!app.isPackaged || SMOKE) {
    if (manual) sendUpdate({ status: "error", message: "atualização só funciona na Juba instalada" });
    return;
  }
  if (!manual && !readSettings().checkUpdates) return;
  if (manual) sendUpdate({ status: "checking" });
  autoUpdater.checkForUpdates().catch(() => {});
}
function setupUpdates() {
  autoUpdater.autoDownload = true;
  autoUpdater.autoInstallOnAppQuit = true;
  autoUpdater.allowPrerelease = false;
  autoUpdater.logger = null;
  autoUpdater.on("update-available", (i) => sendUpdate({ status: "downloading", version: i.version }));
  autoUpdater.on("update-not-available", () => sendUpdate({ status: "current", version: app.getVersion() }));
  autoUpdater.on("update-downloaded", (i) => sendUpdate({ status: "ready", version: i.version }));
  autoUpdater.on("error", (e) => sendUpdate({ status: "error", message: String((e && e.message) || e).split("\n")[0].slice(0, 200) }));
  setTimeout(() => checkUpdates(false), 20 * 1000);
  setInterval(() => checkUpdates(false), 4 * 60 * 60 * 1000);
}

if (!SMOKE && !app.requestSingleInstanceLock()) {
  app.quit();
} else {
  app.on("second-instance", () => {
    if (!win) return;
    if (win.isMinimized()) win.restore();
    win.focus();
  });
  app.whenReady().then(start);
  app.on("window-all-closed", () => app.quit());
}

function start() {
  protocol.handle("app", async (req) => {
    const url = new URL(req.url);
    let rel = decodeURIComponent(url.pathname);
    if (rel === "/" || rel === "") rel = "/index.html";
    const file = path.normalize(path.join(APP_DIR, rel));
    if (!file.startsWith(APP_DIR + path.sep)) return new Response("", { status: 403 });
    try {
      const body = await fs.promises.readFile(file);
      return new Response(body, {
        headers: {
          "content-type": MIME[path.extname(file).toLowerCase()] || "application/octet-stream",
          "content-security-policy": CSP,
        },
      });
    } catch {
      return new Response("", { status: 404 });
    }
  });

  Menu.setApplicationMenu(null);
  win = new BrowserWindow({
    width: 1400,
    height: 900,
    minWidth: 980,
    minHeight: 640,
    show: false,
    title: "Juba",
    icon: path.join(__dirname, "..", "build", "icon.png"),
    backgroundColor: "#f1f3f6",
    autoHideMenuBar: true,
    webPreferences: {
      preload: path.join(__dirname, "preload.js"),
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: true,
      spellcheck: false,
    },
  });

  // nothing leaves the app window: links open in the browser, navigation is blocked
  win.webContents.setWindowOpenHandler(({ url }) => {
    if (/^https:\/\//.test(url)) shell.openExternal(url);
    return { action: "deny" };
  });
  win.webContents.on("will-navigate", (e, url) => {
    if (url.startsWith("app://juba/")) return;
    e.preventDefault();
    if (/^https:\/\//.test(url)) shell.openExternal(url);
  });

  win.once("ready-to-show", () => {
    if (SMOKE) return win.showInactive();
    win.maximize();
    win.show();
  });
  win.loadURL("app://juba/index.html");
  if (SMOKE) smoke();
  else setupUpdates();
}

// ---------- printer helper ----------

function runHelper(args, timeout) {
  return new Promise((resolve) => {
    if (!fs.existsSync(HELPER)) {
      resolve({ code: -1, stdout: "", stderr: "ERRO o programa de impressão (JubaPrint.exe) não foi encontrado." });
      return;
    }
    execFile(HELPER, args, { windowsHide: true, timeout, encoding: "utf8", maxBuffer: 16 * 1024 * 1024 }, (err, stdout, stderr) => {
      const code = err ? (typeof err.code === "number" ? err.code : -1) : 0;
      const extra = err && err.killed ? "ERRO a impressora demorou demais para responder." : err && typeof err.code !== "number" ? "ERRO " + err.message : "";
      resolve({ code, stdout: stdout || "", stderr: [stderr || "", extra].filter(Boolean).join("\n") });
    });
  });
}

function remember(kind, cfg, r) {
  recent.push({
    at: new Date().toISOString(),
    kind,
    printer: cfg && (cfg.printerName || cfg.printer) || "",
    mode: cfg && cfg.mode || "",
    sheets: cfg && cfg.files ? cfg.files.length : 0,
    code: r.code,
    stdout: r.stdout.replace(/^DEVMODE \S+$/m, "DEVMODE (ajustes do driver, omitidos)").slice(0, 2000),
    stderr: r.stderr.slice(0, 2000),
  });
  while (recent.length > 15) recent.shift();
}

ipcMain.handle("juba:list", async () => {
  const r = await runHelper(["list"], 60000);
  remember("lista", null, r);
  return r;
});

ipcMain.handle("juba:run", async (_e, cfg, images) => {
  if (!cfg || typeof cfg !== "object") throw new Error("pedido inválido");
  if (!["print", "props", "margins"].includes(cfg.mode)) throw new Error("modo inválido");
  images = Array.isArray(images) ? images : [];
  if (images.length > 500) throw new Error("folhas demais num só pedido");

  const dir = await fs.promises.mkdtemp(path.join(os.tmpdir(), "juba-impressao-"));
  try {
    const paths = [];
    for (let i = 0; i < images.length; i++) {
      if (typeof images[i] !== "string") throw new Error("folha inválida");
      const p = path.join(dir, `folha-${i + 1}.jpg`);
      await fs.promises.writeFile(p, Buffer.from(images[i], "base64"));
      paths.push(p);
    }
    const files = (Array.isArray(cfg.files) ? cfg.files : []).map((i) => {
      if (!Number.isInteger(i) || !paths[i]) throw new Error("folha inexistente");
      return paths[i];
    });
    const job = {
      title: String(cfg.title || "Juba").slice(0, 120),
      printer: String(cfg.printer || ""),
      printerName: String(cfg.printerName || ""),
      devmode: typeof cfg.devmode === "string" ? cfg.devmode : null,
      mediaWords: Array.isArray(cfg.mediaWords) ? cfg.mediaWords.map(String) : [],
      mode: cfg.mode,
      files,
      pw: Number(cfg.pw) || 210,
      ph: Number(cfg.ph) || 297,
      scale: String(cfg.scale || "real"),
    };
    const jobFile = path.join(dir, "trabalho.json");
    await fs.promises.writeFile(jobFile, JSON.stringify(job), "utf8");
    const r = await runHelper(["run", jobFile], 15 * 60 * 1000);
    remember("trabalho", job, r);
    return r;
  } finally {
    fs.promises.rm(dir, { recursive: true, force: true }).catch(() => {});
  }
});

ipcMain.handle("juba:save", async (_e, name, bytes) => {
  const safe = path.basename(String(name || "juba")).replace(/[<>:"/\\|?*\u0000-\u001f]/g, "-");
  const ext = path.extname(safe).slice(1).toLowerCase();
  const filters = ext ? [{ name: ext.toUpperCase(), extensions: [ext] }] : [];
  const r = await dialog.showSaveDialog(win, { defaultPath: path.join(app.getPath("documents"), safe), filters });
  if (r.canceled || !r.filePath) return { canceled: true };
  await fs.promises.writeFile(r.filePath, Buffer.from(bytes));
  return { ok: true, path: r.filePath };
});

ipcMain.handle("juba:info", () => ({ version: app.getVersion(), codename: codename() }));
ipcMain.handle("juba:settings:get", () => readSettings());
ipcMain.handle("juba:settings:set", (_e, patch) => {
  const clean = {};
  if (patch && typeof patch.checkUpdates === "boolean") clean.checkUpdates = patch.checkUpdates;
  return writeSettings(clean);
});
ipcMain.handle("juba:update:check", () => checkUpdates(true));
ipcMain.handle("juba:update:state", () => updateState);
ipcMain.handle("juba:update:install", () => {
  if (updateState.status === "ready") setImmediate(() => autoUpdater.quitAndInstall(false, true));
});

ipcMain.handle("juba:diag", (_e, extra) => {
  const lines = [
    `Juba ${app.getVersion()} "${codename()}"`,
    `Windows ${os.release()} ${os.arch()} · Electron ${process.versions.electron}`,
    `Programa de impressão: ${fs.existsSync(HELPER) ? "encontrado" : "NÃO encontrado"}`,
    `Atualizações: ${readSettings().checkUpdates ? "ligadas" : "desligadas"} · último estado: ${JSON.stringify(updateState)}`,
    `Gerado em ${new Date().toLocaleString("pt-BR")}`,
    "",
    "Página:",
    String(extra || "").slice(0, 4000),
    "",
    "Últimas conversas com a impressora:",
    ...recent.map((r) =>
      [`- ${r.at} ${r.kind} ${r.mode} ${r.printer} folhas=${r.sheets} código=${r.code}`, r.stdout && `  saída: ${r.stdout.trim().replace(/\n/g, " | ")}`, r.stderr && `  erro: ${r.stderr.trim().replace(/\n/g, " | ")}`]
        .filter(Boolean)
        .join("\n")
    ),
  ];
  const text = lines.join("\n");
  clipboard.writeText(text);
  return text;
});

// ---------- automatic check used by the build: loads the page and the libraries, then quits ----------

function smoke() {
  const errors = [];
  win.webContents.on("console-message", (e) => {
    const level = e.level ?? e.params?.level;
    const msg = e.message ?? e.params?.message;
    if (level === "error" || level === 3) errors.push(msg);
  });
  win.webContents.on("did-fail-load", (_e, code, desc) => errors.push(`did-fail-load ${code} ${desc}`));
  win.webContents.once("did-finish-load", async () => {
    try {
      await new Promise((r) => setTimeout(r, 3000));
      const check = await win.webContents.executeJavaScript(`(async () => {
        const load = (src) => new Promise((ok, no) => { const s = document.createElement("script"); s.src = src; s.onload = ok; s.onerror = () => no(new Error("não carregou " + src)); document.head.append(s); });
        await load("vendor/jspdf/jspdf.umd.min.js");
        await load("vendor/pdfjs/pdf.min.js");
        await Promise.all([document.fonts.load("16px Inter"), document.fonts.load("16px 'DM Mono'")]);
        return {
          title: document.title,
          bridge: typeof window.juba === "object" && typeof window.juba.runJob === "function",
          jspdf: !!(window.jspdf && window.jspdf.jsPDF),
          pdfjs: !!window.pdfjsLib,
          inter: document.fonts.check("16px Inter"),
          mono: document.fonts.check("16px 'DM Mono'"),
          printEnabledFlag: !document.getElementById("printNote") || document.getElementById("printNote").hidden,
          version: (document.querySelector(".verTx") || {}).textContent || "",
          updates: !!document.getElementById("updBox") && !document.getElementById("updBox").hidden,
        };
      })()`);
      console.log("SMOKE " + JSON.stringify(check));
      fs.writeFileSync(path.join(process.cwd(), "smoke.json"), JSON.stringify({ check, errors }, null, 1));
      win.setSize(1400, 900);
      const img = await win.webContents.capturePage();
      fs.writeFileSync(path.join(process.cwd(), "smoke.png"), img.toPNG());
      // a second picture with the sample job on the sheet, for the README and the download page
      await win.webContents.executeJavaScript(`document.getElementById("bSample").click()`);
      await new Promise((r) => setTimeout(r, 3500));
      await win.webContents.insertCSS(".hat{display:none!important}"); // no Christmas hat in pictures used all year
      const img2 = await win.webContents.capturePage();
      fs.writeFileSync(path.join(process.cwd(), "smoke-exemplo.png"), img2.toPNG());
      const bad = !check.bridge || !check.jspdf || !check.pdfjs || !check.inter || !check.mono || !check.updates || errors.length;
      if (errors.length) console.log("SMOKE errors:\n" + errors.join("\n"));
      app.exit(bad ? 1 : 0);
    } catch (err) {
      console.log("SMOKE failed: " + (err && err.message));
      app.exit(1);
    }
  });
  setTimeout(() => {
    console.log("SMOKE timeout");
    app.exit(1);
  }, 60000);
}
