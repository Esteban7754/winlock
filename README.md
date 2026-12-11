# WinLock

Colección modular de temas de pantalla de bloqueo y salvapantallas nativo ultraligero para **Windows 10/11**, inspirado en [`qylock`](https://github.com/Darkkal44/qylock) (SDDM / Quickshell).

Usa el motor **Microsoft Edge WebView2** ya integrado en Windows y se compila en un ejecutable nativo (`.exe` y `.scr`) de **~25 KB** sin Electron, sin Node.js en tiempo de ejecución y sin dependencias pesadas.

## Características

- **Nativo y eficiente en Windows**: binario `.exe` + salvapantallas real de Windows (`.scr`) + modo bandeja del sistema (`--tray`) con atajo global `Ctrl+Alt+L`.
- **3 temas incluidos de serie**:
  1. `overgrown-window` — Ventana soleada con vegetación y partículas de polvo cálido (*layout* `split-left`).
  2. `katana-mist` — Bosque crepuscular con katana y niebla suave (*layout* `editorial-right`).
  3. `night-city` — Paisaje urbano nocturno minimalista con bokeh (*layout* `centered-minimal`).
- **Botones funcionales de Windows**: Bloquear sesión (`LockWorkStation`), Suspender, Reiniciar y Apagar (con doble confirmación de seguridad en Reiniciar/Apagar).
- **Estado del sistema en tiempo real**: batería (en portátiles), red (Wi-Fi/Ethernet) y música en reproducción (Spotify, VLC, Tidal, MusicBee, etc.).
- **Modo solo visual (`V`)**: oculta todos los controles para dejar únicamente el fondo, partículas y reloj.
- **Compatible también con Lively Wallpaper / Wallpaper Engine**: abre `ui/index.html` directamente como fondo web interactivo.

## Estructura del repositorio

```text
winlock/
├── config.json                 # Configuración global (tema activo, atajo, modo visual, idioma...)
├── src/
│   └── Program.cs              # Host nativo Windows (WebView2, .scr, Tray, Hotkey, APIs Win32)
├── ui/
│   ├── index.html              # Interfaz modular
│   ├── styles.css              # 3 layouts + glassmorphism + modo solo visual
│   └── engine.js               # Reloj, partículas en Canvas, puente WebView2 y fallback navegador
├── themes/
│   ├── overgrown-window/       # theme.json + bg.jpg
│   ├── katana-mist/            # theme.json + bg.jpg
│   └── night-city/             # theme.json + bg.jpg
└── scripts/
    ├── fetch-webview2.ps1      # Descarga los 3 DLL oficiales de Microsoft.Web.WebView2
    ├── build.ps1               # Compila dist/WinLock.exe y dist/WinLock.scr
    ├── install-screensaver.ps1 # Registra WinLock como salvapantallas (y opcionalmente inicio en bandeja)
    └── uninstall.ps1           # Limpia las entradas del registro
```

## Inicio rápido

### 1. Compilar

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

Genera `dist\WinLock.exe` y `dist\WinLock.scr`.

### 2. Probarlo al instante

```powershell
.\dist\WinLock.exe
```

### 3. Modo residente en bandeja (atajo `Ctrl+Alt+L`)

```powershell
.\dist\WinLock.exe --tray
```

### 4. Instalarlo como Salvapantallas de Windows (sin permisos de administrador)

```powershell
# Salvapantallas tras 5 min (300s) + inicio automático en bandeja con Ctrl+Alt+L
powershell -ExecutionPolicy Bypass -File .\scripts\install-screensaver.ps1 -IdleSeconds 300 -EnableStartupTray
```

> Añade `-RequireWindowsLockOnResume` si quieres que Windows pida tu PIN/contraseña al salir del salvapantallas.

## Atajos de teclado dentro de WinLock

| Tecla | Acción |
| :--- | :--- |
| `1` – `9` | Cambiar de tema al instante |
| `T` | Abrir / cerrar selector de temas |
| `V` | Alternar **Modo solo visual** (sin botones ni HUD) |
| `H` | Alternar reloj `24H` / `12H` |
| `Esc` / `Enter` | Cerrar la superposición y volver al escritorio |

## Cómo crear tu propio tema

1. Crea una carpeta nueva en `themes/mi-tema/`.
2. Añade tu fondo (`bg.jpg`, `bg.png`, o incluso un vídeo en bucle `bg.mp4` / `bg.webm`).
3. Crea un `theme.json` copiando cualquiera de los existentes (puedes elegir `layout`: `"split-left"`, `"editorial-right"` o `"centered-minimal"`, y `particles.preset`: `"dust"`, `"mist"` o `"bokeh"`).
4. Si usas vídeo, pon `"type": "video"` y `"file": "bg.mp4"` en el bloque `background`.

WinLock detecta automáticamente cualquier carpeta nueva en `themes/` al arrancar.
