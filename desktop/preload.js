// The only things the Juba page can ask of the computer.
const { contextBridge, ipcRenderer } = require("electron");

contextBridge.exposeInMainWorld("juba", {
  listPrinters: () => ipcRenderer.invoke("juba:list"),
  runJob: (cfg, images) => ipcRenderer.invoke("juba:run", cfg, images),
  saveFile: (name, bytes) => ipcRenderer.invoke("juba:save", name, bytes),
  info: () => ipcRenderer.invoke("juba:info"),
  diagnostics: (extra) => ipcRenderer.invoke("juba:diag", extra),
  getSettings: () => ipcRenderer.invoke("juba:settings:get"),
  setSettings: (patch) => ipcRenderer.invoke("juba:settings:set", patch),
  checkUpdates: () => ipcRenderer.invoke("juba:update:check"),
  updateState: () => ipcRenderer.invoke("juba:update:state"),
  installUpdate: () => ipcRenderer.invoke("juba:update:install"),
  onUpdate: (cb) => {
    ipcRenderer.on("juba:update", (_e, state) => cb(state));
  },
});
