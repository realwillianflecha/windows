# Talkeo — Contexto del proyecto para agentes de Claude

## ¿Qué es Talkeo?

Talkeo es una aplicación de escritorio nativa que detecta cuando el usuario selecciona texto en **cualquier programa** del sistema operativo y muestra una pequeña ventana flotante cerca del cursor con botones de acción: **Traducir, Mejorar, Definir, Pronunciar**.

La app de **macOS ya está construida** (`apps/macos/`). Estamos construyendo la versión **Windows** desde cero (`apps/windows/`).

---

## Estado actual (rama: `feat/windows-mvp`)

### Completado ✅
- **Fase 1 — Scaffold del proyecto**: estructura de carpetas, `.csproj`, `App.xaml`, `App.xaml.cs` (stub), `app.manifest`, solución `.sln` vinculada. El proyecto compila limpio con `dotnet build`.
- **Fase 2 — `Tray/TrayIcon.cs`**: ícono en la bandeja del sistema con menú de contexto ("Cerrar Talkeo"). Usa `System.Windows.Forms.NotifyIcon` vía `FrameworkReference` (sin `UseWindowsForms=true` para no romper el compilador XAML de WinUI 3).

### Pendiente
- Fase 2 — `TrayIcon.cs` (ícono en la bandeja del sistema)
- Fase 3 — `MouseHook.cs` + `NativeMethods.cs` (gancho global del mouse)
- Fase 4 — `SelectionReader.cs` (leer texto seleccionado)
- Fase 5 — `TooltipWindow.xaml` + `TooltipWindow.xaml.cs` (ventana flotante)
- Fase 6 — `App.xaml.cs` (conectar todo)
- Fase 7 — Actualizar `README.md`

---

## Estructura de archivos (`apps/windows/`)

```
apps/windows/
├── Talkeo.Windows.sln
├── README.md
└── src/
    ├── Talkeo.Windows.csproj   ← configuración del proyecto y dependencias NuGet
    ├── app.manifest            ← DPI awareness (crítico para posicionamiento correcto)
    ├── App.xaml                ← recursos globales de UI (estilos de botones)
    ├── App.xaml.cs             ← punto de entrada + orquestador (stub por ahora)
    ├── Assets/                 ← icono .ico para la bandeja
    ├── Hooks/
    │   └── MouseHook.cs        ← PENDIENTE
    ├── Selection/
    │   └── SelectionReader.cs  ← PENDIENTE
    ├── UI/
    │   ├── TooltipWindow.xaml  ← PENDIENTE
    │   └── TooltipWindow.xaml.cs ← PENDIENTE
    └── Tray/
        └── TrayIcon.cs         ← PENDIENTE
```

---

## Stack tecnológico y por qué

| Tecnología | Para qué se usa | Por qué esta y no otra |
|---|---|---|
| **C# / .NET 8** | Lenguaje principal | Estándar de Windows, moderno, bien soportado |
| **WinUI 3** | Dibujar la ventana flotante | Framework más moderno de Microsoft; soporta efecto vidrio y esquinas redondeadas |
| **Windows App SDK** | Base de WinUI 3 | Es el SDK que trae WinUI 3 y las APIs modernas de Windows |
| **FlaUI.UIA3** | Leer el texto seleccionado | Wrapper .NET sobre la UI Automation API de Windows (equivalente al AX API de macOS) |
| **H.NotifyIcon.WinUI** | Ícono en la bandeja del sistema | Librería nativa para WinUI 3; evita conflictos con WPF |
| **P/Invoke (SetWindowsHookEx)** | Detectar clics del mouse en todo el sistema | No hay otra forma de escuchar eventos globales del mouse en Windows |

---

## Flujo completo de la app

```
Usuario selecciona texto en cualquier app y suelta el mouse
        ↓
MouseHook detecta WM_LBUTTONUP (evento global del sistema)
        ↓
Espera 80ms (da tiempo a Windows de procesar la selección)
        ↓
SelectionReader intenta leer texto via UI Automation API
        ↓ (si falla — Electron/Chrome/Slack)
SelectionReader simula Ctrl+C y lee el portapapeles, luego lo restaura
        ↓
App.xaml.cs recibe el texto
        ↓
TooltipWindow aparece cerca del cursor con el texto + 4 botones
        ↓
Usuario hace clic en ×  →  ventana se oculta
```

---

## Decisiones técnicas importantes (y por qué)

