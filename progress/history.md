# Bitácora histórica (append-only)

Cada vez que se cierra una sesión, su resumen se añade aquí. No edites entradas anteriores. Solo añades al final.

---

## 2026-09-08 — Feature 16 telemetría + fixes QuickRename + reorden de partes

**Agente:** humano + opencode (mimo-v2.5-free)

### Cambios realizados
1. **Telemetría (Feature 16)** — `Features/Telemetry/InstallTracker.cs` (ID anónimo + `install.json` local con `launchCount`/`lastLaunchAt`), `TelemetryService.cs` (fire-and-forget), `FirebaseRestApi.ReportInstallLaunchAsync` (upsert a Firestore `installs/{installId}` con API key), `FirebaseConfig.InstallsCollection`, hook en `App.OnLaunched`. Requiere reglas de Firestore `allow create, update: if request.auth == null` en la colección `installs`.
2. **QuickRename — reporte de fallos por archivo** — `QuickRenamer` devuelve `QuickRenameResult[]` con `Item`/`NewPath`; la página muestra los errores en `ResultErrorsList`; badges verde `✓`/ámbar `✕`; fix case-only (`Ordinal`); validación pre-vuelo de conflictos (`ValidateBatch`); actualización en el lugar de los ítems (la lista muestra los nombres nuevos).
3. **QuickRename — reorden de partes** — `NamePartReorderer` (bloques `BlockIndex`/`WordCount`, `Merge`/`Split`, `BuildSizes`, `ReorderName`); chips arrastrables horizontales; unir con doble clic (fuente → destino) y separar con clic derecho (solo separador espacio); botón deshacer; vista previa de los primeros 10 archivos; botón `UndoReorderButton`.
4. **Fix deshacer del movimiento** — el undo del reorden ahora se dispara con `CollectionChanged` + `Action == Move` (el `ListView` reordena la colección) usando `_lastStableChips`, en vez de depender de `DragItemsStarting/Completed` (bloqueados por el `DropTargetControl` con `AllowDrop`). Se eliminó `NamePartOrderComparer`.
5. **Fix cache de la guía** — `QuickRenameItem.LoadedName` (nombre al cargar, inmune a renames) + checkbox de **canción guía** por fila (selección única). La guía usa `LoadedName`, así que al reabrir "Reordenar" no arrastra posiciones previas.
6. **`DropTargetControl`** — `OnDragOver` ya no fuerza `AcceptedOperation = None` para drags sin `StorageItems` (deja pasar drags internos de controles hijos, p. ej. el reorder de ListView).

### Release v0.3.0
- Publicado en GitHub Releases (dot de notificaciones, sync versiones, controles de arrastre, telemetría, reorden de partes).

---

## 2026-09-08 — Versión 0.3.0: dot de notificaciones + sync versiones + controles arrastre

**Agente:** humano + opencode (mimo-v2.5-free)

### Cambios realizados
1. **`MainWindow.xaml`** — `InfoBadge` con `Severity="Attention"` en el ítem "Cuenta" del NavigationView (dot de notificaciones).
2. **`MainWindow.xaml.cs`** — `Current` estática, `CheckForUpdatesOnStartup()` en background al iniciar, `ShowUpdateDot()` / `HideUpdateDot()` públicos.
3. **`AccountPage.xaml.cs`** — `ApplyUpdateResult()` oculta el dot cuando no hay actualización; `DownloadUpdateButton_Click()` oculta el dot al iniciar descarga.
4. **`Remove_Top.csproj`** — `<Version>0.2.0</Version>` → `<Version>0.3.0</Version>` (sync con GitHub).
5. **`Assets/release_notes.txt`** — actualizado a v0.3.0 con todas las features nuevas.
6. **Duplicados** — `DuplicateRemovalPage.xaml/.cs` y `DuplicateScanner.cs` revertidos a la versión original (BrowseButton + FolderPicker, sin DropTargetControl/FileSourceControl).
7. **Controles compartidos** — `DropTargetControl` y `FileSourceControl` creados y usados por las otras features (BatchRename, QuickRename, Normalization, VocalRemoval, Tags) pero no por Duplicados.

### Investigación realizada
- **Actualizaciones**: GitHub API `/releases/latest` devuelve v0.1.3 (publicado después de v0.2.0) a pesar de que v0.2.0 tiene tag mayor. Solución: bump a v0.3.0.
- **Dot de notificaciones**: Investigado el mechanism existente (UpdateStatusBadge en AccountPage, 100% client-side, sin Firestore). Implementado dot en NavigationView con InfoBadge nativo de WinUI 3.

### Release v0.3.0
- Publicado en GitHub Releases con dot de notificaciones, sync de versiones y controles de arrastre.

---

## 2026-09-01 — Windows App SDK Runtime empaquetado (self-contained)

**Agente:** humano + opencode (mimo-v2.5-free)

### Cambios realizados
1. **`Remove_Top.csproj`** — agregado `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>` para empaquetar el Windows App SDK Runtime con la app.
2. **`publish.ps1`** — agregados `-p:WindowsAppSDKSelfContained=true` y `-p:WindowsPackageType=None` al comando `dotnet publish`.
3. **Build** — `dotnet publish` self-contained con SDK Runtime incluido (362 MB en directorio publish).
4. **vpk pack** — generado instalador `OneDjApp-win-Setup.exe` (154 MB) con todo empaquetado.
5. **Limpieza** — eliminados ejecutables anteriores (`bin/Debug`, `bin/Release`, `bin/x64/Debug`, `OneDjApp-0.1.2-full.nupkg`).
6. **`AGENTS.md`** — actualizado: stack self-contained, notas de compilación, flujo de publicación, troubleshooting.

### Problema resuelto
Al instalar la app en otra PC aparecía el error "Required components of the Windows App Runtime are missing (MSIX package version >= 2.2.0.0)". Con `WindowsAppSDKSelfContained=true` el Runtime se incluye en el paquete y el usuario final NO necesita instalarlo aparte.

---

## 2026-08-21 — Versión 0.1.3: versión visible + copyright + novedades

**Agente:** humano + opencode (mimo-v2.5-free)

### Cambios realizados
1. **`AccountPage.xaml`** — copyright "© GH Dev Company" con icono Info debajo del branding.
2. **`AccountPage.xaml`** — botón [i] al lado de "Actualizaciones" que muestra/oculta la sección de novedades.
3. **`AccountPage.xaml.cs`** — versión instalada visible siempre al cargar la página (sin pulsar "Buscar actualizaciones").
4. **`Assets/release_notes.txt`** (nuevo) — archivo de texto editable antes de cada build con las novedades de la versión.
5. **`Remove_Top.csproj`** — `release_notes.txt` como Content con CopyToOutputDirectory; versión 0.1.3.
6. **`publish.ps1`** — fix ruta del csproj (`Remove_Top.csproj` en vez de `OneDjApp.csproj`) + flags vpk v1.2.0 (`--packId/--packVersion/--packDir/--outputDir`).
7. **`Assets/release_notes.txt`** — release notes de v0.1.3.

### Release v0.1.3
- Publicado en GitHub Releases con 6 assets (Setup, portable, nupkg full + delta).
- Delta de v0.1.2 → v0.1.3 generado automáticamente por Velopack.

---

## 2026-08-21 — Velopack 1.2.0 + fix de actualizaciones

**Agente:** humano + opencode (mimo-v2.5-free)

### Cambios realizados
1. **Velopack NuGet** — actualizado de `0.0.1298` a `1.2.0` (igual que CLI vpk).
2. **`UpdateChecker.cs`** — usa `GithubSource` explícito en vez del constructor string (fix de detección de updates).
3. **`UpdateChecker.cs`** — errores se loguean en `crash.log` en vez de tragarse silenciosamente.
4. **`App.xaml.cs`** — `VelopackApp.Build().Run()` con try-catch para unpackaged/debug.
5. **Versión** — 0.1.2 (corrección de bugs leves).

### Release v0.1.2
- Publicado en GitHub Releases con 5 assets.

---

## 2026-08-20 — Renombrado a "One Dj App" + iconos + publish script

**Agente:** humano + opencode (mimo-v2.5-free)

### Cambios realizados
1. Renombrado completo "Top Dj App" → "One Dj App" (AppLimits, MainWindow, AccountPage, AGENTS.md).
2. Iconos reales copiados de `iconos/` a `Assets/` (AppIcon.ico, SplashScreen, StoreLogo, etc.).
3. `Win32Helper.cs` — P/Invoke para icono de barra de título WinUI 3 unpackaged.
4. `AssemblyName` = `OneDjApp` (salida: `OneDjApp.exe`).
5. `DuplicateRemoval` — botón "Cancelar" reemplazado por "Limpiar" con icono Broom.
6. `AccountPage` — logo en círculo blanco con StoreLogo.png.
7. `publish.ps1` — script automatizado de publicación Velopack.

---

## 2026-08-20 — Velopack: auto-update + versionado + branches

**Agente:** humano + opencode (mimo-v2.5-free)

### Cambios realizados
1. **Velopack** integrado para auto-updates desde GitHub Releases.
2. **`UpdateChecker.cs`** — `UpdateManager(GitHubRepoUrl)` con Check/Download/Apply.
3. **`AccountPage`** — botón Descargar con ProgressRing de progreso.
4. **`Remove_Top.csproj`** — `<Version>0.1.0</Version>`.
5. **Branches** — workflow `feature branches → staging → main (producción)`.

---

## 2026-08-19 — Firebase auth + Firestore + verificación de correo

**Agente:** humano + opencode (deepseek-v4-flash-free)

### Cambios realizados
1. **Firebase Email/Password auth** — `AuthService.cs` con login/registro/logout y `PasswordVault`.
2. **Gate de verificación** — login sin verificar NO abre sesión; polling cada 5 s para auto-login.
3. **Auto-creación** — login de cuenta inexistente la crea y envía verificación.
4. **Firestore** — `FirebaseRestApi.cs` para guardar sugerencias vía REST.
5. **AccountPage** — formulario login/registro con icono ojo, paneles de verificación, sección Sugerencias.
6. **Fix** — mapeo de `INVALID_LOGIN_CREDENTIALS` a "Correo o contraseña incorrectos".

---

## 2026-08-19 — Features 22, 24, 25: icono encabezado + preview imágenes + archivos examinados

**Agente:** humano + opencode (deepseek-v4-flash-free)

### Cambios realizados
1. **Feature 22** — icono de badge coherente con icono del menú en cada página.
2. **Feature 24** — previsualizador de imágenes en Duplicados (`Features/ImagePreview/`).
3. **Feature 25** — contador de archivos examinados en el encabezado de Resultados de Duplicados.
4. **Feature 11** — botón Cancelar durante análisis de Normalización.

---

## 2026-08-13 — Fundamentos: features base + estructura progress

**Agente:** humano + opencode (mimo-v2.5-free)

### Cambios realizados
1. **BatchRename** — simplificación de card de IA, cliente HTTP unificado.
2. **QuickRename** — eliminación total de IA, fix validación `.mp3`, tope 200.
3. **Normalization** — corrección ortográfica automática (`SpanishNameCorrector`), limpieza de nombres, botón Cancelar.
4. **DuplicateRemoval** — `SubsetNameDetector` (nombre contenido), fix extensiones múltiples, botones centrados.
5. **Helpers** — `AppLimits.cs` (límites centralizados), `PremiumLinks.cs`.
6. **`progress/`** — estructura de agentes con `history.md` y `feature_list.json`.

---

## 2026-09-09 — Versión 0.3.2: menú de caso + marca en Origen (QuickRename)

**Agente:** humano + opencode (muse-spark)

### Cambios realizados
1. **Menú de caso** — `CaseButton` (DropDownButton compacto icon-only `TextChangeCase`, opciones 12px): `MAYÚSCULAS` / `minúsculas` / `Capitalizar Palabras` (cultura `es`), solo base sin tocar extensión, pre-llenado en vivo reversible con "Restaurar originales".
2. **Marca al Origen** — `www.top-remix.com` sale del header de la lista y pasa centrada a la línea "Origen" (`FileSourceControl.ShowBrandSite`, opt-in solo en QuickRename; grid `Auto,*,Auto`).
3. **Icono Reordenar** — `ArrowBidirectionalUpDown` → `ArrowSwap`.
4. **P1 robustez** — aviso "(mostrando los primeros 200 de N)" al truncar; `EnsureWritable` antes de `File.Move`; `IOException` distingue "ya existe" vs "en uso".
5. **Docs** — `AGENTS.md`: orden standing "empuja al repositorio" + fila QuickRename actualizada + `ShowBrandSite` en controles.

