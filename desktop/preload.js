// The only things the Juba page can ask of the computer.
const { contextBridge, ipcRenderer } = require("electron");

contextBridge.exposeInMainWorld("juba", {
  listPrinters: () => ipcRenderer.invoke("juba:list"),
  runJob: (cfg, images) => ipcRenderer.invoke("juba:run", cfg, images),
  saveFile: (name, bytes) => ipcRenderer.invoke("juba:save", name, bytes),
  info: () => ipcRenderer.invoke("juba:info"),
  diagnostics: (extra) => ipcRenderer.invoke("juba:diag", extra),
});