### 1. El delegate del mouse hook debe ser un campo, no variable local
```csharp
// ✅ CORRECTO — el campo mantiene la referencia viva
private LowLevelMouseProc? _proc;
_proc = HookCallback;
SetWindowsHookEx(WH_MOUSE_LL, _proc, ...);

// ❌ MAL — el GC destruye el delegate y la app crashea minutos después
SetWindowsHookEx(WH_MOUSE_LL, new LowLevelMouseProc(HookCallback), ...);
```

### 2. `CallNextHookEx` siempre debe llamarse
Si no se llama, **el mouse deja de funcionar en todo el sistema** hasta cerrar la app.

### 3. `WS_EX_NOACTIVATE` en la ventana flotante
Sin esto, cuando el tooltip aparece, el editor de texto pierde el foco y la selección desaparece. Con esto, WinUI 3 sigue recibiendo clicks pero no roba el foco.

### 4. `AppWindow.Hide()` en lugar de `Window.Close()`
`Close()` destruye la ventana permanentemente. Usamos `Hide()` para ocultarla y reutilizarla.

### 5. Threading: todo en el hilo UI (STA)
- `SetWindowsHookEx` debe llamarse desde el hilo UI
- `IUIAutomation` COM requiere STA
- `System.Windows.Forms.Clipboard` requiere STA
- Se usa `DispatcherQueue.TryEnqueue` para volver al hilo UI después de `Task.Delay(80)`

### 6. `FrameworkReference` en lugar de `UseWindowsForms=true`
`UseWindowsForms=true` activa dos cosas: acceso a `System.Windows.Forms` Y los targets de compilación de WPF. Esos targets de WPF agarran el `App.xaml` de WinUI 3 y fallan con `MC6000`. La solución es usar `<FrameworkReference Include="Microsoft.WindowsDesktop.App.WindowsForms" />` directamente — da acceso a `System.Windows.Forms.NotifyIcon` sin activar los targets de WPF.

### 7. Por qué se descartó `H.NotifyIcon.WinUI`
La librería tiene inconsistencias entre la documentación y la API real instalada (versión 2.1.0). `PopupActivationMode` no era reconocible a pesar del `using H.NotifyIcon;` correcto. Se reemplazó por `System.Windows.Forms.NotifyIcon` via `FrameworkReference`, que es confiable y conocido.

---

## Equivalencias macOS → Windows

| macOS (Swift) | Windows (C#) |
|---|---|
| `CGEventTap` | `SetWindowsHookEx(WH_MOUSE_LL)` P/Invoke |
| Accessibility API (`AXUIElement`) | UI Automation (`IUIAutomationTextPattern`) via FlaUI |
| Clipboard fallback con `Cmd+C` | Clipboard fallback con `Ctrl+C` via `SendInput` |
| `NSPanel` chromeless + always-on-top | `OverlappedPresenter.SetBorderAndTitleBar(false,false)` + `WS_EX_NOACTIVATE` |
| `.ultraThinMaterial` | `DesktopAcrylicBackdrop` |
| `NSStatusItem` (menú bar) | `H.NotifyIcon.WinUI` (bandeja del sistema) |
| `NSScreen` para clamping de posición | `DisplayArea.GetFromPoint()` |

---

## Cómo compilar y ejecutar (cuando esté completo)

```powershell
# Desde la raíz del repo
cd apps/windows
dotnet build src/Talkeo.Windows.csproj
dotnet run --project src/Talkeo.Windows.csproj
```

**Requisito:** .NET 8 SDK instalado (`dotnet --version` → `8.0.x`)

---

## Archivos críticos de referencia

- **Plan detallado:** `.claude/plans/goal-build-the-first-groovy-mango.md`
- **App macOS (referencia de UX):** `apps/macos/Sources/TalkeoSelect/`
- **AppDelegate.swift** → equivalente a `App.xaml.cs`
- **MouseUpMonitor.swift** → equivalente a `MouseHook.cs`
- **SelectionReader.swift** → equivalente a `SelectionReader.cs`
- **TooltipPanel.swift** → equivalente a `TooltipWindow.xaml.cs`
- **StatusBarController.swift** → equivalente a `TrayIcon.cs`

---

## Contexto del contribuidor

**@realwillianflecha** — primera contribución al proyecto. Sin experiencia previa en desarrollo Windows nativo (WinUI 3, P/Invoke, Windows App SDK). Aprendiendo mientras implementa. Trabaja en VS Code + Claude Code.