### Release v0.3.2
- Instalador `releases\OneDjApp-win-Setup.exe` regenerado con `publish.ps1 -SkipUpload`; push a `main`, Release publicado por CI.

---

## 2026-09-09 — Versión 0.3.3: tarjeta de Soporte en Cuenta (QR + WhatsApp)

**Agente:** humano + opencode (muse-spark)

### Cambios realizados
1. **Tarjeta Soporte** (`AccountPage.xaml/.cs`) — al final de Cuenta: QR (`Assets/SupportQr.jpeg`, registrado como Content) + título "Soporte" + botón sólido teal "Abrir chat de WhatsApp" (`wa.me/593982311600`, centrado y compacto 96px).
2. **Estilo glass neutro** — base de la app (`LayerFillColorDefaultBrush`), sombra `ThemeShadow` como recurso (`SupportCardShadow` + `Translation`), velo superior + línea de luz + acento teal lateral; sin verdes (se descartó el degradado inicial).
3. **Placeholder QR** — `SupportQrImage_Failed` muestra icono `QrCode` + "QR próximamente" si falta la imagen.
4. **Fixes de compilación** — `Shadow="{ThemeShadow}"` → recurso + `StaticResource` (error 0x09e1); `>>` duplicado en el `Border` (error "Child no admite String"). Build x64 0 errores.
5. **Docs** — `AGENTS.md` (fila Cuenta + sección Soporte), `feature_list.json` (feature 33 `account_support_card`), `release_notes.txt` v0.3.3.

### Release v0.3.3
- Instalador `releases\OneDjApp-win-Setup.exe` regenerado con `publish.ps1 -SkipUpload`; push a `main`, Release publicado por CI.

---

## 2026-09-11 — Versión 0.3.4: QuickRename 1000+recursivo, patrones 30, arrastre Win10, BatchRename más rápido

**Agente:** humano + opencode (muse-spark)

### Cambios realizados
1. **Edición Rápida: tope 1000 + recursivo** — `AppLimits.QuickRenameMaxFilesToScan` 200 → 1000 (única fuente); `QuickRenamePage.xaml` `ScanRecursive="False" → "True"` (antes no traía subcarpetas); comentario actualizado en el code-behind. Textos y contadores se actualizan solos desde la constante.
2. **Renombrado masivo: 30 patrones** — `AppLimits.BatchRenameMaxPatterns` 20 → 30; carga, validación, contador `n/30` y sugerencias IA ya consumían la constante. Sin migración (`patterns.json` con ≤20 sigue válido).
3. **Arrastre robusto en Win10** — `DropTargetControl`: raíz con `Background="Transparent"` (requisito de la doc de drag-and-drop); `OnDrop` captura fallos de `GetStorageItemsAsync` (bug Win10 aunque el overlay se muestre) y rutas vacías (virtuales/ZIP): registra en `crash.log` (`App.Log`) y notifica el nuevo evento `DropFailed`; las 5 páginas lo conectan y muestran el motivo con `SetStatus`. Ruta de éxito intacta.
4. **BatchRename más rápido (opción A)** — `FileRenamer.ProcessFilesAsync` por lotes de 10 (`ChunkSize`, un `Task.Run` por lote: 700 archivos = 70 saltos en vez de 1400); `Regex` de espacios precompilado; página sin `ScrollIntoView` por fila (uno solo al final), contadores O(1), nombre cada 10 + siempre en el último. Con <10 archivos todo se pinta en una pasada.
5. **Docs** — `AGENTS.md` (filas QuickRename/BatchRename + DropTargetControl + rendimiento), `feature_list.json` (features 2 y 3), `release_notes.txt` v0.3.4.

### Release v0.3.4
- Instalador `releases\OneDjApp-win-Setup.exe` regenerado con `publish.ps1 -SkipUpload`; push a `main`, Release publicado por CI.

---

## 2026-09-11 — Versión 0.3.5: Normalización pro (LUFS + true-peak), arrastre nativo, preview y popup de update

**Agente:** humano + opencode (muse-spark)

### Cambios realizados
1. **Normalización: arrastre nativo con análisis (feature 34)** — se revirtió el intento con `DropTargetControl`/`FileSourceControl` (colgaba en "Analizando" porque analizan al cargar). Arrastre propio: `Grid` raíz con `AllowDrop` + overlay local ("Suelta para cargar", insignia `FolderOpen` #5B9BD5, timer anti-parpadeo 250 ms). Una sola carpeta = camino manual idéntico (`LoadFolderAsync`); canciones sueltas se **acumulan hasta 50** (`NormalizationFreeLimitDisplay`) sin repetir, con análisis incremental. Timeout **20 s** por archivo + cancelación por bloque; Limpiar/Cancelar detienen lo en curso. Salida en **`OneDj_Normalized`**; aviso "Versión gratuita: arrastra y analiza hasta 50 archivos".
2. **Normalización: previsualizador + quitar con "x" (feature 35)** — botón play y botón `Dismiss` por fila en `AnalysisListView`; tarjeta `PreviewSection` reutilizando `AudioPreview` (onda 88 px + Play/Pausa/Stop + reloj + scrub). `AnalysisResult` guarda `FilePath`; Normalizar procesa la lista mostrada (ya no re-escanea). **Fix de carrera**: `valid` se calcula con el array devuelto (backing `_analysisAll`); filas fallidas muestran "—" con tooltip del motivo; resumen "N válidos · M con error".
3. **Masterización pro (feature 36)** — `LoudnessMeter` nuevo (K-weighting BS.1770-4, bloques 400 ms/75 %, gating −70/−10 LU) → ganancia por **LUFS a 2 pasadas** (Hard **−10**, EDM **−8.5** LUFS). `TruePeakLimiter` (lookahead, detección true-peak 4× Catmull-Rom, release adaptativo, enlace estéreo, techo **−1.0 dBTP**) + `SoftClipper` + compresor enlazado + front-end (DC blocker + HPF 30 Hz) + **dither TPDF** adaptativo. Compresor EDM attack 8 → 22 ms (punch). Ligera intacta. Resultado muestra Pico + LUFS.
4. **Cuenta: popup de actualización con rebote (feature 37)** — al entrar con update pendiente se eleva tarjeta (icono `Gift`, BounceEase) una vez por versión; "Descargar ahora" inicia la descarga directa (`StartDownloadAsync` refactorizado); "Ahora no" conserva dot y botón. `UpdateChecker` expone `HasPendingUpdate`/`PendingVersion`.
5. **Docs** — `AGENTS.md` (filas Normalización/Cuenta + masterización pro), `feature_list.json` (features 34–37), `release_notes.txt` v0.3.5.

### Release v0.3.5
- Instalador `releases\OneDjApp-win-Setup.exe` regenerado con `publish.ps1 -SkipUpload` (build 0 errores); push a `main`, Release publicado por CI.

---

## 2026-09-12 — Versión 0.3.6: arrastre en Duplicados, "x" por fila y Stop visible

**Agente:** humano + opencode (muse-spark)

### Cambios realizados
1. **Normalización: botón Stop visible (feature 40)** — `PreviewStopButton` no tenía `Content` (invisible aunque habilitado): se inicializan `PreviewPlayButton` (Play) y `PreviewStopButton` (Stop) en el constructor, mismo patrón que Duplicados.
2. **Normalización: "x" más profesional (feature 40)** — icono de quitar por fila `Dismiss` → `DismissCircle`.
3. **Duplicados: arrastre nativo de carpeta (feature 38)** — sin `DropTargetControl`/`FileSourceControl`: `Grid` raíz con `AllowDrop` + overlay local ("Suelta para cargar", insignia `Copy` #E74C3C, timer anti-parpadeo 250 ms). **Solo carga la ruta** (no auto-escanea); archivos sueltos o varias carpetas muestran aviso en `ScanStatusText`; drop ignorado durante escaneo/borrado; `try/catch GetStorageItemsAsync` con `App.Log`.
4. **Duplicados: quitar fila con "x" (feature 39)** — botón `DismissCircle` al final de cada fila en las 3 pestañas (`DismissResultItem_Click`, `Tag=FilePath`): desuscribe, cierra el preview si era el archivo mostrado (audio o imagen), remueve de su colección y refresca contadores/resumen/acciones. Solo quita de la lista, no toca el disco.
5. **Docs** — `AGENTS.md` (filas Normalización/Duplicados + arrastre + versión 0.3.6), `feature_list.json` (features 38–40), `release_notes.txt` v0.3.6.

### Release v0.3.6
- Instalador `releases\OneDjApp-win-Setup.exe` regenerado con `publish.ps1 -SkipUpload` (build 0 errores); push a `main`, Release publicado por CI.

---

## 2026-09-15 — Funcionalidad nueva: Descarga de YouTube (sin release)

**Agente:** humano + opencode (muse-spark)

### Cambios realizados
1. **Motor on-demand sin binarios en el instalador (feature 41)** — `ToolManager` aprovisiona en `%LOCALAPPDATA%\Remove_Top\tools`: Python embebido (firmado PSF, `python-3.12.10-embed`) + wheels `yt-dlp`/`yt-dlp-ejs` de PyPI (evita el `.exe` de PyInstaller que marca el antivirus) + `deno` + `ffmpeg` LGPL de BtbN, con **auto-update** del wheel (compara `pypi.org/pypi/yt-dlp/json`), extracción **anti zip-slip** y borrado del **MOTW** (`:Zone.Identifier`). El instalador **no crece** (la funcionalidad suma ~60–100 KB de código); el motor ocupa ~528 MB on-demand (dominado por ffmpeg 398 MB).
2. **Descarga + normalización encadenada** — `YtDlpService` (`python.exe -m yt_dlp`, `ArgumentList` sin inyección, `--newline`, centinela `after_move:onedj:%(filepath)s`, `-f bestaudio/best -x --audio-format wav`, kill del árbol al cancelar, salvaguarda del `.wav`/`.m4a` más reciente). La página descarga a la carpeta destino y llama a `AudioNormalizer.ProcessFilesAsync` (perfil fijo **HardLimiter −1.0 dBFS**); al terminar **borra el WAV intermedio** y deja solo `OneDj_Normalized`. **Fix de ruta con espacios**: la captura de la ruta final exigía "sin espacios" y siempre fallaba (la carpeta del usuario tiene espacio); se corrigió con centinela + salvaguarda (verificado con descarga real a carpeta temporal).
3. **Anti-bot (fix verificado)** — YouTube exige proof-of-origin al cliente `web` (bot-check sin cookies). Verificado con `--simulate` sobre el vídeo del reporte: `default`/`default,-web` dan bot-check; `tv,web_safari,mweb` extrae pero solo format 18 (44 kbps); **`web_embedded` da Opus 251 ≈133 kbps sin cookies**. Se fuerza `--extractor-args "youtube:player_client=web_embedded,tv,web_safari,mweb"` + `--sleep-requests 1`. Se investigó y descartó la vía de cookies (`--cookies-from-browser` roto en Chrome/Edge por App-Bound Encryption; se quitó la sección de cookies de la UI).
4. **Popup de error con reintento (feature 42)** — mismo patrón que Cuenta (velo `#66000000` + tarjeta con `BounceEase`, icono `Warning` ámbar, borde `#19376D`). Aparece al terminar con fallos o si el motor no queda listo; **"Intentar de nuevo"** (`RunFlowAsync` compartido) reprocesa solo los enlaces en estado `Error`. `DownloadErrorText` traduce los errores crudos a mensajes simples sin códigos (bot-check, red, no disponible, 403, formato); el detalle va a `crash.log` y las filas muestran el texto simple.
5. **UI azul marino + unificada (feature 43)** — acento `#19376D` centralizado en `Page.Resources` (`DownloaderAccentBrush/Soft/Light`); item de menú "Descargar" con icono `ArrowDownload` en **blanco** (el azul no se veía en fondo oscuro); botones de acción sólidos unificados (fondo marino, letras blancas) con hover blanco global (`Button*PointerOver/Pressed` en recursos); botón "Pegar" eliminado; check **"Normalizar al descargar"** arriba (perfil fijo); subtítulo del encabezado reducido a 12 px indicando la subcarpeta; InfoBar permanente eliminado (queda como aviso contextual solo ante advertencias/errores).

### Notas
- Build Debug x64: 0 errores, 0 advertencias. **No se hizo release, publish, commit ni push.**
- Verificado con descarga real a carpeta temporal: sin bot-check y genera el WAV normalizado.
- `progress/feature_list.json`: features 41–43 (`youtube_downloader`, `downloader_error_popup`, `downloader_ui_polish`).

---

## 2026-09-18 — Descarga YouTube: proveedor PO tokens + cascada anti-bot (sin release)

**Agente:** humano + opencode (muse-spark)

### Cambios realizados
1. **Fase 1 — PO tokens bgutil (`ToolManager`)** — `EnsureBgUtilAsync`: aprovisiona el plugin `bgutil-ytdlp-pot-provider` (wheel PyPI, misma mecánica que yt-dlp) + la carpeta `server/` del MISMO tag en GitHub (`ExtractZipSubfolder`, anti zip-slip) + `deno install --allow-scripts=npm:canvas --frozen` on-demand (`RunDenoInstall`, idempotente). Versión conjunta en `tools/bgutil/bgutil.version` (plugin y scripts deben compartir major). `IsBgUtilReady` exige plugin + `src/generate_once.ts` + `node_modules`. Deno con versión mínima 2.4.3 (`IsDenoVersionSupported`, re-descarga si es viejo). Degradación elegante: si GitHub falla, se sigue sin PO tokens. Cachés contenidas en `tools/` (`YtDlpCacheDir`, `DenoCacheDir`, `XDG_CACHE_HOME`).
2. **Fase 2 — Cascada + red (`YtDlpService`)** — cadena principal `web,web_embedded,tv,web_safari,mweb` (con PO tokens el `web` rinde mejor) + cascada de reintento `tv,web_safari,mweb` → `android` (pausa 8 s, solo si `IsBotCheck`). `--force-ipv4 --retries 5 --fragment-retries 5 --retry-sleep exp=1:20 --sleep-interval 2`; `--cache-dir` propio (antes `--no-cache-dir`); `DENO_DIR`/`XDG_CACHE_HOME` en el entorno del proceso. `IsBotCheck` ampliado (429, login required) excluyendo restricción de edad.
3. **Fase 3 — Errores (`DownloadErrorText`)** — causas definitivas primero; nuevos buckets: región, embed deshabilitado, DRM/protegido, 429.
4. **Docs** — `AGENTS.md` (fila Descarga: bgutil + cascada + clasificación).

### Notas
- Verificado con descarga real (Never Gonna Give You Up): `[pot] PO Token Providers: bgutil:script-deno-2.0.0 (external)` genera GVS PO token para `web`; descarga Opus → WAV 40 MB con centinela correcto; 2.ª corrida reutiliza token de caché. Doble `--extractor-args` combina bien.
- **No se hizo build, publish, commit ni push.**

---

## 2026-09-18 — Descarga YouTube completa + v0.3.7 (sin release previo, release por CI)

**Agente:** humano + opencode (muse-spark)

### Cambios realizados
1. **Límite 20 enlaces (feature 41, ext.)** — `AppLimits.DownloaderMaxLinksPerBatch = 20` + `DownloaderLimitMessage`; badge "Versión Gratuita" en tarjeta Enlaces, contador `n/20`, bloqueo al agregar (duplicados libres), `Take(20)` defensivo. Subtítulo sin "cadena profesional".
2. **Anti-bot POT + cascada (feature 44)** — bgutil (`EnsureBgUtilAsync`, `deno install`, deno ≥2.4.3), cadena `web,...` con PO tokens, cascada tv→android con pausa 8 s, `--force-ipv4/retries/retry-sleep/sleep-interval`, caché propia, clasificación de errores (región/embed/DRM/429). Verificado con descarga real (WAV 40 MB).
3. **Cuenta YouTube opcional (feature 45)** — `YouTubeSession` + `YouTubeLoginDialog` (WebView2, perfil aislado, autodetección, export Netscape); intento `--cookies` prioritario con fallback anónimo (`IsDefinitiveFailure`/`IsSessionDead`); tarjeta 3 estados + sugerencia; OAuth muerto (descartado). Fixes de compilación WinRT (`CreateWithOptionsAsync`, `.AsTask()`, `Icon.PersonAdd`).
4. **Refinamientos (feature 46)** — check "Conservar original" (NO por defecto), un solo Limpiar (`EndActionsSection`), botón fantasma "Abrir ubicación" (Explorador a `OneDj_Normalized`/destino), canonicalización de URLs (`watch?v=ID`, fix `youtu.be`), verificación tolerante del archivo (rescate + `output-not-found`), popup centrado, checks en una fila, `DuplicateScanner` excluye `OneDj_*`.
5. **Docs** — `AGENTS.md` (fila Descarga), `feature_list.json` (features 44–46), `release_notes.txt` v0.3.7.

6. **Versión 0.3.7** — `<Version>` en csproj; paquete con `publish.ps1 -SkipUpload`; commit + push a `main` (Release por CI).
### Notas
- Compilación verificada vía `publish.ps1` (build Release incluido).
- Incidente de versión: el push con csproj 0.4.0 disparó el CI, cuyo auto-bump (último tag v0.3.6 +1) publicó binarios 0.3.7; al re-etiquetar la release a v0.4.0 quedó release/tag v0.4.0 con binarios 0.3.7 (`releases.win.json` anunciaba 0.3.7). Decisión: alinear TODO a 0.3.7 (csproj, docs, artefactos; el usuario borra release/tag v0.4.0 en GitHub y el CI republica v0.3.7 limpia). Lección: el auto-bump del workflow manda sobre el csproj; para minor/major hay que coordinar ambos.

---

## 2026-09-18 — Descarga YouTube: robustez del proveedor PO tokens + limpieza por ruta (v0.3.8)

**Agente:** humano + opencode

### Cambios realizados
1. **Precalentamiento del generador de PO tokens (`ToolManager.WarmUpBgUtilScript`)** — durante `EnsureBgUtilAsync` se ejecuta una vez `deno run ... generate_once.ts --version` (mismos args/entorno que el plugin), para que la primera descarga real no supere el timeout fijo de 15 s del plugin (compilación TS + carga del módulo nativo `canvas`). Idempotente y best-effort (nunca lanza; timeout propio de 2 min). Reparto de progreso reajustado (`deno install` 90-95 %, warm-up 95-100 %).
2. **Reintento único ante timeout del PO provider (`YtDlpService`)** — `RunOnceAsync` recibe `allowPotRetry`; si el fallo es `IsPotTimeout` (`generate_once` + `timed out`) reintenta una vez tras 2 s (deno ya caliente) antes de devolver error.
3. **Ventana de rescate estricta + limpieza por ruta (`DownloaderPage`)** — el rescate de salida usa `attemptStartedAt` sin margen (evita tomar el WAV de otra fila del lote); al masterizar, el WAV intermedio se borra por la ruta exacta del resultado (`NormalizationResult.InputPath`), validando que quede dentro de la carpeta destino, en vez de emparejar por nombre.
4. **`NormalizationResult.InputPath` (`AudioNormalizer`)** — nuevo campo con la ruta completa del archivo de entrada normalizado; permite borrar/conservar el original exacto sin emparejamiento frágil por nombre (tildes/Title Case).
5. **Docs** — `AGENTS.md` (fila Descarga), `release_notes.txt` v0.3.8.

### Notas
- Cambios de robustez del Downloader; sin cambios de UI.
- Empaquetado con `publish.ps1 -SkipUpload`; commit + push a `main` (Release por CI).

---

## 2026-09-21 — Fix del CI: la release de v0.3.8 no se publicó (auto-bump + tag sin `v`)

**Agente:** humano + opencode

### Diagnóstico
- El commit `3528f22` (v0.3.8) **sí está en `main`**, pero el run #14 del workflow falló (paso "Publish + pack + upload", exit 1) y nunca se creó tag ni release `v0.3.8`.
- Log real del run: `Último tag: v0.3.6 -> nueva versión: 0.3.7` y `[FTL] There is already an existing release named 'v0.3.7'`. Es decir, el auto-bump calculó **0.3.7** (una versión atrás) y `vpk upload github` abortó al existir la release con ese nombre.
- Causa 1: el tag de la release 0.3.7 quedó **sin prefijo `v`** (`0.3.7`) y `git tag --sort=-v:refname` lo coloca **al final** (por debajo de `v0.3.6`), así que `Select-Object -First 1` devolvía `v0.3.6`.
- Causa 2: la limpieza idempotente de `publish.ps1` buscaba la release solo por `tag_name`, pero la existente tenía `tag_name = 0.3.7` y `name = v0.3.7`; vpk compara por **nombre** → no se borraba.
- Nota: los warnings `NETSDK1198 win-AnyCPU.pubxml` y `VelopackApp.Run() no está al inicio de Main()` son benignos (aparecen también en runs exitosos).

### Cambios realizados
1. **Auto-bump robusto (`.github/workflows/publish.yml`)** — el cálculo del último tag ahora normaliza el prefijo `v` (`git tag` → `-replace '^[vV]',''` → `Sort-Object { [version]$_ }` → máximo) y suma 1 al patch. Verificado localmente: `0.3.7 -> 0.3.8`.
2. **Limpieza idempotente ampliada (`publish.ps1`)** — busca la release por `tag_name` **o** `name` (y por el tag sin `v`) y borra el ref del tag en ambos formatos; mensaje de error más claro con el nombre/tag borrados.
3. **Normalización del tag remoto** — `0.3.7` → `v0.3.7` (release editada, ref viejo borrado) para restaurar la convención `vX.Y.Z`.
4. **`--publish` en `vpk upload github` (`publish.ps1`)** — al verificar el run #15 se descubrió que la release 0.3.8 quedaba en **borrador**: vpk 1.2.0 tiene `--publish` en `False` por defecto. Se añadió el flag para que el CI publique automáticamente (los releases anteriores se publicaron a mano). La 0.3.8 se publicó vía REST API (`draft: false`).
5. **Docs** — `AGENTS.md` (sección Auto-bump: normalización del prefijo y convención de tags; sección publish.ps1: limpieza por nombre/tag y flag `--publish`) + esta bitácora.

### Notas
- `csproj` se mantiene en **0.3.8**: esa versión nunca llegó a publicarse, no toca subir patch.
- Run #15 en `success`: calculó `0.3.8` y subió la release `v0.3.8` (tag `v0.3.8` en `68bc9c4`) con `OneDjApp-win-Setup.exe`, `-full.nupkg`, `-Portable.zip`, `RELEASES` y `releases.win.json` anunciando 0.3.8 → update 0.3.7 → 0.3.8 disponible.
- Lección: mantener los tags en formato `vX.Y.Z`; el workflow ya tolera tags sin `v` pero la convención evita sorpresas.
- El fix de `--publish` se empujó con `[skip ci]` para no cortar una release 0.3.9 no solicitada; aplicará en el próximo release.

---

## 2026-09-23 — v0.3.9: preview de documentos en Duplicados + Limpiar sin resultados

**Agente:** opencode

### Cambios realizados
1. **Previsualizador de documentos (`Features/DocumentPreview/`, nuevo)** — sin dependencias nuevas: texto plano (`.txt/.csv/.log/.md`) y Office moderno (`.docx/.xlsx/.pptx`, extracción con `System.IO.Compression` + `XmlReader`) con scroll; PDF renderizado con WebView2 (ya usado por el login de YouTube). Botón unificado con icono `Document` (`DuplicateItem.IsDocument`); legacy `.doc/.xls/.ppt` quedan con `EyeOff`. Tarjeta `DocumentPreviewSection` con pie de líneas + tamaño; topes en `AppLimits` (256 KB / 3000 líneas); ciclo de vida en `StopAllPreviews()`.
2. **Fix de compilación** — el constructor `new UTF8Encoding(encoderShouldEmitByteOrderMark:..., throwOnInvalidBytes:...)` era rechazado (CS1739); se reemplazó por `Encoding.GetEncoding("utf-8", ExceptionFallback, ExceptionFallback)` con el mismo comportamiento.
3. **Botón Limpiar sin duplicados** — si el escaneo termina sin duplicados ni dañados, el botón principal pasa de "Escanear duplicados" a "Limpiar" (flag `_noDuplicates`, ramifica a `ResetAll`) para soltar la carpeta de origen. Sin cambios en XAML.
4. **Docs** — `AGENTS.md` (fila de Duplicados + sección de detalle del módulo), `feature_list.json` (ids 48 `document_previewer` y 49 `duplicates_clean_when_empty`, done), `release_notes.txt` reescrito para v0.3.9.

### Notas
- `csproj` 0.3.8 → **0.3.9**; empaquetado con `publish.ps1 -SkipUpload`; commit + push a `main` (Release por CI).

---

## 2026-09-24 — QuickRename: botón único Aplicar⇄Limpiar + lista de éxitos + Recargar

**Agente:** opencode

### Cambios realizados
1. **Botón único de acción** — eliminado `RestartButton` de `ResultSection`; `StartButton` (sólido `#E67E22` siempre) muta tras apply completo a "Limpiar" (`Icon.Broom`, flag `_applyCompleted`, ramifica a `ResetAll`, mismo patrón que Duplicados) y vuelve a "Aplicar cambios (N)" ante cualquier edición pendiente. El éxito parcial deja dirty → queda en "Aplicar" para reintentar.
2. **Lista de éxitos** — `ResultSuccessList` (`viejo → nuevo` con `CheckmarkCircle`, capada a 20 + "y N más", espejo de la lista de errores) + `StartBringIntoView()` a los resultados al terminar, para que un apply limpio deje constancia visible.
3. **Botón Recargar** (`RefreshButton`, `ArrowClockwise`, junto a "Restaurar originales") — relee del disco los archivos cargados conservando ediciones pendientes (solo si el disco no cambió por fuera) y suelta filas sin archivo, avisando cuántos.
4. **Docs** — `AGENTS.md` (fila de Edición Rápida) + esta bitácora.

### Notas
- Sin cambio de versión ni build (pendiente de prueba manual del usuario: Capitalizar → Aplicar → verificar lista de cambios; Recargar tras borrar un archivo en Explorer).

---

## 2026-09-24 — QuickRename: Limpiar encima de Aplicar + Agregar patrón

**Agente:** opencode

### Cambios realizados
1. **Limpiar reubicado** — revertido el botón único: `CleanButton` (fantasma, `Broom`) en la parte baja justo encima de "Aplicar cambios"; visible tras aplicar (éxito o cancelado), oculto con nuevo origen o al limpiar. `StartButton` vuelve a su lógica original (solo Aplicar).
2. **Agregar patrón** — botón `+ Patrón` (`Icon.Add`) en el header + popup (velo + tarjeta con `BounceEase`, patrón Downloader): input máx. 15 (`AppLimits.QuickRenameMaxPatternLength`, con contador), Inicio/Centro/Final (defecto Inicio), preview en vivo con la canción guía, avisos de vacío/caracteres inválidos. Lógica pura en `PatternInserter.cs` (centro = índice `palabras/2`, nunca dentro de palabra; 0-1 palabras → final; extensión intacta; separador espacio). Aceptar pre-llena la lista; "Aplicar cambios" lo hace definitivo.
3. **Docs** — `AGENTS.md` (fila de Edición Rápida), `feature_list.json` (ids 50 `quickrename_add_pattern` y 51 `quickrename_clean_button_placement`, done) + esta bitácora.

### Notas
- Sin cambio de versión ni build (pendiente de prueba manual: patrón al centro en nombre de 4 palabras; Limpiar encima de Aplicar tras un apply).

---

## 2026-09-24 — FileSourceControl: opt-out del botón Limpiar (Edición Rápida)

**Agente:** opencode

### Cambios realizados
1. **Nueva DP `ShowClearButton`** (defecto `true`, sin efecto en las demás páginas): compuerta la visibilidad del "Limpiar" del origen sin disparar `StateChanged` (`ApplyClearButton`).
2. **Edición Rápida** lo desactiva (`ShowClearButton="False"`): ya tiene su `CleanButton` propio y el del origen se duplicaba.
3. **Docs** — `AGENTS.md` (sección de controles) + esta bitácora.

### Notas
- Sin cambio de versión ni build.

---

## 2026-09-24 — QuickRename: scroll post-apply aterriza en Limpiar

**Agente:** opencode

### Cambios realizados
1. **Destino del scroll**: `CleanButton.StartBringIntoView()` (encima de Aplicar) en vez de `ResultSection`, en paths de éxito y cancelado.
2. **Diferido tras el layout** (`DispatcherQueuePriority.Low`): la lista se re-renderiza al actualizar los ítems y devolvía el scroll arriba; al encolar en baja prioridad se aterriza cuando todo se asentó (`using Microsoft.UI.Dispatching`).
3. **Docs** — esta bitácora.

### Notas
- Sin cambio de versión ni build.

---

## 2026-09-24 — QuickRename: Limpiar siempre visible (alineado a Duplicados)

**Agente:** opencode

### Cambios realizados
1. **`CleanButton` centralizado en `UpdateUI()`** — visible siempre que haya lista cargada (igual que el `CleanButton` de Duplicados), deshabilitado durante el proceso (la cancelación la cubre "Cancelar" del botón principal). Eliminados los 4 toggles manuales de visibilidad en `Source_StateChanged`, `StartButton_Click` (éxito/cancelado) y `ResetAll`. Sin cambios en XAML.
2. **Docs** — `AGENTS.md` (fila de Edición Rápida) + `feature_list.json` (id 51 actualizado) + esta bitácora.

### Notas
- Sin cambio de versión ni build.

---

## 2026-09-24 — FileSourceControl: sin hueco bajo la pista de arrastre

**Agente:** opencode

### Cambios realizados
1. **Estado colapsable** — nuevo `SetStatusText()` (texto + `Visibility` según vacío) usado por `LoadSource`, `SetStatus` y `Reset`; `SourceStatusText` nace `Collapsed` en XAML. Se elimina el hueco muerto de 12 px bajo "Arrastra aquí…" en reposo, en las 6 páginas.
2. **Docs** — esta bitácora.

### Notas
- Sin cambio de versión ni build.

---

## 2026-09-24 — Normalización: franja gratuita compacta

**Agente:** opencode

### Cambios realizados
1. **`InfoBar` → fila compacta** — badge verde (letra 10) + texto en letra 11, mismo patrón que Edición Rápida; la franja pasa de ~50 px a ~20 px. Texto desde `AppLimits` (`FreeBadgeText` + `NormalizationInfoBarTitle`), sin referencias residuales a `LimitInfoBar`.
2. **Docs** — `AGENTS.md` (fila de Normalización) + esta bitácora.

### Notas
- Sin cambio de versión ni build.

---

## 2026-09-24 — Cuenta: popup de actualización centrado y teal

**Agente:** opencode

### Cambios realizados
1. **Rediseño** — tarjeta centrada en la ventana (`Center`, `MaxWidth=400`, `Opacity=1`), icono `Gift` teal sobre fondo teal suave (fuera el naranja), chip de versión `vX.Y.Z` (`UpdatePopupVersionText`, subtítulo acortado). Entrada espontánea con `BounceEase` conservada; lógica (una vez por versión, Descargar/Ahora no/velo) intacta.
2. **Docs** — `AGENTS.md` (fila de Cuenta) + esta bitácora.

### Notas
- Sin cambio de versión ni build.

---

## 2026-09-24 — Duplicados: franja gratuita compacta

**Agente:** opencode

### Cambios realizados
1. **`InfoBar` → fila compacta** — badge verde (letra 10) + texto en letra 11 (`DuplicatesInfoBarMessage`; se usa el mensaje descriptivo para no duplicar el "Versión gratuita" del badge), mismo patrón que Normalización. Sin referencias residuales a `LimitInfoBar`.
2. **Docs** — `AGENTS.md` + esta bitácora.

### Notas
- Sin cambio de versión ni build.

---

## 2026-09-24 — Incidente de versión 0.4.0 → 0.3.10: fix CI + higiene de releases

**Agente:** opencode

### Incidente
1. Push de `c1fc195` con csproj `<Version>0.4.0</Version>` y `release_notes.txt` en v0.4.0.
2. El workflow **ignoraba el csproj** (solo patch+1 desde el último tag `v0.3.9`) → publicó **0.3.10** sobre ese commit.
3. Resultado: en GitHub tag/release `v0.3.10` apuntaba al commit que decía "v0.4.0"; el contenido de los binarios SÍ era el 0.4.0 (solo el número estaba mal).
4. Mismo patrón que el incidente previo del retag v0.4.0 (ver entrada de v0.3.7): *"el auto-bump del workflow manda sobre el csproj"* — ya no.

### Resolución (decisión del usuario: forzar 0.4.0 + fix CI)
1. **`publish.yml`** — la versión pasa a ser `max(csproj, auto-bump)`:
   - lee `<Version>` del csproj;
   - calcula auto-bump = último tag (+1 patch, prefijo `v` normalizado);
   - si csproj > último tag → publica el csproj (salto minor/major explícito); si no → auto-bump.
2. **`AGENTS.md`** — sección Auto-bump reescrita con la regla nueva, los dos incidentes y la prohibición de re-etiquetar sin re-builderar; sección "Higiene de releases"; Versión actual → `0.4.0`.
3. **GitHub releases** — se borran las releases/tags **anteriores a 0.3.6** (0.1.2–0.3.5) y la incorrecta **v0.3.10**; se conserva ≥ 0.3.6.
4. **Publicación de 0.4.0** — al pushear este fix, el CI (lógica nueva) debe anunciar `publica 0.4.0` y crear tag/release `v0.4.0` **con re-build** (nunca solo re-tag).

### Lecciones para otros agentes
- El **csproj manda** cuando es mayor que el último tag; el auto-bump es el fallback patch+1.
- Verificar siempre la línea del run: `csproj=… | último tag=… -> publica …`.
- **NUNCA re-etiquetar** una release publicada sin re-builderar (`releases.win.json` quedaría viejo).
- Versiones en GitHub: conservar solo **≥ 0.3.6**.

---

## 2026-10-07 — Convertidor Voz (Feature 52): OGG/MPEG → WAV o MP3 320 estéreo

**Agente:** opencode (muse-spark)

### Cambios realizados
1. **Nueva feature `Features/Converter/`** — `ConverterModels.cs` (formato/opciones/cola/resultado/progreso), `VoiceChain.cs` (cadena de voz: HPF 80 Hz → gate → EQ 250/4k/de-ess 6.5k → shelf 15k → compresor 3:1 → clipper → TruePeak −1.0 dBTP, objetivo −16 LUFS + `NoiseGateSampleProvider` fallback), `VoiceDenoiser.cs` (pre-paso `highpass=80,lowpass=15000,afftdn=nf=-25:nr=12:tn=1` solo si `ToolManager.FfmpegExe` ya existe + rescate de decode vía ffmpeg), `AudioConverter.cs` (WAV temporal estándar estéreo 44.1 kHz q60 → ganancia por sonoridad en 2 pasadas → WAV o MP3 320k con `MediaFoundationEncoder` + fallback libmp3lame; mide Pico/LUFS reales de salida).
2. **`ConverterPage.xaml/.cs`** — flujo en 3 pasos (patrón propio, no clon de Normalización): origen carpeta/archivos/arrastre nativo con overlay (acumula hasta 50, sonda de legibilidad 10 s), salida con RadioCards WAV/MP3-320 + checks ruido/voz, cola con estados + play por fila (`AudioPreview`) + "x" + progreso + resumen.
3. **`AppLimits.cs`** — `ConverterMaxFilesToScan=50` (real y publicado), `ConverterOutputFolderName="OneDj_VozLimpia"`, título/subtítulo/mensaje de límite.
4. **`MainWindow.xaml/.cs`** — ítem "Convertidor" (`MusicNote2`, acento `#1ABC9C`, Tag `converter`) + case de navegación. `OneDj_VozLimpia` ya queda fuera de Duplicados por el filtro `OneDj_*`.
5. **Docs** — `feature_list.json` id 52 (done) + esta bitácora.

### Notas
- Sin cambio de versión ni push (el usuario no lo pidió). Build Debug|x64: 0 errores.

---

## 2026-10-07 — Convertidor Voz: fixes UI + bug "Revisando" + Limpiar siempre visible

**Agente:** opencode (muse-spark)

### Cambios realizados
1. **Sin wizard** — secciones `Origen` / `Formato de salida` / `Conversión` (práctica de la app).
2. **Menú de formato** — `FormatComboBox` (MP3 320 recomendado / WAV) + descripción por formato, mismo patrón que `IntensityComboBox` (`PopulateFormatOptions`/`GetSelectedFormat`).
3. **Fix "Revisando" eterno** — sondas de legibilidad en paralelo (4 a la vez), `UpdateQueueState()` al iniciar la carga (bloquea Convertir mientras hay sondas) y generación de carga (`_loadGeneration`) que descarta sondas huérfanas tras limpiar/recargar.
4. **Limpiar siempre visible** — botón fantasma `Limpiar` junto a Convertir desde el inicio y tras convertir (cancela lo en curso y resetea); `CancelButton` solo durante el trabajo. Se eliminó `ClearSourceButton`.
5. **Comentarios** — banners por sección en el XAML + XML-docs en español en todos los métodos.

### Notas
- Sin cambio de versión ni push. Build Debug|x64: 0 errores.

---

## 2026-10-07 — Convertidor Voz: icono, bordes, fix real "Revisando", Completado, 2 columnas

**Agente:** opencode (muse-spark)

### Cambios realizados
1. **Icono** — menú + badge pasan de `MusicNote2` a `ArrowSync` (verificado en el DLL de FluentIcons; `ArrowSwap` ya lo usa Edición Rápida).
2. **Bordes con el acento** — `Limpiar`/`Cancelar` fantasma con `BorderBrush/Foreground #1ABC9C 1.5` (patrón del Limpiar de Normalización); filas con iconos `Play` (acento) + `DismissCircle` en vez de ▶/✕ en texto.
3. **Fix real del "Revisando"** — la causa era que `ConverterItem` no notificaba cambios (el `x:Bind` nunca refrescaba): ahora implementa `INotifyPropertyChanged` + bindings `Mode=OneWay` en Estado/Detalle.
4. **"Completado"** — la sección de progreso muestra loader + "Convirtiendo..." durante el trabajo y al terminar "Completado" con check verde (o "Completado con errores" ámbar con Warning).
5. **2 columnas** — la tarjeta de formato divide Formato de salida | Mejora de voz en un Grid de 2 columnas (menos alto vertical).

### Notas
- Sin cambio de versión ni push. Build Debug|x64: 0 errores, 0 advertencias.

---

## 2026-10-07 — Renombre a "Convertir Formatos" (código + UI)

**Agente:** opencode (muse-spark)

### Cambios realizados
1. **Código** — carpeta `Features/Converter/` → `Features/FormatConverter/`, namespace `Remove_Top.Features.FormatConverter`, clase `ConverterPage` → `FormatConverterPage` (xaml/cs + case en `MainWindow`).
2. **UI** — ítem de menú "Convertir formatos", título de página "Convertir Formatos", salida `OneDj_VozLimpia` → `OneDj_Convertidos` (`AppLimits.ConverterOutputFolderName` + textos).
3. **Docs** — `AGENTS.md` (fila, árbol, arquitectura, color), `feature_list.json` id 52 + esta bitácora (entradas anteriores intactas).

### Notas
- Sin cambio de versión ni push. Build Debug|x64: 0 errores, 0 advertencias (hubo que cerrar `OneDjApp.exe`, que bloqueaba el `.exe`).

---

## 2026-10-07 — Convertir Formatos: acento pizarra, checks compactos, preview y Limpiar

**Agente:** opencode (muse-spark)

### Cambios realizados
1. **Acento `#1ABC9C` → `#607D8B` (pizarra)** en menú, badge, botones, anillo, overlay y filas (se confundía con el teal `#00A88F` de Cuenta).
2. **Checks compactos** — estilo propio `CompactCheckStyle` en `Page.Resources`: caja 16 px con borde/relleno pizarra y glifo blanco, texto 12 px. Solo esta página.
3. **Preview solo pre-conversión** — flag `_hasConverted`: al terminar se cierra el preview del original y el play por fila queda deshabilitado; se rehabilita con Limpiar o carpeta nueva.
4. **Limpiar condicional** — `UpdateCleanButtonVisibility()`: solo visible con cola o resumen; oculto con la página vacía.
5. **Docs** — `AGENTS.md` (color) + esta bitácora.

### Notas
- Sin cambio de versión ni push. Build Debug|x64: 0 errores, 0 advertencias.

---

## 2026-10-07 — Descargas: fix borrado intermedio + checks navy; Convertir: botón ancho completo

**Agente:** opencode (muse-spark)

### Cambios realizados
1. **Causa del bug "Conservar OFF pero el WAV queda"** — condición de carrera: la limpieza usaba una foto de `_masterResults` alimentada por `IProgress` (entrega asíncrona; los últimos reportes no habían llegado) → intermedios omitidos en silencio, sin log.
2. **`AudioNormalizer.ProcessFilesAsync` devuelve `IReadOnlyList<NormalizationResult>`** (lista autoritativa); el progreso queda solo para UI. Descargas reconcilia (anti-duplicados por referencia) y limpia sobre esa lista. Normalización ignora el retorno (compila igual).
3. **Salvaguarda de limpieza** — reintento único tras 400 ms ante bloqueo (antivirus); lo fallido al normalizar se conserva a propósito pero se informa; resumen con eliminados/conservados/pendientes + log por archivo (`borrado OK` / `omitido (motivo)` / `ERROR tras reintento`).
4. **Checks navy** — `DownloaderCheckStyle` 16 px en `#19376D` (mismo patrón compacto que Convertir Formatos); fuera el `ScaleTransform 0.9`.
5. **Convertir Formatos** — botón Convertir a todo el ancho (FontSize 16, Height 44, espejo del Normalizar); Limpiar/Cancelar fantasma centrados debajo.
6. **Docs** — `AGENTS.md` (fila Descargas) + esta bitácora.

### Notas
- Sin cambio de versión ni push. Build Debug|x64: 0 errores, 0 advertencias.

---

## 2026-10-07 — Descargas: servidor PO persistente + matriz por causa + HLS + tope por enlace

**Agente:** opencode (muse-spark)

### Cambios realizados
1. **Causa de la demora/error engañoso** — el log mostraba `generate_once --version timed out after 15s` (deno en frío por llamada, modo script) mapeado a "problema de conexión". Mismo fallo en otros enlaces desde el 18-sep: sistémico, no del enlace.
2. **Servidor bgutil persistente** (`ToolManager`: `EnsureBgUtilServerAsync` puerto 4416, ping TCP, hasta 90 s de espera, `StopBgUtilServer` al cerrar la app desde `MainWindow.Closed`); `YtDlpService` usa `youtubepot-bgutilhttp:base_url` si responde (ping cacheado 60 s) o `server_home` si no.
3. **`deno cache --no-check`** en el provisioning (sello `deno.cache.stamp` por versión deno+bgutil) + verificación por sesión (`_sessionEnsured`, sin PyPI/GitHub en cada clic) + cronómetro del warmup en el log.
4. **Matriz por causa** — PO-timeout con mensaje honesto (`generate_once` primero en `DownloadErrorText`); 429 con pausa 60 s + reintento; definitivos en fail fast; pata HLS (`web_safari`, solo con ffmpeg) ante SABR-only; tope 6 min por enlace (`download-timeout`).
5. **Docs** — `AGENTS.md` (fila Descargas) + esta bitácora.

### Notas
- Sin cambio de versión ni push. Build Debug|x64: 0 errores, 0 advertencias.

---

## 2026-10-07 — Convertir Formatos: play solo antes de convertir

**Agente:** opencode (muse-spark)

### Cambios realizados
1. **Play por fila solo pre-conversión** (como el análisis de Normalización) — `ConverterItem.CanPreview/PreviewVisibility` (solo "En cola"/"Revisando…") con binding `OneWay`: tras convertir la fila es solo resultado (estado + detalle), sin botón play. (WinUI 3 no trae `BooleanToVisibilityConverter`: se expone `Visibility` directo.)
2. **Docs** — esta bitácora.

### Notas
- Sin cambio de versión ni push. Build Debug|x64: 0 errores, 0 advertencias.

---

## 2026-10-07 — Convertir Formatos: sin bloqueo en sonda (fix Opus-en-OGG "No legible")

**Agente:** opencode (muse-spark)

### Cambios realizados
1. **Causa** — `Hola chicos Hombre.ogg` (11 KB, Downloads) es Opus-dentro-de-OGG (`OggS` + `OpusHead`, típico nota de voz): MediaFoundation no lo decodifica y la sonda lo marcaba "No legible", excluyéndolo del lote aunque ffmpeg sí lo lee (verificado: 11 KB → 785 KB WAV 44.1 kHz estéreo con el ffmpeg on-demand).
2. **Sin sonda previa** — todo formato soportado entra "En cola"; si algo falla se informa al convertir con su motivo (el rescate `DecodeViaFfmpegAsync` ya existía). Se eliminaron `ProbeOneAsync/ProbeReadabilityAsync`, `_loadGeneration` y el `using NAudio.Wave` de la página.
3. **Mensaje con pista** — si no hay ffmpeg, el error sugiere abrir Descargas una vez para activar el motor.
4. **Docs** — `AGENTS.md` (fila Convertir Formatos) + esta bitácora.

### Notas
- Sin cambio de versión ni push. Build Debug|x64: 0 errores, 0 advertencias.

---

## 2026-10-07 — Menú: fuera la flecha "Atrás" sin uso

**Agente:** opencode (muse-spark)

### Cambios realizados
1. **`MainWindow.xaml`** — `IsBackButtonVisible="Collapsed"` en el `NavigationView`: la flecha sobre la hamburguesa no hacía nada (navegación directa por `ItemInvoked`, sin pila `GoBack`).

### Notas
- Sin cambio de versión ni push. Build Debug|x64: 0 errores, 0 advertencias.

---

## 2026-10-07 — Release v0.4.1: empaquetado OK, push bloqueado por GitHub (500)

**Agente:** opencode (muse-spark)

### Cambios realizados
1. **Versionado** — csproj `0.4.0 → 0.4.1`, `release_notes.txt` reescrito (Convertir Formatos, Descargas, diseño), `AGENTS.md` (Versión actual).
2. **Empaquetado** — `publish.ps1 -SkipUpload` OK: `releases/` solo 0.4.1 (`OneDjApp-win-Setup.exe` 155 MB, fecha actual) + commit local `ed8c3e5`.
3. **Push BLOQUEADO** — 3 intentos a `origin/main` rechazados con `Internal Server Error` del lado GitHub (tras "Resolving deltas completed"; lectura `ls-remote` OK). Apunta a la protección de `main` (solo `NavyHernandez`) o incidencia de GitHub. El Release con el ejecutable lo publica el CI al entrar el push.

### Notas
- Pendiente: push a `main` (con credencial del dueño) → el CI crea tag `v0.4.1` + Release con Setup.exe.


---

## 2026-10-09 — QuickRename: fix rename solo-de-case (exFAT) + Capitalizar tras - y _

**Agente:** opencode

### Cambios realizados
1. **Fix: renombres solo-de-case en discos FAT-like** — `QuickRenamer.RenameFile` ahora usa `MoveRespectingCase`: si destino == origen salvo mayúsculas, hace rename en dos pasos vía un temporal con GUID en la misma carpeta (y rollback mejor-esfuerzo si el 2.º paso falla). En exFAT/FAT, `File.Move` renombrar solo-el-case **no aplica el cambio y aún así devuelve éxito** (bug del driver Windows; referencia: github.com/vadcx/movefileex-casesensitivity) → la preview cambiaba pero el disco no. Reporte: carpeta `F:\Musik\chicha\QUE CHUCHAQUI\MUJERES` (exFAT, 325 .mp3, 287 renombrarían; simulación sin colisiones ni conflictos). NTFS sigue funcionando con un solo paso.
2. **Capitalizar Palabras + `-`/`_`** — `QuickRenamePage.TitleCaseBase`: tras `ToTitleCase` (cultura `es`), pase extra que pone en mayúscula la letra tras cada `-` y `_` (`char.ToUpper(c, culture)`), porque `TextInfo.ToTitleCase` solo corta por espacios (`DANI-FLOW` → `Dani-Flow`, antes `Dani-flow`).
3. **Docs** — `AGENTS.md`: fila de Edición Rápida (menú de caso + `MoveRespectingCase`), nueva sección **"Edición Rápida (detalle)"** (menú de caso, `TitleCaseBase`, fix solo-de-case, `ValidateBatch`), nuevo apartado de **Solución de problemas** "Renombrar/capitalizar no cambia el nombre en disco (exFAT/FAT)" y la carpeta `MUJERES` como caso de prueba manual; `feature_list.json` (entrada `quickrename_case_only_rename_fix`, done); esta bitácora.

### Notas
- Sin cambio de versión ni build (no autorizado en esta sesión). Verificación pendiente: F5 → carpeta de F: → Capitalizar → Aplicar → confirmar en Explorer que los nombres cambian de verdad.

---

## 2026-10-12 — Nueva feature: Organizar (página completa)

**Agente:** opencode (mimo-v2.6-flash-free)

### Cambios realizados
1. **Feature `Features/Organizer/`** — página nueva con 3 zonas: cabecera (badge rosa `#E84393` + `FolderArrowRight`, títulos desde `AppLimits.OrganizerPageTitle/Subtitle`, **sin badge "Versión Gratuita"**), reproductor superior y origen/lista/slots. Archivos: `OrganizerPage.xaml` (+ parciales `OrganizerPage.xaml.cs` y `OrganizerPage.Slots.cs`, ambos <400 líneas), `OrganizerService.cs` (MoveAsync mismo-volumen `File.Move` / cross-volumen copia+borrado con rollback; DeleteAsync → `RecycleBinHelper`; UndoMoveAsync con `Directory.CreateDirectory`), `OrganizerModels.cs` (`SongItem`, `MoveRecord`, `FolderSlot` INPC), `SongPager.cs` (paginación pura de 10), `MoveJournal.cs` (historial por slot, solo sesión), `FolderSlotsStore.cs` (`organizer_slots.json`, tolerante a fallos, descarta rutas inexistentes).
2. **`AudioPlayerBar` reutilizable** en `Features/AudioPreview/` (xaml + xaml.cs): transporte Anterior/Play-Pausa/Stop/Siguiente, onda+scrub, seek+reloj, volumen; playlist inyectada con `SyncPlaylist(IReadOnlyList<string>)`, avance automático (`PlaybackEnded` → cola en `DispatcherQueue`), `TrackIndexChanged`/`PlaylistFinished`, `LoadGate` con `SemaphoreSlim`, `StopAndClose()` para liberar archivos antes de borrar/mover. `AudioPreviewPlayer` gana propiedad `Volume` (0..1 → `_output.Volume`). Sin build todavía.
3. **Integración** — `AppLimits` bloque ORGANIZAR (`OrganizerMaxFilesToScan=1000`, `OrganizerPageSize=10`, `OrganizerMaxFolderSlots=10`, `OrganizerHistoryVisibleEntries=20`, `OrganizerPageTitle/Subtitle`); `MainWindow.xaml` ítem `Tag="organize"` (rosa, después de Convertir formatos) + case en `MainWindow.xaml.cs`.
4. **Docs** — `AGENTS.md` (fila de la tabla de features, árbol de estructura + `AudioPlayerBar`, línea del diagrama de arquitectura, color `#E84393`, fila de límites, nueva sección **"Organizar (detalle)"**); `feature_list.json` entrada `#54 organizer_page` con status **`in_progress`** (regla `require_build_to_close`: falta build verificado); esta bitácora.

### Notas / pendiente
- **No se compiló** (build no autorizado en esta sesión): falta `dotnet build -c Debug -p:Platform=x64` para cerrar `#54` (posibles puntos a vigilar en el primer build: handlers de XAML, `DragItemsStartingEventArgs`/`MenuFlyout` en WinUI, `x:Bind Mode=OneWay` en los slots).
- Prueba manual pendiente: carpeta de audio → paginar → reproducir → arrastrar a un slot → clic derecho → deshacer → reiniciar app y verificar persistencia de carpetas.

---

## 2026-10-12 — Organizar: fix de compilación + fix de layout (lista/reproductor invisibles) + 7 slots centrados + clic en fila reproduce

**Agente:** opencode (mimo-v2.6-flash-free)

### Feedback del usuario (3 bugs tras probar la app)
1. "Cargué unas canciones y no puedo visualizar las canciones ni el reproductor."
2. "Al dar click en una canción debería reproducirse."
3. "En las carpetas destino debe ser el máximo 7, centradas para que se vea bien."

### Cambios realizados
1. **Fix de compilación** — `using Remove_Top.Helpers;` añadido a `FolderSlotsStore.cs` y `OrganizerPage.Slots.cs` (error "El nombre 'AppLimits' no existe en el contexto actual" reportado por el usuario).
2. **Fix de layout (bug 1)** — reescrito `OrganizerPage.xaml` con el patrón de TODAS las demás páginas: Grid raíz (cabecera `Auto` + **`ScrollViewer Grid.Row="1"`** con `StackPanel Spacing="12"`). Antes la lista era la fila `*` de un Grid sin scroll: con la ventana pequeña, las filas fijas (cabecera+origen+slots) consumían todo y la fila `*` colapsaba a 0 px → lista invisible (el reproductor no se veía porque solo aparece al reproducir). Ahora todo el contenido (reproductor, origen, lista, slots) vive dentro del scroll, tarjetas en alto natural; el estado vacío ganó `MinHeight="140"`.
3. **Clic en fila reproduce (bug 2)** — `SongListView` con `IsItemClickEnabled="True"` + `ItemClick="SongList_ItemClick"` → `PlaySongAsync(SongItem)` (compartido con el ▶ de la fila, refactor de `PlaySong_Click`; los botones internos se tragan el `ItemClick`, sin doble disparo). Tras `PlayAtAsync` OK se hace `PlayerBar.StartBringIntoView()`.
4. **7 slots centrados (bug 3)** — `AppLimits.OrganizerMaxFolderSlots` **10 → 7**; `ItemsControl` de slots con `HorizontalAlignment="Center"`, ancho de slot 150 → 130 px (7×130 + 6×10 = 970 px, cabe centrado); texto `MaxWidth` 110. `FolderSlotsStore.Load` ya es tolerante: lee las primeras 7 posiciones de un JSON de 10 de versiones previas.
5. **Verificación estática** — script `check_organizer.py` (XML bien formado, llaves balanceadas, 16 handlers XAML implementados incl. `SongList_ItemClick`, `x:Name`↔CS, `x:Bind`↔modelos): **ALL OK**. Regex del script corregido (falso positivo `IsItemClickEnabled="True"` → `(?<!\w)` + alt `ItemClick`).
6. **Docs** — `AGENTS.md` (fila de features y sección "Organizar (detalle)": 7 slots centrados, ScrollViewer, clic-en-fila reproduce, tolerancia del store a JSON de 10); pendiente `feature_list.json` #54.

### Notas / pendiente
- **No se compiló** (build no autorizado en esta sesión): el usuario debe recompilar (F5 / `-p:Platform=x64`) y verificar: lista visible, clic en fila → suena el reproductor (se despliega arriba y hace scroll a él), 7 slots centrados, drag a slot → mover, clic derecho → deshacer.


---

## 2026-10-12 — Organizar: seek ágil + confirmación de borrado + TeachingTip de estados (colores, arriba-derecha, 2 s) + pulido de UI

**Agente:** opencode (mimo-v2.6-flash-free)

### Feedback del usuario (iterativo, varios turnos)
1. "adelantar/buscador va lento" (seek) → luego: "revisa el popup de borrar, dame opciones de popups nativos porque este ocupa espacio y solo debe verse 2 s".
2. Errores de compilación sucesivos del TeachingTip (UWP vs WinUI 3): Colors, Placement, IsButtonCloseEnabled, Severity/TeachingTipSeverity, Symbol ambiguo, Icon.
3. "coloca color verde si se borro bien, ponle borde si es posible, primero verifica si se puede".
4. "toast arriba a la derecha, quita el icono de cancion del reproductor, en las canciones ponle borde fino tipo cajita, hazlo más pequeño y documenta".

### Cambios realizados
1. **Seek ágil** — `AudioPreviewPlayer`: `WaveOutEvent { DesiredLatency=100, NumberOfBuffers=3 }` (antes default 300 ms → audio nuevo en ~50 ms). `AudioPlayerBar`: modo scrub — `_isScrubbing` con PointerPressed/Released/CaptureLost; durante el arrastre SOLO se previsualiza el reloj, `FinishScrub` hace UN `SeekTo` al soltar (antes decenas de seeks de Media Foundation por segundo en el hilo UI). Beneficia también a los previews de Duplicados/Convertir/Normalizar (comparten el motor).
2. **Confirmación de borrado** — parcial nuevo `OrganizerPage.Delete.cs`: Flyout anclado al ✕ ("¿Borrar «nombre»?" [Borrar rojo] [Cancelar]) con **cierre automático a 2 s = cancelar**; `_deleteFlyout`/`_deleteConfirmTimer` en el principal; `Page_Unloaded` lo cierra. Fix compilación: `Windows.UI.Colors.White` → `Microsoft.UI.Colors.White`.
3. **InfoBar → TeachingTip de estados** — eliminado `StatusInfoBar` de la cabecera (ocupaba espacio y se quedaba abierto). `ShowStatus` pinta `TeachingTip` `StatusTip`: **TopRight** (`PreferredPlacement` en **code-behind** — el parser XAML rechaza `TopEdgeAlignedRight` y el nombre WinUI 3 real es `TopRight`, no el UWP), `TailVisibility=Collapsed`, light-dismiss, **cierre solo a 2 s** (`_statusTimer`, reinicia si llega otro estado), compacto **`MaxWidth=260` `FontSize=12`**. Lecciones de API WinUI 3 (verificadas contra doc + `generic.xaml` del SDK 2.2.1): TeachingTip **NO** tiene `Severity`/`Icon`/`Placement`/`IsButtonCloseEnabled`/`ShowCloseButton` (son UWP/InfoBar) — sí tiene `IconSource`, `PreferredPlacement` y (heredados de Control) `Background`/`BorderBrush`/`BorderThickness`. Los Setters del style mapean esos brushes, por lo que **un valor local pisa al style** (verificado: `DefaultTeachingTipStyle`). Ambigüedad `Symbol`: `FluentIcons.Common.Symbol` vs `Microsoft.UI.Xaml.Controls.Symbol` → prefijo unicode en el título (✓/⚠/✕/ⓘ) en vez de icono.
4. **Color por severidad** (fondo oscuro + borde 2 px, paleta del repo): éxito `#1E3A24`+`#70AD47`, error `#3A1E1E`+`#E74C3C`, aviso `#3A2E1A`+`#E67E22`, info `#1E2A3A`+`#5B9BD5`; helper `ColorFromArgb`. Las ~13 llamadas a `ShowStatus` no se tocaron.
5. **Pulido UI** — icono `MusicNote2` (`TrackIcon`) eliminado del reproductor (`SetAccentColor` queda vacío por compatibilidad); filas de la lista envueltas en **Border cajita** (1 px, `CornerRadius=6`, fondo sutil, margen 2 px).
6. **Verificación** — `check_organizer.py` ALL OK en cada ronda (corregido para no marcar `{x:Bind SongsCard}` como binding de modelo: es element-reference y se excluye si está en `x:Name`).
7. **Docs** — este apunte; `AGENTS.md` (fila de la tabla + sección "Organizar (detalle)": seek ágil, cajitas, confirmación Flyout, TeachingTip con color/TopRight/2 s/lecciones de API, riel derecho 300 px con 7 slots verticales y resaltado rosa, AudioPlayerBar sin onda/icono) y árbol de estructura; `feature_list.json` #54 (criterios 7/9/13 actualizados + 14-16 nuevos).

### Notas / pendiente
- Compilado por el usuario (F5) entre turnos: varios errores de API WinUI 3 resueltos en caliente (ver lecciones arriba).
- Pendiente de prueba manual: toast verde arriba-derecha 2 s al borrar, confirmación Flyout con auto-cancel, seek al soltar, filas-tipo-cajita, player sin icono.

---

## 2026-10-12 — Organizar: fix paginación/avanzo + renombrar con clic derecho (popup velo+tarjeta)

**Agente:** opencode (mimo-v2.6-flash-free)

### Feedback del usuario
1. "ok corrige" (los 3 hallazgos de la revisión: paginación tras cambio de pista, `_playingPath` huérfano, docs desfasadas).
2. Nueva funcionalidad: clic derecho en una canción → opción **"Renombrar"** → popup "manteniendo la línea de la aplicación" (velo + tarjeta con rebote, acento rosa) donde se muestra/edita el nombre y **Guardar lo aplica directamente en el archivo** (solo si hubo cambio).

### Fixes
1. **Paginación tras cambiar de pista** — `PlayerBar_TrackIndexChanged` ahora llama `UpdateUi()` después de `RebuildPageItems()`: antes, si el avance automático (o Siguiente/Anterior) caía en otra página, ◀/▶ conservaban el estado viejo (con la página 0 activa, Prev quedaba deshabilitado y no se podía volver atrás).
2. **`_playingPath` huérfano** — al borrar (`DeleteSongAsync`) o mover (`MoveToSlotAsync`) la pista que estaba sonando, junto al `StopAndClose()` ahora se limpia `_playingPath = ""`, para que la selección/resaltado no apunte a una canción que ya no existe.
3. **Docs** — `AGENTS.md` (tabla + árbol + detalle: reproductor "visible mientras haya canciones" en vez de "se despliega al reproducir"; nuevo bullet "Renombrar (clic derecho)"; `UpdateUi` en TrackIndexChanged) y `feature_list.json` #54 (descripción reescrita, criterio 7 corregido + 4 criterios nuevos: menú/popup, guardado en disco con fix exFAT, historial actualizado, paginación refrescada).

### Nueva funcionalidad: renombrar con clic derecho
1. **UI** — `SongList_ItemRightTapped` (nuevo handler en el ListView) sube por la visual tree hasta el `DataContext` `SongItem` y abre un `MenuFlyout` con **"Renombrar"** → popup `RenamePopupOverlay`/`RenamePopupCard` (Border velo `#66000000` + tarjeta con `BounceEase` vía `RenamePopupShowStoryboard` en `Page.Resources`, **mismo patrón que Descargas/Cuenta**: borde/botón sólido rosa `#E84393`, icono `Rename` — se descartó `TextEdit` por no estar verificado en el paquete FluentIcons). El TextBox edita solo la **base** del nombre; la **extensión se muestra fija** al lado (nunca se rompe). Enter guarda, Escape o el velo cancelan (el Tapped de la tarjeta se traga con `e.Handled`, solo el velo cierra). Ayuda de la lista actualizada: "clic derecho = renombrar".
2. **Validación** — nombre vacío, caracteres inválidos (`Path.GetInvalidFileNameChars`), colisión "ya existe" (el servicio la resuelve con `OrdinalIgnoreCase`, así un rename **solo-de-case** NO se marca como conflicto), sin cambio (ni de case) → solo cierra.
3. **Disco** — `OrganizerService.RenameAsync(sourceFile, newNameWithExt)` + `RenameOpResult(Success, NewPath, Error)`: valida existencia/colisión, `EnsureWritable` y ejecuta **`MoveRespectingCase`** (privado, copia del fix de `QuickRenamer`: si destino == origen salvo mayúsculas, rename en dos pasos vía `.onedj-rename-<GUID>.tmp` con rollback mejor-esfuerzo — en exFAT/FAT `File.Move` no cambia el case y devuelve éxito). Libera el player si el archivo estaba sonando.
4. **Consistencia** — al guardar: `_songs[idx] = newPath`, **`MoveJournal.RenameFile(oldPath, newPath)`** (nuevo: recorre TODOS los slots y actualiza `CurrentPath` con `with`, para que el "deshacer" siga encontrando el archivo), `SyncPlaylist` + `RebuildPageItems` + toast "Renombrada" y `HideRenamePopup`.
5. **Archivos** — nuevo parcial `OrganizerPage.Rename.cs` (~170 líneas); cambios en `OrganizerPage.xaml` (ItemRightTapped, Page.Resources storyboard, popup, ayuda), `OrganizerService.cs` (RenameAsync + RenameOpResult + MoveRespectingCase), `MoveJournal.cs` (RenameFile), más los 2 fixes en los parciales principal/Delete/Slots.

### Notas / pendiente
- **Fix compilación (turno siguiente)**: `Unknown member 'ItemRightTapped' on element 'ListView'` — `ItemRightTapped` **no existe en el `ListView` de WinUI 3** (es de UWP/ListViewBase-UWP). Fix: usar el evento **`RightTapped`** del `ListView` (sí existe) y resolver el `SongItem` en code-behind subiendo por la visual tree desde `e.OriginalSource` (`FindSongItem`), que ya era el mecanismo del handler. Lección para el resto del repo: para menús contextuales en listas WinUI 3 usar `RightTapped`, no `ItemRightTapped`.
- **No se compiló antes del fix del usuario** (AGENTS: builds solo con pedido explícito; el usuario verifica con F5 y reportó el error).
- Pendiente de prueba manual: F5 → clic derecho → Renombrar → guardar (incluido rename solo-de-case si hay disco exFAT), Enter/Escape, historial "deshacer" tras renombrar un archivo movido, y los fixes de paginación/_playingPath.

---

## 2026-10-13 — Organizar: iconos en toasts + play/pausa por fila + Origen recursivo; hint de origen oculto al cargar; Etiquetas/Duplicados tras terminar; badge y fix de carrera en Edición Rápida; release v0.4.2

**Agente:** opencode (mimo-v2.6-flash-free)

### Ronda de correcciones (peticiones del usuario del turno)
1. **Organizar — A: toast con icono por acción** — `ShowStatus(InfoBarSeverity, título, mensaje, glyph)` con **`FontIconSource`** (el enum `Symbol` no tiene `Warning`/`Info` ni `MoveFolder`: el miembro es `MoveToFolder`). Glifos Segoe Fluent **verificados por la doc de Microsoft**: severidad ✓ `E73E` / ✕ `E711` / ⚠ `E7BA` / ⓘ `E946`; acciones mover `E8DE`, papelera `E74D`, renombrar `E8AC`, deshacer `E7A7`, carpeta `E8B7`. StatusTip `FontSize` 12 → 11.
2. **Organizar — B: mensajes genéricos** — títulos/mensajes de los ~13 call sites (Slots/Delete/Rename) sin nombres de archivo (el nombre solo queda en la confirmación de borrado "¿Borrar «nombre»?").
3. **Organizar — C: play/pausa por fila** — `SongItem.IsPlaying` INPC + `PlayIconVisibility`/`PauseIconVisibility` superpuestos en el template (`x:Bind OneWay`); clic en la fila que YA suena alterna play/pausa (`PlaySongAsync` → `TogglePlayPause()` nuevo del `AudioPlayerBar`); `AudioPlayerBar` expone evento `PlaybackStateChanged` (guard `_lastPlaying` en `UpdateUi` para evitar scroll fantasma) y `Stop_Click` ahora refresca el estado. **Fix del "salto"**: `TrackIndexChanged` pinta la fila nueva con `RefreshPlayingUi()` (ItemsSource in-place en la misma página) en vez de reconstruir la lista.
4. **Organizar — Origen recursivo** — `OrganizerPage.xaml` `ScanRecursive="True"` (incluye subcarpetas; tope sigue en `AppLimits.OrganizerMaxFilesToScan = 1.000`).
5. **`FileSourceControl` — `HideDropHintWhenLoaded`** — DP bool **activo por defecto en todas las páginas**: la pista "Arrastra aquí..." de la tarjeta Origen se oculta al cargar archivos (`HasFiles` en `UpdateState`/`ApplyDropHint`) y vuelve con "Limpiar"/reset. Afecta a Renombrar Masivo, Edición Rápida, Stems, Organizar… **`TagSourceControl` (Etiquetas) NO se tocó** (decisión explícita del usuario: "esa no la toques"). El atributo `HideDropHintWhenLoaded="True"` que se puso puntual en Organizer se quitó (ahora es default global).
6. **Etiquetas — tras terminar** — `TagRemovalPage`: al finalizar eliminar/reemplazar con éxito se oculta `ActionsTabView` (origen + análisis + tarjeta de acción); solo quedan progreso, resultados y **"Limpiar"** que ahora lleva **icono de escoba** (`UiHelpers.Content(Icon.Broom, "Limpiar", ...)`); `ResetAll` restaura las pestañas.
7. **Duplicados — tras eliminar** — `DuplicateRemovalPage`: borders con `x:Name="SourceSection"`/`"ScanSection"`; tras eliminación exitosa se ocultan ambos (+ TabView) y solo quedan resultados, premium (si el escaneo se truncó) y "Limpiar"; `ResetResults()` (Limpiar o carpeta nueva) los restaura. Cancelación de confirmación no oculta nada (patrón de Etiquetas: limpiar antes de subir otra carpeta).
8. **Edición Rápida — badge + scroll + fix de carrera** — badge **"✓ Cambios aplicados"** (verde; ámbar "Cancelado" si se interrumpe), `ResultSection.StartBringIntoView()` en éxito y cancelado, y **fix de carrera en el `finally` de `StartButton_Click`**: `Source.SetEnabled(true)` se ejecuta ANTES de bajar `_isProcessing` — su `StateChanged` llega al guard de procesando y colapsaba la tarjeta de resultados recién mostrada (el "✓" desaparecía en el mismo frame).
9. **Renombrar Masivo — revisión sin cambio** — los patrones ya se aplican con `StringComparison.OrdinalIgnoreCase` (verificado: "DJ" elimina "dj"; "dj" junto a "DJ" cargado se rechaza como duplicado). Solo se documentó.

### Notas / pendiente
- **Compilación**: AGENTS permite build solo con pedido explícito; la ronda se verificó por estático (XML bien formado, greps de handlers/DPs). Esta misma orden de release ("sube la versión… no olvides el ejecutable") autoriza `publish.ps1`.
- **Lección**: escapes `\u2713` literales en la fuente C# rompen el `oldString` del tool de edición (la tabla del char no la convierte en terminal) — usar subcadenas que no incluyan el escape.
- Pendiente de prueba manual: F5 → Organizar (recursivo, play/pausa por fila, toast con icono), Etiquetas/Duplicados (tras terminar/eliminar solo resultados + "Limpiar" y restauración), Edición Rápida (badge "✓ Cambios aplicados" visible tras aplicar).


---

## 2026-10-27 — Stems: optimización mayor (single-file htdemucs, 1 sesión, 1 canción)

**Agente:** opencode (mimo-v2.6-flash-free)

### Contexto
El usuario reportó que la Extracción de Stems "casi rompe la laptop": consumo de RAM/VRAM/CPU excesivo. Investigación + decisión del usuario: modelo **single-file htdemucs** (fp16) + **1 canción a la vez** + **solo Voz por defecto**.

### Problemas detectados (código anterior)
1. **Bag de 4 especialistas FT** (`htdemucs_ft_*.onnx`, 4×316 MB = 1.26 GB): hasta 4 `InferenceSession` simultáneas en el singleton `App.VocalSeparator` **sin nunca liberar** → 1.5–2.5 GB residentes (en iGPU, VRAM compartida agotada).
2. **Memoria de audio**: `List<float>` + copia intercalada + `mix[2]` + buffers `outL/outR` de los 4 stems completos ≈ **~700 MB** por canción de 5 min, con el `MediaFoundationReader` bloqueado durante todo el procesamiento.
3. **CPU**: `IntraOpNumThreads = ProcessorCount` (todos los cores al 100 %), prioridad normal → sistema inutilizable durante minutos.
4. **4 inferencias por chunk** (1 por especialista) en vez de 1 pasada.

### Cambios aplicados
- **`ModelDownloader.cs` (reescrito)**: modelo único `htdemucs_fp16weights.onnx` (166 MB, `StemSplitio/htdemucs-onnx`, misma velocidad/RAM de runtime que fp32); descarga a `.tmp` + rename (evita modelo a medias); `MinValidSize = 50 MB`; **`CleanupLegacyModels()`** borra el bag FT anterior (~1.26 GB liberados); se llama en el init de la página y tras descargar.
- **`VocalSeparator.cs` (reescrito)**: **1 sola sesión** (`_session`, no dict de 4); `EnsureModelLoadedAsync()` (antes `EnsureStemsLoadedAsync`); **`UnloadModel()`** libera la sesión; por chunk **una sola inferencia** → filas del tensor `[1,4,2,N]` de los stems seleccionados; **deinterleave directo** al leer (sin copia intercalada, con `ArrayPool` y capacidad estimada por `TotalTime`); reader se libera tras leer; `left/right = null` tras OLA; cada `outL/outR` se libera al escribir su WAV; **CPU fallback con `max(1, ProcessorCount−2)` hilos**; **prioridad `BelowNormal`** durante `ProcessFilesAsync` (restaura en `finally`); **throttle de progreso ~10/s** (antes un `Report` por stem×chunk inundaba el UI thread); `CurrentIndex` del progreso por archivo ahora 1-based.
- **`VocalRemovalPage`**: default **solo Voz** marcada (drums/bass/melody off); textos de descarga **"~166 MB"** / "1 modelo" (XAML + code-behind); **`Unloaded` → `UnloadModel()`** si no hay lote en curso — *importante*: MainWindow asigna `ContentFrame.Content` sin `Frame.Navigate`, por eso `OnNavigatedFrom` NO sirve (se probó primero y se corrigió); contador de cola 1/1 y mensaje "Se procesará 1 de N archivo(s)".
- **`AppLimits.cs`**: `VocalRemovalMaxFilesPerBatch = 1`; `VocalRemovalPageDescription` singular ("Una canción a la vez.").
- **`AGENTS.md`**: fila de Stems, stack IA, árbol del proyecto, tabla de límites.

### Verificación
- XAML bien formado (parse XML); greps de API vieja sin restos (`EnsureStemsLoadedAsync` eliminado); referencias nuevas (`EnsureModelLoadedAsync`, `UnloadModel`, `CleanupLegacyModels`) coherentes.
- **Sin build** (AGENTS: builds solo con pedido explícito).

### Pendiente de prueba manual (F5)
1. Primera ejecución: descarga ~166 MB → carpeta del modelo con `htdemucs_fp16weights.onnx`; si había `htdemucs_ft_*.onnx`, se borran.
2. Extraer solo voz de una canción → 1 sesión, CPU no al 100 %, RAM estable; salida en `OneDj_Stems`.
3. Marcar los 4 stems → una sola pasada por chunk (más rápido que antes).
4. Navegar a otra función → memoria liberada (UnloadModel en `Unloaded`).
5. Subir carpeta con varios archivos → cola muestra "Se procesará 1 de N…".

## 2026-10-28 — Normalizar: análisis en paralelo (4 decodes) + tabla con placeholders y progreso n/N

**Agente:** opencode (mimo-v2.6-flash-free)

### Contexto
El usuario reportó que al cargar más de ~5 archivos en Normalizar la preparación tardaba mucho; carpeta de prueba: `F:\Musik\bombas\Marabú` (28 MP3). Decisión del usuario: **solo acelerar la preparación (análisis)**; el procesamiento (botón Normalizar) queda secuencial.

### Problemas detectados (código anterior)
1. **`AudioNormalizer.AnalyzeFilesAsync` analizaba 1 archivo a la vez** (for + await secuencial): cada MP3 se decodificaba entero para medir el pico → 28 archivos ≈ 28 decodes en cadena (decenas de segundos, peor en discos externos como F:).
2. **La tabla no mostraba nada hasta terminar todo** (las filas se cargaban con `AddRange` al final) y la barra era **indeterminada** sin contador n/N → sensación de "congelado".

### Cambios aplicados
- **`AudioNormalizer.cs`**: `AnalyzeFilesAsync` ahora usa `Parallel.ForEachAsync` con DOP `min(ProcessorCount, 4)` (const `AnalyzeMaxParallelism = 4`); preserva el orden de filas (`results[i]` por índice); mantiene el **timeout de 20 s por archivo** (`WaitAsync`, el atascado sigue quedando en rojo sin frenar al resto) y la semántica de cancelación (lanza `OperationCanceledException`). Nuevo DTO **`AnalysisProgress { Result, Index, Completed, Total }`**; `AnalysisResult` gana `Pending` + fábrica **`Queued(filePath)`** (icono `Icon.Clock`, pico "…", tooltip "En cola…").
- **`NormalizationPage.cs`**: al cargar se **siembran placeholders** en `_analysisAll`/`_analysisResults` (la tabla se ve llena al instante); el callback de progreso reemplaza la fila por **índice global** (`seedOffset + Index`, compensa el modo append de sueltas) y actualiza la barra **determinada** + estado `Analizando n/N · archivo`; el merge final reemplaza placeholders por el array devuelto (sin duplicar en append; se quitó el `AddRange` viejo). El "x" de fila sigue deshabilitado durante el análisis (guard existente en `RemoveAnalysisItem_Click`).
- **`AGENTS.md`**: fila de Normalización actualizada.
- **`NormalizationPage` (mensajes de espera)**: al cargar muestra "Preparando tu carpeta..." (arriba) + "Estamos midiendo el nivel de audio de cada canción para calcular la normalización. Suele tardar unos segundos." (debajo de la lista, sustituido por el resumen al terminar); durante el análisis el status se actualiza a "Preparando n/N · archivo". (Los WAV truncados de cancelaciones se conservan a propósito: la validación de "ya procesado" por cabecera RIFF es una optimización correcta.)

### Verificación
- Greps: sin restos de la firma vieja (`IProgress<AnalysisResult>`); referencias nuevas coherentes (`AnalysisProgress`, `Queued`, `AnalyzeMaxParallelism`); llaves balanceadas en ambos archivos (el desbalance de paréntesis en comentarios de `AudioNormalizer.cs` ya existía en HEAD).
- **Sin build** (AGENTS: builds solo con pedido explícito).

### Pendiente de prueba manual (F5)
1. Cargar `F:\Musik\bombas\Marabú` → 28 filas placeholder (reloj) al instante, barra `n/N` y filas que se llenan conservando el orden de la carpeta.
2. Tiempo de preparación: debe bajar de decenas de segundos a pocos segundos (~3–4×).
3. Cancelar a mitad de análisis → reset limpio (botón Cancelar).
4. Soltar canciones sueltas tras una carpeta (append) → placeholders solo de las nuevas, sin duplicados.
5. Tras el análisis: play/"x" de fila, preview y botón Normalizar como antes.

## 2026-12-08 — Descargas: fix del fallo total de yt-dlp + cookies sin BOM + errores claros

### Contexto
El usuario reportó que un enlace de YouTube (`ouPr1X0UySQ`) fallaba. En `crash.log` **todas** las descargas fallaban con `ERROR: cannot access local variable 'new_player_ytcfg' where it is not associated with a value`.

### Causa raíz (reproducida con el Python embebido)
1. **Bug interno de yt-dlp**: la cadena principal `web,web_embedded,tv,web_safari,mweb` procesa `web` primero (que es el cliente de la página) y deja `new_player_ytcfg` sin asignar → `UnboundLocalError` en `_video.py:3124`. Afectaba a **cualquier** enlace, con o sin sesión.
2. **Cookies rechazadas**: `youtube_cookies.txt` se escribía con `Encoding.UTF8` (con **BOM**); yt-dlp respondía `does not look like a Netscape format cookies file` y nunca usaba la sesión del usuario.
3. **Bytecode viejo**: el runtime reportaba `yt-dlp 2026.08.19` aunque el wheel instalado era `2026.12.06` (el `.pyc` de `version.py` seguía "válido" por el mtime fijo de los wheels).

### Cambios aplicados
- **`YtDlpService.PrimaryClientChain`** → `"default"` (conjunto que elige yt-dlp): evita el `UnboundLocalError` y descarga bien con PO tokens + cookies. Fallbacks (`tv,web_safari,mweb` → `android`) intactos.
- **`YouTubeSession.ExportCookiesAsync`**: escribe el cookies.txt con `new UTF8Encoding(false)` (sin BOM). **`HasFreshCookies`** migra automáticamente el archivo viejo con BOM (conserva la fecha).
- **`ToolManager`**: tras instalar/actualizar un wheel purga `__pycache__` del paquete una vez por versión (sello `*.pycache.stamp`), evitando la versión mezclada de yt-dlp.
- **`DownloadErrorText`**: nuevos mensajes claros para el `UnboundLocalError` ("YouTube cambió la forma de entregar el audio…"), cookies ilegibles ("Vuelve a conectar tu cuenta…") y "page needs to be reloaded" (transitorio).

### Verificación (manual, con el Python embebido)
- Cadena `web,...` → `UnboundLocalError` (reproducido).
- Cadena `default` + cookies sin BOM + PO http → descarga y convierte a WAV correctamente (probado 3 veces).
- `default` anónimo → descarga correctamente (con bot-check intermitente de YouTube).

### Pendiente de prueba manual (F5)
1. Descargar el enlace reportado y otro cualquiera → deben completar.
2. Si había sesión de YouTube, ya no debe pedir re-login por el BOM (el archivo se migra solo).
3. Forzar un fallo (URL inválida) → mensaje claro en la fila.

## 2026-12-08 — Organizar: mover varias canciones de una vez (selección múltiple + lote)

### Contexto
El usuario reportó que con ~100 canciones mover de forma rápida era lento: la lista estaba en `SelectionMode="Single"` y solo se arrastraba **una** canción por operación (`List_DragItemsStarting` usaba `e.Items[0]`), con un repintado completo de la lista por cada movimiento.

### Cambios aplicados
- **`OrganizerPage.xaml`**: `SongListView` pasa a `SelectionMode="Extended"` (Ctrl/Shift). Hint actualizado.
- **`OrganizerPage.xaml.cs`**: `List_DragItemsStarting` comparte TODAS las rutas arrastradas (una por línea); `SongList_ItemClick` no reproduce cuando hay selección múltiple (`SelectedItems.Count > 1`).
- **`OrganizerPage.Slots.cs`**: `MoveToSlotAsync` acepta texto multi-línea, filtra a la lista actual/evita el mismo destino y llama al lote; registra cada movimiento en `MoveJournal`, quita las movidas de `_songs` y hace **un solo** `RebuildPageItems`. Muestra "Moviendo n/N…" en el contador (con corte antes de repintar).
- **`OrganizerService.cs`**: nuevo `MoveManyAsync` (valida el lote: existencia, mismo destino, colisiones con la carpeta y nombres repetidos dentro del lote) y ejecuta con `Parallel.ForEachAsync` DOP `min(ProcessorCount, 4)`; nuevo `MoveOutcome`. Se extrajo `MoveCore` (mismo volumen `File.Move`; entre volúmenes copia+borrado con rollback) reutilizado por `MoveAsync`.

### Por qué es rápido
- Mover N canciones es **una** operación de UI (un arrastre) en vez de N.
- Mismo volumen: `File.Move` es un renombre (instantáneo); antes ya lo era, pero se pagaba el arrastre/repintado por canción.
- Entre volúmenes: hasta 4 copias concurrentes y un único repintado.

### Verificación
- Revisión de firmas y `using`s (Linq/Threading.Tasks presentes); sin build (AGENTS: builds solo con pedido explícito).
- Pendiente de prueba manual (F5): cargar una carpeta con ~100 canciones, seleccionar varias (Ctrl/Shift) y arrastrarlas a un slot; verificar que se mueven todas, que el historial permite deshacer y que Ctrl/Shift no inicia reproducción.

---

## 2026-12-13 — Renombrado Masivo y Edición Rápida (patrones 50, separadores, X/arrastre y deshacer general)

### Contexto
Ajustes pedidos por el dueño en dos funcionalidades: subir el tope de patrones del Renombrado Masivo y mejorar la limpieza de separadores; y en Edición Rápida quitar el reordenador de partes (nadie lo usaba), reemplazar el check de guía por una "x" para quitar filas, permitir reordenar arrastrando el icono y recuperar un "Deshacer" que sirva para toda la funcionalidad (herramientas y edición manual).

### Cambios aplicados
- **Renombrado Masivo**
  - `AppLimits.BatchRenameMaxPatterns`: **35 → 50** (la UI y el aviso se generan desde ahí).
  - Check **"Convertir guiones (_ -) en espacios"** (activo por defecto): `FileRenamer` gana `replaceSeparatorsWithSpace`; los patrones que son solo separadores no se borran y todo `_`/`-` se vuelve espacio antes de colapsar. `Hola_mi_amor` → `Hola mi amor` (antes `Holamiamor`).
  - Popup **"Patrón duplicado"** (velo + tarjeta con `BounceEase`) al intentar agregar un patrón existente (comparación con `AccentFolder.AreEquivalent`). La sugerencia IA sigue agregando en lote sin popup.
- **Edición Rápida**
  - Eliminado el reordenador de partes: se quitaron la sección/botón/chips/guía y se borraron `NamePartReorderer.cs` y `ChipBackgroundConverter.cs`; se quitó `IsGuide` del modelo.
  - El check de guía se reemplazó por una **"x"** pequeña (icono `Dismiss`, naranja `#E67E22`) que quita la canción de la lista sin tocar el disco.
  - **Reordenar por arrastre**: el icono de documento va dentro de `DragHandleGrid` (deriva de `Grid`, cursor de mano); la lista usa `CanReorderItems`/`CanDragItems`/`AllowDrop`.
  - Menú de caso ampliado: **"Quitar prefijo numérico (1-100)"** (`15-113 …` → `113 …`, `05-107 …` → `107 …`) y **"Enumerar canciones (01, 02...)"** (antepone `01 - `, `02 - `… según la posición, sin apilar).
  - **Deshacer general** (`UndoButton`): pila de snapshots (máx. 100) que revierte el último cambio de cualquier herramienta y **también las ediciones manuales** (captura en `GotFocus`, apila en el primer `TextChanged`; `_suppressUndo` ignora cambios programáticos). Se limpia al recargar/limpiar/aplicar.

### Verificación
- `AGENTS.md` actualizado (filas, detalle, árbol, tabla de límites).
- Sin build (AGENTS: builds solo con pedido explícito). Pendiente de prueba manual (F5):
  1. Renombrar masivo con `_`/`-` y el check activo/apagado.
  2. Agregar un patrón repetido → popup.
  3. Edición Rápida: "x" por fila, arrastrar el icono para reordenar, quitar prefijo/enumerar y Deshacer tras una edición manual.
