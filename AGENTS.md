# Remove-Top — One Dj App

> **Nota para agentes:** Antes de comenzar cualquier tarea, sigue la **Receta de arranque** (al final de este archivo): cola de `progress/history.md` (bitácora de sesiones anteriores) + lectura directa del código con `grep`/`read` por rangos. El estado de features está en `progress/feature_list.json`, pero consultralo de forma puntual (snippet con `python3 -c`), **nunca lo volqués entero** al contexto.
>
> **IMPORTANTE:**
> - NO actualices el repositorio (git push) a menos que el usuario te lo solicite explícitamente.
> - NO hagas builds (`dotnet build`), publicaciones (`dotnet publish`), ni empaquetado (`vpk pack`) a menos que el usuario te lo pida directamente.
> - NO subas releases a GitHub (`vpk upload github`) a menos que el usuario te lo solicite explícitamente.
> - Solo haz commit y push cuando el usuario lo pida directamente.
> - Estas acciones (build, publish, upload, push) NUNCA deben ser parte de un plan; solo ejecútalas cuando el usuario lo ordene.

## Descripción

Aplicación WinUI 3 (Windows App SDK) para procesamiento de audio.

### Funcionalidades

| Módulo | Descripción |
|--------|-------------|
| **Normalización** (`NormalizationPage`) | Ajusta el nivel de pico de archivos de audio a un dBFS objetivo usando NAudio y exporta a WAV en subcarpeta `OneDj_Normalized`. Sobre el audio ya normalizado aplica una **masterización con 3 perfiles de intensidad** (selector en la página): `Ligera` (cadena original por pico, conserva dinámica), `Hard Limiter` (motor pro: compresor enlazado + soft clipper + limitador true-peak con lookahead, ganancia por sonoridad a **−10 LUFS**, techo **−1.0 dBTP**) y `Comercial EDM` (más denso: **−8.5 LUFS**, techo −1.0 dBTP). Los 3 comparten el front-end (DC blocker → HPF 30 Hz → EQ) + excitador armónico + **transient shaper y compresión paralela con tuning DINÁMICO por canción** (`MasteringTuner`: cresta/graves/densidad de golpes → fuerza del golpe, cola y cuerpo; métricas medidas en la lectura de entrada sin decode extra). Al terminar cada resultado muestra **Pico y LUFS reales** medidos en el archivo de salida **+ los valores dinámicos aplicados** (`golpe +X dB · cuerpo Y%`); las métricas completas van a `crash.log` (`App.Log` "Normalize"). Al finalizar, corrige la ortografía de los nombres de salida (tildes) con un diccionario local (`SpanishNameCorrector`). Límite gratuito PUBLICADO de **50 archivos** (`AppLimits.NormalizationFreeLimitDisplay`, solo texto); el límite REAL de escaneo es de **1.000 archivos** (`AppLimits.NormalizationMaxFilesToScan`). El texto del aviso de límite (badge "Versión Gratuita" + línea compacta en letra 11) se monta en runtime desde `AppLimits`. **Arrastre nativo propio** (sin `DropTargetControl`/`FileSourceControl`, que colgaban al analizar): una sola carpeta sigue el camino manual idéntico; las canciones sueltas se **acumulan hasta 50** con análisis incremental solo de las nuevas; overlay local "Suelta para cargar". Cada fila del análisis tiene **play** (mini reproductor `AudioPreview`: onda + Play/Pausa/Stop + scrub, con iconos inicializados en el constructor para que Stop siempre sea visible) y **"x"** (`DismissCircle`) que quita la canción para que no se normalice (Normalizar procesa la lista mostrada). Análisis **en paralelo** (hasta 4 decodes simultáneos, orden de filas preservado) con **timeout de 20 s** por archivo (el atascado queda en rojo como omitido sin frenar al resto). La tabla se siembra al instante con placeholders (reloj "En cola...") que cada resultado va reemplazando, con barra **determinada n/N** y mensajes de espera ("Preparando tu carpeta..." + explicación debajo de la lista mientras analiza; antes: análisis secuencial, filas solo al final y barra indeterminada). Filas fallidas con "—" + tooltip del motivo. Omite los que ya tienen una salida procesada válida (firma RIFF/WAVE) — reconoce tanto el nombre original como el corregido. Muestra un loader (`ProgressRing`) durante el procesamiento y, al terminar, el estado "Completado" con icono de estado (check verde si todo salió bien, advertencia ámbar si hubo errores). Siempre quedan las acciones finales (`EndActionsSection`, patrón Descargas/Stems): **"Abrir ubicación"** (botón fantasma, abre `OneDj_Normalized` en el Explorador; también se ofrece al cancelar si ya hay salidas) + **"Limpiar"** (sólido, solo si todo salió bien) que borra los resultados y resetea la página. |
| **Renombrado Masivo** (`BatchRenamePage`) | Elimina texto específico de los nombres de archivos en una carpeta (audio, video, imagen, documentos). Opera directamente sobre los archivos originales. El escaneo es **recursivo (incluye subcarpetas)** con **máximo 1.000 archivos por ejecución** (`AppLimits.BatchRenameMaxFilesToScan`). Persiste hasta **50 patrones** (`AppLimits.BatchRenameMaxPatterns`) en `%LOCALAPPDATA%\Remove_Top\patterns.json`. Etiqueta "Versión Gratuita" (badge verde) junto a los mensajes de límite (patrones y archivos, generados desde `AppLimits`). Si el escaneo se truncó y el renombrado terminó, aparece la **tarjeta premium** ("Adquiere la versión premium", mismo patrón que DuplicateRemoval). Botón **"Limpiar"** al final: resetea ruta, resultados, vista previa, progreso y sugerencias IA **conservando los patrones**. Botón **"Cancelar"** centrado debajo del botón principal para resetear la página en cualquier momento. Los patrones se aplican **sin distinguir mayúsculas ni acentos** (`AccentFolder`: fold FormD + minúsculas en detección, borrado y anti-duplicado; verificado: "DJ" elimina también "dj"/"Dj", "CANCION" elimina "canción" y añadir "cancion" con "canción" cargado se rechaza como duplicado). Al agregar, el patrón se limpia con Trim + colapso de espacios internos (`CleanPattern`); `LoadPatterns` limpia también los patrones heredados del JSON. Al intentar agregar un patrón repetido se muestra un **popup "Patrón duplicado"** (velo + tarjeta con rebote, borde verde). Un check **"Convertir guiones (_ -) en espacios"** (activo por defecto) hace que los guiones bajos y medios se conviertan en espacio en vez de eliminarse (p. ej. `Hola_mi_amor` → `Hola mi amor`, no `Holamiamor`); con el check apagado se conserva el borrado directo. |
| **Edición Rápida** (`QuickRenamePage`) | Lista los `.mp3`/`.wav` de la carpeta (recursivo, incluye subcarpetas) y permite editar cada nombre en una caja de texto inline (nombre completo, incluida la extensión). Aplica los cambios con `File.Move` directamente sobre los originales. Tope de **1.000 archivos** (`AppLimits.QuickRenameMaxFilesToScan`, solo los primeros N). Badge **"Versión Gratuita"** + mensaje de límite junto a la carpeta de origen (generado desde `AppLimits.QuickRenameLimitMessage`). Marca `www.top-remix.com` centrada en la línea "Origen" del control de origen (`FileSourceControl.ShowBrandSite`, opt-in solo en esta página). Si la carpeta trae más de 1000, el contador avisa "(mostrando los primeros 1000 de N)". Limpia el atributo de solo lectura antes de renombrar y distingue errores ("ya existe" vs "en uso"). Los renombres **solo-de-case** (destino = origen salvo mayúsculas) usan `MoveRespectingCase`: rename en dos pasos vía un temporal con GUID, porque en **exFAT/FAT** `File.Move` Silenciosamente **no** cambia el case y aun así devuelve éxito (bug del driver Windows; NTFS sí lo hace directo) — fix del reporte de la carpeta `F:\...\MUJERES` (exFAT) donde la preview cambiaba pero el disco no. Botón de acción **"Aplicar cambios (N)"** sólido + botón fantasma **"Limpiar"** (`CleanButton`) en la parte baja justo encima de Aplicar (visible tras aplicar, resetea ruta, lista y resultado). Al terminar muestra el badge **"✓ Cambios aplicados"** (verde; ámbar "Cancelado" si se interrumpe) + resumen "Se cambiaron N de M archivo(s)" + **lista de éxitos** (`viejo → nuevo`, capada a 20 + "y N más", espejo de la lista de errores) y baja la vista a la **tarjeta de resultados** (`ResultSection.StartBringIntoView`). **Fix**: en el `finally`, `Source.SetEnabled(true)` se ejecuta ANTES de bajar `_isProcessing` — su `StateChanged` llega al guard de procesando y NO colapsa la tarjeta recién mostrada (antes el "✓" desaparecía en el mismo frame). Botón **"Recargar"** (`RefreshButton`, icono `ArrowClockwise`) junto a "Restaurar originales": relee del disco los archivos cargados conservando ediciones pendientes y suelta filas sin archivo (avisa cuántos). Botón **"+ Patrón"** (`AddPatternButton`, icono `Add`): popup (velo + tarjeta con `BounceEase`) con input de texto (máx. 15, `AppLimits.QuickRenameMaxPatternLength`) + posición Inicio/Centro/Final + vista previa con la guía; el centro se inserta solo entre palabras (`PatternInserter`, 0-1 palabras equivale al final); al aceptar pre-llena la lista y "Aplicar cambios" lo hace definitivo. Sin barra de progreso. **Menú de caso** (`CaseButton`, DropDownButton compacto con icono `TextChangeCase`): `MAYÚSCULAS` / `minúsculas` / `Capitalizar Palabras` (cultura `es`; capitaliza también tras `-` y `_`, con `ToTitleCase` + pase extra de `char.ToUpper`), solo a la base sin tocar la extensión, pre-llenado en vivo y reversible con "Restaurar originales". **Quitar de la lista**: cada fila tiene una **"x" pequeña** (icono `Dismiss`, naranja `#E67E22`) que quita la canción de la lista sin tocar el disco. **Reordenar por arrastre**: el icono de documento va envuelto en `DragHandleGrid` (cursor de mano) y la lista usa `CanReorderItems`/`CanDragItems`/`AllowDrop`, así se arrastra la fila para moverla arriba/abajo (el orden afecta a "Enumerar"). **Menú de caso ampliado**: además de `MAYÚSCULAS`/`minúsculas`/`Capitalizar Palabras`, incluye **"Quitar prefijo numérico (1-100)"** (borra un `NN-`/`NN_` inicial, con o sin cero, de 1 a 100; `15-113 …` → `113 …`) y **"Enumerar canciones (01, 02...)"** (antepone `01 - `, `02 - `… según la posición, quitando antes cualquier prefijo para no apilar). **Deshacer general** (`UndoButton`, icono `ArrowUndo`): revierte el último cambio de cualquier herramienta (caso, prefijo, enumerar, patrón, restaurar) **y también las ediciones manuales** de las cajas de texto (snapshot al enfocar, apilado con el primer cambio; pila de hasta 100 pasos, se limpia al recargar/limpiar/aplicar). |
| **Extracción de Stems** (`VocalRemovalPage`) | Separa voz/bajo/melodía/batería con IA (**modelo single-file HT-Demucs** en ONNX, ~166 MB fp16weights, 4 stems en **una sola pasada** y **una sola sesión** — antes eran 4 especialistas FT de 1.26 GB). Exporta WAV estéreo a subcarpeta `OneDj_Stems`. Máximo **1 canción** estéreo por lote (`AppLimits.VocalRemovalMaxFilesPerBatch`). Por defecto solo **Voz** marcada. Sesión ONNX se libera al salir de la página (`UnloadModel`); CPU fallback con 2 cores libres + prioridad `BelowNormal`; progreso con throttle ~10/s; deinterleave directo + buffers liberados al escribir cada stem. Migra y borra el bag FT anterior si existe. |
| **Etiquetas** (`TagRemovalPage`) | Elimina o reemplaza las etiquetas (título, intérprete, artistas, álbum, género, año, comentario) y la portada de archivos de audio usando **TagLib#**. El origen acepta **carpetas y archivos** (carpetas escaneadas de forma recursiva o archivos sueltos; también por **arrastre**). Dos acciones en **pestañas** (color dorado `#B8860B`): **Eliminar etiquetas** — borra TODAS las tags + portada incrustada y además las **portadas externas** de la carpeta (`folder/cover/front/back/album/artwork` × `jpg/jpeg/png/webp/bmp/gif`); **Reemplazar etiquetas** — 7 campos que se aplican en lote a TODOS los archivos (el menú de inputs solo aparece cuando hay archivos cargados), con portada opcional (si no se elige una nueva, conserva la existente). Maneja archivos **de solo lectura** (quita el atributo para poder escribir). Límite **1.000 archivos** (`AppLimits.TagsMaxFilesToScan`) + tarjeta premium si se trunca. **Al terminar el procesamiento** (eliminar o reemplazar) se ocultan las pestañas (`ActionsTabView`: origen + análisis + tarjeta de acción) y solo quedan progreso, resultados y **"Limpiar"** (con icono de escoba `Icon.Broom`); "Limpiar" restaura las pestañas (`ResetAll`). |
| **Eliminación de Duplicados** (`DuplicateRemovalPage`) | Escanea una carpeta (recursivo, incluye subcarpetas, máx. **1.000 archivos** `AppLimits.DuplicatesMaxFilesToScan`). Pipeline de detección por prioridad: **nombre normalizado → nombre contenido (subconjunto) → hash → palabra clave**. La MISMA CANCIÓN por nombre normalizado (`SameName`) se clasifica como **exacta** y se marca por defecto; también se detectan nombres que difieren en **una sola letra** (falta ortográfica). El detector de **nombre contenido** (`SubsetNameDetector`) agrupa archivos donde todas las palabras del **título** (último bloque) del nombre más corto aparecen en el título del más largo (máx. 3 palabras de diferencia; tope de 6 miembros por cluster). Fix: `StripAllExtensions` elimina extensiones múltiples conocidas (`.mp3.vdjstems` → `.mp3`). Exactos por hash SHA-256 solo sobre los no reclamados por nombre con tamaño repetido (en paralelo). Los "posibles" por palabra clave se verifican por duración de audio. Eliminación con dos opciones: Papelera de Windows (recuperable) o borrado definitivo, ambas con confirmación. Detecta además archivos < **6 KB** (`AppLimits.DuplicatesMinValidFileSizeBytes`) como "dañados" en una 3.ª pestaña. **Previsualizador unificado**: botón en cada fila de las pestañas Exactos/Posibles (módulos `Features/AudioPreview/`, `Features/ImagePreview/` y `Features/DocumentPreview/`, no disponible en dañados) con icono según tipo (`Play` para audio, `Image` para imágenes, `Document` para documentos) que muestra una **tarjeta con forma de onda + scrub** y transporte **Play/Pausa/Stop** para el audio, la **imagen ajustada al espacio** (Stretch Uniform, sin zoom) en la tarjeta de imágenes, o el **texto con scroll** (plano `.txt/.csv/.log/.md` o extraído de Office moderno `.docx/.xlsx/.pptx`, capado a `DuplicatesDocumentPreviewMaxBytes/Lines`) o el **PDF renderizado con WebView2** en la tarjeta de documentos. Un solo preview activo a la vez (abrir uno cierra el otro). Icono check verde cuando no hay duplicados. Botones de acciones centrados. Botón **"Limpiar"** al final de los resultados de eliminación (resetea ruta + resultados). Si el escaneo termina **sin duplicados ni dañados**, el botón principal pasa de "Escanear duplicados" a **"Limpiar"** (flag `_noDuplicates`, ramifica a `ResetAll`) para soltar la carpeta de origen. **Arrastre nativo propio** (sin `DropTargetControl`/`FileSourceControl`): overlay local "Suelta para cargar" (acento `#E74C3C`, timer anti-parpadeo 250 ms); una sola carpeta **carga la ruta sin auto-escanear** (archivos sueltos o varias carpetas muestran aviso). Cada fila de las 3 pestañas tiene **"x"** (`DismissCircle`, `DismissResultItem_Click`) que la quita de la lista sin tocar el disco (cierra el preview si era el archivo mostrado y refresca contadores/resumen/acciones). **Tras una eliminación con éxito** se ocultan las tarjetas **Origen** (`SourceSection`) y **Escaneo** (`ScanSection`) además del TabView: solo quedan los resultados de la eliminación, la premium (si el escaneo se truncó) y **"Limpiar"**; "Limpiar" o cargar otra carpeta pasan por `ResetResults` que restaura ambas tarjetas (patrón de Etiquetas: el usuario limpia antes de subir otra carpeta). |
| **Descarga de YouTube** (`DownloaderPage`) | Descarga el mejor audio de un enlace de YouTube y lo normaliza con la cadena de masterización. **Sin binarios en el instalador**: el motor se aprovisiona on-demand en `%LOCALAPPDATA%\Remove_Top\tools` usando **Python embebido firmado por la PSF** + wheel `yt-dlp` de PyPI (código puro, licencia Unlicense, sin el `yt-dlp.exe` de PyInstaller que marca el antivirus) + **deno** (runtime JS para los *challenges*) + **ffmpeg LGPL** (decodifica Opus a WAV); todo con auto-actualización del wheel y borrado del *Mark of the Web*. **Anti-bot**: proveedor de PO tokens **bgutil** (plugin `bgutil-ytdlp-pot-provider` de PyPI + `server/` del mismo release en GitHub, con `deno install` on-demand; arg `youtubepot-bgutilscript:server_home`, caché contenida en `tools/`; el aprovisionamiento **precalienta el script generador** (`WarmUpBgUtilScript`) para que la primera descarga no agote el timeout de 15 s del plugin, y `YtDlpService` **reintenta una vez** ante ese timeout transitorio (`IsPotTimeout`) — las peticiones parecen de un navegador real **sin cuentas ni cookies**; cadena principal `default` (la lista que empieza con `web` dispara un `UnboundLocalError` interno de yt-dlp, `new_player_ytcfg`, que tumbaba TODAS las descargas) con **cascada de reintento** (`tv,web_safari,mweb` → `android`, pausa 8 s, solo si es bot-check y sin restricción de edad) + `--force-ipv4 --retries 5 --fragment-retries 5 --retry-sleep exp=1:20 --sleep-interval 2` + `--sleep-requests 1` (da Opus 251 ≈133 kbps). `DownloadErrorText` clasifica: no-disponible / región / embed / DRM / bot-check / red. Entrada por URLs (una por línea) o arrastrando un `.txt`; carpeta destino con `FolderPicker`. Un único check arriba **"Normalizar al descargar"** (perfil fijo `HardLimiter` a −1.0 dBFS); si se activa, al terminar **solo queda el archivo normalizado en `OneDj_Normalized`** y se borra el WAV intermedio por la **ruta exacta** del resultado (`NormalizationResult.InputPath`), nunca por nombre. **Fix carrera de limpieza**: `ProcessFilesAsync` devuelve la lista autoritativa (los reportes `IProgress` llegan asíncronos y la foto del callback dejaba intermedios sin borrar); reconciliación anti-duplicados + **reintento único** ante bloqueo (antivirus) + resumen con eliminados/conservados y log por archivo. Checks compactos 16 px en azul marino (`DownloaderCheckStyle`). **Servidor PO persistente**: `ToolManager` levanta `server/src/main.ts` (deno) una vez por sesión en `127.0.0.1:4416` y `YtDlpService` usa el proveedor `bgutil:http` (`base_url`); si no levanta, modo script (`server_home`) como respaldo; se apaga al cerrar la app. `deno cache --no-check` precompila en el provisioning (sello `deno.cache.stamp`) + verificación por sesión (sin re-chequear PyPI/GitHub en cada clic). **Matriz por causa**: PO-timeout con mensaje honesto (no "conexión"), 429 con pausa 60 s + reintento, definitivos (región/embed/DRM) en fail fast, SABR-only con pata HLS (`web_safari`, requiere ffmpeg) y tope de 6 min por enlace (`download-timeout`). **Popup de error** (patrón de Cuenta: velo + tarjeta con `BounceEase`) al terminar con fallos o si el motor no está listo, con **"Intentar de nuevo"** que reprocesa solo los enlaces fallidos; los mensajes se traducen a texto simple sin códigos (`DownloadErrorText`). Acento azul marino `#19376D` (icono del menú en blanco); botones sólidos con hover blanco unificado. **Máx. 20 enlaces por descarga** (`AppLimits.DownloaderMaxLinksPerBatch`): badge "Versión Gratuita" + aviso en la tarjeta Enlaces, contador `n/20`, bloqueo al agregar (duplicados no consumen cupo) y `Take(20)` defensivo al descargar. **Cuenta de YouTube opcional** (`YouTubeSession` + `YouTubeLoginDialog` con WebView2 embebido a accounts.google.com, perfil aislado, autodetección por cookies, export Netscape **sin BOM** a `youtube_cookies.txt` (el BOM hacía que yt-dlp rechazara el archivo; migración automática del archivo viejo); intento `--cookies` prioritario en `YtDlpService` con fallback anónimo si la sesión muere; tarjeta de 3 estados + sugerencia ante fallos autenticables; OAuth verificado muerto). Checks compactos en una fila: **"Normalizar"** + **"Conservar original"** (apagado por defecto; sin normalizar se deshabilita). **Un solo Limpiar** + botón fantasma **"Abrir ubicación"** (abre en Explorador `OneDj_Normalized` o destino). URLs canonicalizadas a `watch?v=ID` (`YouTubeUrlParser`: fuera listas/radios/tiempos; fix `youtu.be`). Verificación tolerante del archivo (rescate ante tildes/emojis + mensaje `output-not-found`). Popup de error centrado. `DuplicateScanner` excluye carpetas `OneDj_*`. |
| **Convertir Formatos** (`FormatConverterPage`) | Convierte OGG/MPEG/MP3/WAV a **WAV 16-bit o MP3 320 kbps**, siempre en **estéreo 44.1 kHz**, con **reducción de ruido** y **mejora de voz**. Flujo propio en 3 pasos (origen → salida → convertir), distinto a Normalización. **Ruido**: pre-paso `afftdn` (`highpass 80 + lowpass 15k + afftdn nf=-25:nr=12:tn=1`) solo si el ffmpeg on-demand de Descargas ya está provisionado (`ToolManager.FfmpegExe`); si no, **puerta de ruido managed** (`NoiseGateSampleProvider` −45 dB). **Voz** (`VoiceChain`, no `MasteringChain` musical): HPF 80 Hz → EQ (caja 250 Hz −3 dB, presencia 4 kHz +2 dB, de-esser 6.5 kHz −3 dB) → shelf 15 kHz −4 dB → compresor 3:1 (−18 dB, atk 12 ms) → clipper + TruePeak −1.0 dBTP, ganancia por sonoridad a **−16 LUFS** en 2 pasadas (mide la salida real y corrige). Salida en subcarpeta `OneDj_Convertidos` (excluida de Duplicados por el filtro `OneDj_*`). Cola con estados + play por fila (`AudioPreview`, solo antes de convertir) + "x". Sin sonda previa: todo formato soportado entra "En cola" y lo ilegible se informa al convertir (así Opus-en-OGG pasa por el rescate ffmpeg). Límite **50 archivos** real y publicado (`AppLimits.ConverterMaxFilesToScan`). |
| **Organizar** (`OrganizerPage`) | Página de organización: arrastra una carpeta (o elígela en Origen; **recursiva**, tope **1.000** `AppLimits.OrganizerMaxFilesToScan`; el hint "Arrastra aquí" de la tarjeta Origen se oculta al cargar), escucha sus canciones con el **reproductor compacto debajo** (`AudioPlayerBar` reutilizable: transporte Anterior/Play/Pausa/Stop/Siguiente, volumen, **avanzo automático**, **seek ágil** — scrub con seek único al soltar + latencia de salida 100 ms —, **sin onda ni icono de nota**) y muévelas con la lista **paginada de 10 por página** (`SongPager`, ◀ ▶; filas tipo **cajita** con borde fino). **Clic en cualquier parte de la fila reproduce**; clic en la fila que YA suena **pausa/reanuda** (`TogglePlayPause`) y el icono de la fila alterna **▶/Pausa** (`SongItem.IsPlaying` INPC); cada fila tiene **▶**, **✕** (confirmación en Flyout 2 s → **Papelera de Windows** con `RecycleBinHelper`; libera antes el archivo si estaba sonando) y una **"x" gris discreta a la izquierda** (`Dismiss` 12 px, `DismissSong_Click`) que **quita la canción de la lista sin tocar el disco** (sin confirmación ni toast; si sonaba, `SyncPlaylist` para y libera) y **clic derecho → "Renombrar"** (popup velo+tarjeta con rebote, patrón Descargas: edita solo la base del nombre con la extensión fija y guarda en disco con fix solo-de-case exFAT; actualiza el historial de deshacer). **Selección múltiple** (`SelectionMode="Extended"`: Ctrl/Shift, sin reproducir al marcar) + **arrastrar a un slot** del **riel derecho fijo (300 px) con 7 slots verticales** mueve TODAS las canciones elegidas en una sola operación (`OrganizerService.MoveManyAsync`: valida el lote, luego hasta 4 movimientos en paralelo — `File.Move` mismo volumen, copia+rollback entre volúmenes; resaltado rosa al arrastrar; un solo repintado de la lista) y registra cada una en el **historial de sesión** (`MoveJournal`); **clic derecho en un slot** muestra historial (máx. 20) + **"Deshacer"** (`UndoMoveAsync`). Slots: clic = FolderPicker, "x" quita, **"Limpiar todas"** vacía. Solo las **7 carpetas** se persisten (`organizer_slots.json`). **Estados** (borrar/mover/deshacer/errores) vía **`TeachingTip` flotante arriba-derecha, 2 s, letra 11, icono `FontIconSource` por acción** (glifos Segoe Fluent verificados por la doc de Microsoft: ✓ `E73E` / ✕ `E711` / ⚠ `E7BA` / ⓘ `E946` por severidad; mover `E8DE`, papelera `E74D`, renombrar `E8AC`, deshacer `E7A7`, carpeta `E8B7`), color por severidad (fondo+borde verde/rojo/ámbar/azul) y **mensajes genéricos sin nombres de archivo**. **Sin badge "Versión Gratuita"**. Acento rosa **`#E84393`**; ítem de menú Tag `organize` (icono `FolderArrowRight`) después de "Convertir formatos". |
| **Cuenta** (`AccountPage`) | Centro de perfil y actualizaciones. La página muestra: logo profesional vectorial (`Assets/BrandLogo.xaml`, gradiente + nota + forma de onda), sección **Perfil** con **autenticación real de Firebase (Email/Password)** — sin sesión muestra un formulario de login/registro; con sesión muestra el perfil y "Cerrar sesión". **Gate de verificación de correo**: solo se admiten cuentas con correo verificado — el login de una cuenta sin verificar NO abre sesión y muestra un panel ámbar con "Reenviar enlace de verificación"; el registro envía el enlace y no deja sesión (panel verde de éxito); el refresh token se conserva como "pendiente" y un polling (`AccountPage`, cada 5 s) detecta la confirmación del correo y hace el **auto-login**. El login de una cuenta inexistente la crea automáticamente y envía el correo de verificación (`AuthService.LoginOrRegisterAsync`). El correo se envía por REST de Identity Toolkit (`FirebaseRestApi`, el paquete v4 no lo expone). La sesión se restaura al iniciar la app. Sección **Sugerencias** (visible SOLO con sesión): cuadro de feedback con tope de 1000 caracteres (contador) que guarda en **Cloud Firestore** vía REST (`FirebaseRestApi.AddSuggestionAsync`, colección `suggestions`). Sección **Actualizaciones** (`UpdateChecker` con **Velopack** — consulta GitHub Releases; badge que se ilumina verde/ámbar; botón "Descargar vX.Y.Z" con ProgressRing de progreso; al llegar a 100% aplica y reinicia; `VelopackApp.Build().Run()` aplica updates pendientes al inicio). **Dot de notificaciones** en el ítem "Cuenta" del menú (`InfoBadge` con `Severity="Attention"`) — se muestra cuando el auto-check al iniciar detecta una versión nueva; se oculta al revisar actualizaciones o al iniciar descarga. Auto-check en background al iniciar (`CheckForUpdatesOnStartup`). Al entrar a Cuenta con update pendiente se eleva un **popup centrado y opaco con rebote** (`BounceEase`, icono `Gift` teal, chip de versión `vX.Y.Z`, "¡Tenemos una nueva actualización!", una sola vez por versión) cuyo botón "Descargar ahora" inicia la descarga directa (`StartDownloadAsync` refactorizado); "Ahora no" o el velo lo cierran (`UpdateChecker.HasPendingUpdate/PendingVersion`). Ítem de menú "Cuenta" con icono `Person` y color teal `#00A88F`. Textos del encabezado centralizados en `AppLimits` (`AccountPageTitle/Subtitle`). Sección **Soporte** al final: tarjeta compacta centrada con QR (`Assets/SupportQr.jpeg`, con placeholder si falta la imagen) y botón teal "Abrir chat de WhatsApp" (`wa.me/593982311600`); estilo glass neutro sobre la base de la app (sombra `ThemeShadow` como recurso + velo superior + línea de luz + acento teal, sin verdes). |

## Stack Tecnológico

- **Framework:** .NET 8.0 + Windows App SDK 2.2.0
- **UI:** WinUI 3 (XAML)
- **Audio:** NAudio 2.3.0
- **Tags/metadatos:** TagLibSharp 2.3.0
- **IA:** Microsoft.ML.OnnxRuntime 1.21.0 (HT-Demucs single-file)
- **Target:** Windows 10 build 19041+ (unpackaged, self-contained)
- **Runtime:** Windows App SDK Runtime 1.6+ (empaquetado con la app)

## Estructura del Proyecto

```
Remove_Top/
├── AGENTS.md
└── Remove_Top/
    ├── Remove_Top.slnx                  # Solución VS 2022 17.12+
    └── Remove_Top/
        ├── Remove_Top.csproj            # Configuración del proyecto WinUI 3
        ├── app.manifest                 # Manifiesto de aplicación (DPI awareness)
        ├── Package.appxmanifest         # Manifiesto MSIX (no usado en unpackaged)
        ├── App.xaml / App.xaml.cs       # Entry point + manejador global de excepciones + singleton VocalSeparator
        ├── MainWindow.xaml / .cs        # Ventana principal con NavigationView + caché de páginas
        ├── Features/                    # Cada feature agrupa su página y su lógica de negocio
        │   ├── Normalization/
        │   │   ├── NormalizationPage.xaml / .cs   # Normalización de audio (UI + ViewModel inline)
        │   │   ├── AudioNormalizer.cs             # Servicio de normalización con NAudio (MaxFilesToScan, FreeLimitDisplay)
        │   │   ├── SpanishNameCorrector.cs        # Corrección ortográfica de nombres (diccionario local de tildes)
        │   │   ├── MasteringDsp.cs                # DSP managed (BiQuad, compresor, limitador)
        │   │   └── MasteringChain.cs              # Cadena de masterización ligera (settings + build)
        │   ├── BatchRename/
        │   │   ├── BatchRenamePage.xaml / .cs     # Renombrado masivo (patrones, botón "Limpiar")
        │   │   ├── FileRenamer.cs                 # Servicio de renombrado en lote
        │   │   ├── PatternSuggestion.cs           # Interfaz IPatternSuggestionProvider + PatternSuggestion
        │   │   └── GroqPatternSuggester.cs        # Proveedor real de sugerencias (servidor Topremix)
        │   ├── QuickRename/
        │   │   ├── QuickRenamePage.xaml / .cs     # Edición rápida de nombres (.mp3/.wav)
        │   │   ├── QuickRenamer.cs                # Servicio de edición rápida de nombres
        │   │   ├── PatternInserter.cs             # Inserción de patrón (inicio/centro/final)
        │   │   └── DragHandleGrid.cs              # Icono de documento con cursor de mano para reordenar
        │   ├── VocalRemoval/
        │   │   ├── VocalRemovalPage.xaml / .cs    # Extracción de stems con IA (1 canción, unload al salir)
        │   │   ├── VocalSeparator.cs              # Separación con modelo single-file ONNX (1 sesión, OLA)
        │   │   └── ModelDownloader.cs             # Descarga del modelo single-file + migración bag FT
        │   ├── Downloader/
        │   │   ├── DownloaderPage.xaml / .cs    # Descarga de YouTube + normalización encadenada (UI + ViewModel inline)
        │   │   ├── YtDlpService.cs              # Runner de yt-dlp (progreso, centinela, cancelación, anti-bot)
        │   │   ├── ToolManager.cs               # Provisioning on-demand (Python/wheels/deno/ffmpeg + auto-update + MOTW)
        │   │   ├── DownloadModels.cs            # DTOs (DownloadItem/Status/Progress/Result, ToolProgress)
        │   │   ├── DownloadErrorText.cs         # Traducción de errores a texto simple sin códigos
        │   │   └── YouTubeUrlParser.cs          # Validación/normalización de enlaces
        │   ├── FormatConverter/
        │   │   ├── FormatConverterPage.xaml / .cs # Convertir Formatos: OGG/MPEG → WAV/MP3 320 estéreo (UI + ViewModel inline, Origen/Salida/Conversión)
        │   │   ├── AudioConverter.cs              # Servicio: decode → estéreo 44.1k → ganancia −16 LUFS 2 pasadas → WAV/MP3
        │   │   ├── VoiceChain.cs                  # Cadena de voz (HPF 80, EQ, de-esser, compresor 3:1) + NoiseGate fallback
        │   │   ├── VoiceDenoiser.cs               # Pre-paso afftdn vía ffmpeg on-demand (o intacto sin ffmpeg)
        │   │   └── ConverterModels.cs             # DTOs (ConverterFormat/Options/Item/Result/Progress)
        │   ├── Organizer/                       # Organizar: reproducción + mover canciones a carpetas
        │   │   ├── OrganizerPage.xaml / .cs      # UI 3 zonas (cabecera/reproductor/origen/lista/slots) + partial Slots.cs (mover, asignar, historial) + partial Delete.cs (confirmación borrado) + partial Rename.cs (clic derecho → renombrar en popup)
        │   │   ├── OrganizerService.cs           # Disco: MoveAsync (mismo/cross-volumen), DeleteAsync (Papelera), UndoMoveAsync, RenameAsync (fix solo-de-case) + IsSupportedFile
        │   │   ├── OrganizerModels.cs            # DTOs (SongItem, MoveRecord, FolderSlot INPC)
        │   │   ├── SongPager.cs                  # Paginación pura de 10 (PageCount/ClampPage/PageStart/VisibleCount)
        │   │   ├── MoveJournal.cs                # Historial por slot (solo sesión, más-reciente-primero)
        │   │   └── FolderSlotsStore.cs           # Persistencia de los 7 slots (organizer_slots.json, tolerante a fallos)
│   ├── Account/
        │   │   ├── AccountPage.xaml / .cs         # Cuenta: perfil (auth Firebase), sugerencias y actualizaciones
        │   │   ├── AuthService.cs                 # Autenticación Firebase Email/Password (login, registro, verificación, sugerencias, sesión)
        │   │   ├── FirebaseConfig.cs              # Config Firebase centralizada (ApiKey + AuthDomain + ProjectId + colección de sugerencias)
        │   │   ├── FirebaseRestApi.cs             # REST API Firebase Identity Toolkit + Firestore (verificación de correo, guardar sugerencias)
        │   │   ├── SecureUserRepository.cs        # Repositorio seguro del token (Windows PasswordVault)
        │   │   └── UpdateChecker.cs               # Verificador de actualizaciones (Velopack + GitHub Releases)
        │   ├── AudioPreview/                      # Previsualizador de audio (reutilizable, sin dependencias extra)
        │   │   ├── AudioPreviewPlayer.cs          # Motor de reproducción NAudio (WaveOutEvent + MediaFoundationResampler)
        │   │   ├── WaveformPeaks.cs               # Extracción de picos min/max por columna (forma de onda)
        │   │   ├── WaveformView.xaml / .cs        # Control de onda con playhead y scrub (Path/Line, sin Win2D)
        │   │   └── AudioPlayerBar.xaml / .cs      # Barra reproductora reutilizable (transporte, volumen, avanzo automático + SyncPlaylist; sin onda ni icono de nota)
        │   ├── ImagePreview/                      # Previsualizador de imágenes (reutilizable, nativo WinUI 3)
        │   │   ├── ImagePreviewSupport.cs         # IsImageFile + CreateSource (BitmapImage raster / SvgImageSource)
        │   │   └── ImagePreviewView.xaml / .cs    # Visor simple: imagen ajustada (Stretch Uniform), estados y eventos
        │   └── DuplicateRemoval/
        │       ├── DuplicateRemovalPage.xaml / .cs  # Eliminación de duplicados (UI + ViewModel inline, "Limpiar")
        │       ├── DuplicateScanner.cs              # Servicio: enumera y agrupa (nombre → hash → keyword) + verifica
        │       ├── DuplicateRemover.cs              # Servicio: envía confirmados a la Papelera / borrado definitivo
        │       ├── DuplicateGroup.cs                # Grupo de duplicados (keeper + duplicados)
        │       ├── DuplicateItem.cs                 # Ítem de duplicado (marcado, detalle de coincidencia)
        │       ├── DuplicateMatchKind.cs            # Tipos: Exact / SameName / ProbableByName / ProbableByKeyword / Damaged
        │       ├── DuplicateScanResult.cs           # Resultado del escaneo (exactos / posibles / dañados)
        │       ├── ScanProgress.cs                  # Progreso por fases del escaneo
        │       └── Detection/
        │           ├── IDuplicateDetector.cs        # Interfaz de detector
        │           ├── NormalizedNameDetector.cs    # Misma canción por nombre (exacto + difusa "1 letra")
        │           ├── ExactHashDetector.cs         # Exactos por hash SHA-256
        │           ├── KeywordDetector.cs           # Posibles por palabras clave del título
        │           ├── GroupBuilder.cs              # Construye grupos (keeper, marcado por tipo)
        │           ├── DurationVerifier.cs          # Verificación por duración de audio (NAudio)
        │           ├── NameNormalizer.cs            # Normalización + palabras (significativas / título / todas)
        │           ├── SubsetNameDetector.cs        # Nombre contenido: subconjunto de palabras
        │           ├── FileRecord.cs                # Registro con tamaño/hash/nombre/palabras precalculados
        │           └── DamagedFileDetector.cs       # Archivos < 6 KB ("dañados")
        │   └── TagRemoval/
        │       ├── TagRemovalPage.xaml / .cs        # Eliminar/Reemplazar etiquetas (pestañas, inputs, portada)
        │       ├── TagService.cs                    # TagLib#: recolección, análisis, borrado y reemplazo (EnsureWritable, portadas externas)
        │       ├── TagSourceControl.xaml / .cs      # Origen + análisis de tags (por pestaña)
        │       ├── TagMode.cs                       # enum Clear / Replace
        │       ├── TagValues.cs                     # DTO de los 7 campos + portada
        │       ├── TagFileItem.cs                   # Ítem del análisis (tags actuales + portada)
        │       ├── TagResult.cs                     # Resultado por archivo
        │       └── TagProgress.cs                   # Progreso del análisis/procesamiento
        ├── Controls/                    # Controles reutilizables entre features
        │   ├── DropTargetControl.xaml / .cs         # Toda la página como destino de arrastre + overlay (AccentColor, FilesDropped)
        │   ├── DropFilesEventArgs.cs                # Rutas soltadas
        │   └── FileSourceControl.xaml / .cs         # Origen genérico: carpeta/archivos + "Limpiar" + tinte (FileFilter, ScanRecursive, MaxFiles)
        ├── Helpers/
        │   ├── AppLimits.cs              # LÍMITES centralizados de la versión gratuita (cambiar aquí)
        │   ├── PremiumLinks.cs           # Enlace premium centralizado (UpgradeUrl, cambiar aquí)
        │   ├── UiHelpers.cs              # Iconos/contenido de botones con FluentIcons
        │   ├── FileTypeIconConverter.cs  # Icono según tipo de archivo (audio/video/imagen/documento)
        │   ├── RecycleBinHelper.cs       # Envía archivos a la Papelera de Windows (SHFileOperationW)
        │   └── TopRemixServerApiClient.cs  # Cliente HTTP compartido del servidor Topremix (endpoint, modelo, parseo)
        ├── Assets/                      # Iconos y recursos visuales (BrandLogo.xaml = logo vectorial)
        └── Properties/
            ├── launchSettings.json      # Perfiles de ejecución (Package/Unpackaged)
            └── PublishProfiles/         # Perfiles de publicación
```

## Arquitectura

```
App.xaml.cs (Application)
  └── MainWindow (NavigationView)
        ├── NormalizationPage → AudioNormalizer (NAudio) + SpanishNameCorrector
        ├── BatchRenamePage   → FileRenamer
        ├── QuickRenamePage   → QuickRenamer
        ├── VocalRemovalPage  → VocalSeparator (ONNX) + ModelDownloader
        ├── DuplicateRemovalPage → DuplicateScanner + DuplicateRemover + RecycleBinHelper + AudioPreview (AudioPreviewPlayer + WaveformView)
        ├── TagRemovalPage    → TagService (TagLib#) + TagSourceControl
        ├── DownloaderPage    → YtDlpService + ToolManager (Python/yt-dlp/deno/ffmpeg on-demand) + AudioNormalizer
        ├── FormatConverterPage → AudioConverter + VoiceChain/VoiceDenoiser (NAudio + afftdn opcional) + AudioPreview
        ├── OrganizerPage     → OrganizerService + MoveJournal/FolderSlotsStore/SongPager + AudioPlayerBar
        └── AccountPage → AuthService (Firebase Email/Password + PasswordVault) + UpdateChecker (Velopack)

Todas las páginas de funcionalidad envuelven su raíz en DropTargetControl (arrastre) y usan
FileSourceControl (selección de origen carpeta/archivos).
```

- **Features/<Feature>/:** Cada feature es un módulo autocontenido que agrupa su página (con ViewModel inline en el code-behind) y su lógica de negocio. Los servicios se comunican con la UI via `IProgress<T>` y `CancellationToken`.
- **Helpers/:** Utilidades compartidas entre features (iconos Fluent y conversores).
- **App.xaml.cs:** Manejador global de excepciones escribe en `%LOCALAPPDATA%\Remove_Top\crash.log`. Expone el singleton estático `App.VocalSeparator` que mantiene el modelo ONNX cargado entre navegaciones.
- **MainWindow.xaml.cs:** Mantiene una caché `Dictionary<Type, Page>` para reutilizar las páginas al navegar.

## Detección de duplicados (detalle)

Pipeline de `DuplicateScanner.ScanAsync` por prioridad (optimizado para bibliotecas musicales):

1. **Misma canción por nombre normalizado (`SameName`)** → pestaña "Exacto", marcada por defecto. La normalización ignora mayúsculas, acentos, guiones, espacios y guiones iniciales.
2. **Nombre contenido (`SubsetMatch`)** → pestaña "Exacto", marcado por defecto. Detecta archivos donde todas las palabras del nombre más corto aparecen en el más largo (máx. 3 palabras de diferencia). Clustering transitivo con union-find.
3. **Exactos por hash SHA-256** → solo sobre archivos NO reclamados por nombre y con tamaño repetido (un tamaño único no puede tener duplicado idéntico); en paralelo.
4. **Posibles por palabras clave (`ProbableByKeyword`)** → entre lo restante; se verifican por duración y los falsos positivos se descartan.

### Coincidencia difusa "1 letra de diferencia" (`NormalizedNameDetector`)

Además del nombre exacto, detecta nombres "casi idénticos" (falta ortográfica):

- `NearNameMatches`: mismo número de palabras, **exactamente una** palabra distinta en la misma posición, con **≥ 5 letras** (`MinFuzzyWordLength`) y a una única edición de letra (sustitución / inserción / eliminación).
- Se excluyen diferencias de **dígitos** ("mosaico 1" vs "mosaico 2" nunca coinciden).
- Guarda `MinFuzzyNameLength = 6` (longitud del nombre normalizado).
- Clustering **transitivo con union-find**; el grupo se clasifica `SameName` con `NameNearMatch = true` (detalle en UI: "mismo nombre · 1 letra distinta").

### Nombre contenido (`SubsetNameDetector`)

Detecta archivos donde el título (último bloque) del nombre más corto es subconjunto de palabras del título del más largo. **El artista NO participa** (bloque previo al último guion), para que un archivo con solo el artista no actúe como "hub" que agrupa transitivamente TODAS las canciones del mismo intérprete (fix del `×N` inflado).

- Requisitos: diferencia de 1 a 3 palabras del título, todas las palabras del título más corto en el más largo, nombre normalizado del más corto contenido en el más largo (el artista sí participa aquí como salvaguarda).
- Clustering transitivo con union-find (A ⊂ B y B ⊂ C → {A, B, C}) con **tope de 6 miembros** (`MaxGroupSize`): los clusters mayores se descartan (cadena de falsos positivos).
- Se clasifica `SubsetMatch` con `NameNearMatch = true`.
- Detalle en UI: "nombre contenido · misma duración" o "nombre contenido · mismo tamaño".

### Fix: extensiones múltiples (`NameNormalizer.StripAllExtensions`)

Elimina TODAS las extensiones conocidas del final del nombre (no solo la última):

- `song.mp3.vdjstems` → `song` (antes quedaba `song.mp3`)
- `track.flac.zip` → `track`
- Set de ~30 extensiones: audio (.mp3, .wav, .flac...), DJ (.vdjstems, .stems...), contenedores (.mp4, .zip...)

### Verificación por duración (`DurationVerifier`)

- `SameName`: salvaguarda — si la duración difiere > **2×** (`SameNameMaxDurationRatio`) el ítem se desmarca (posible título idéntico de otra canción).
- `SubsetMatch` ("nombre contenido"): la coincidencia de palabras NO basta. El duplicado solo se confirma si comparte **tamaño exacto** (`SameSize`) o si la **duración es prácticamente igual** (tolerancia estricta `SubsetMatchDurationTolerance = 0.10`). Si ninguna se cumple (p. ej. 4:10 vs 3:31 = 16%) son canciones distintas que comparten palabras y el miembro se **elimina del grupo** (falso positivo).
- `ProbableByKeyword`: si las duraciones no coinciden (tolerancia `DurationTolerance = 0.30`) el miembro se elimina del grupo (falso positivo).

### Marcado por defecto (`GroupBuilder`)

- `Exact`, `SameName` y `SubsetMatch` → siempre marcados.
- `ProbableByName` (legacy) → marcado si comparte tamaño.
- Keeper: ruta más superficial y, en empate, más corta (`keepLargest: false`).

## Renombrado masivo (detalle)

- Máximo **50 patrones** (`AppLimits.BatchRenameMaxPatterns`), persistidos en `%LOCALAPPDATA%\Remove_Top\patterns.json`.
- Etiqueta **"Versión Gratuita"** (badge #70AD47) junto al mensaje "Máx. 50 patrones." (texto generado desde `AppLimits.BatchRenameLimitMessage`).
- **Separadores**: check **"Convertir guiones (_ -) en espacios"** (activo por defecto). Con el check activo, los patrones que son solo `_`/`-` no se borran y todo `_`/`-` del nombre se vuelve espacio antes de colapsar (p. ej. `Hola_mi_amor` → `Hola mi amor`); con el check apagado se conserva el borrado directo.
- **Anti-duplicado**: al agregar un patrón que ya existe (comparado sin mayúsculas ni acentos con `AccentFolder.AreEquivalent`) se muestra el popup **"Patrón duplicado"** (velo + tarjeta con `BounceEase`, borde verde) en vez de fallar en silencio; la sugerencia IA sigue agregando en lote sin popup.
- **Rendimiento**: `ProcessFilesAsync` mueve de 10 en 10 (`ChunkSize`, un `Task.Run` por lote); el progreso actualiza barra/contador por archivo, el nombre cada 10 y siempre en el último, con contadores O(1) y un solo `ScrollIntoView` final.
- **Máximo 1.000 archivos por ejecución** (`AppLimits.BatchRenameMaxFilesToScan` → `FileRenamer.MaxFilesToScan`). El escaneo es **recursivo e incluye subcarpetas** (`SearchOption.AllDirectories`). Aviso de límite junto al badge (generado desde `AppLimits.BatchRenameFilesLimitMessage`).
- **Tarjeta premium** (`PremiumSection`): si el escaneo se truncó (la carpeta tenía más de 1.000 archivos afectados) y el renombrado terminó, aparece el botón **"Adquiere la versión premium"** (mismo patrón que DuplicateRemoval; enlace en `PremiumLinks.UpgradeUrl`).
- Botón **"Limpiar"** (`RestartButton`) al final de los resultados: resetea ruta, resultados, vista previa, progreso, badge y sugerencias IA, pero **CONSERVA los patrones**.
- Botón **"Cancelar"** (`CancelButton`) centrado debajo del botón principal: resetea la página en cualquier momento (conserva patrones). Se oculta tras mostrar resultados.

## Edición Rápida (detalle)

Página `Features/QuickRename/` — lista `.mp3`/`.wav` (recursiva, tope `AppLimits.QuickRenameMaxFilesToScan = 1000`), edición inline y `File.Move` sobre los originales. Más allá de la fila de la tabla, los puntos propios:

- **Menú de caso** (`CaseButton` → `CaseItem_Click` → `UppercaseBase`/`LowercaseBase`/`TitleCaseBase`): pre-llena `CurrentName` en vivo sobre TODOS los ítems (reversible con "Restaurar", definitivo con "Aplicar cambios"). Solo se transforma la **base** del nombre; la extensión queda intacta.
- **Utilidades de numeración** (mismo menú): **"Quitar prefijo numérico (1-100)"** (`NumericPrefixRegex`) borra un prefijo inicial `NN-`/`NN_` (1 a 100, con o sin cero, espacios opcionales) sobre `CurrentName`; p. ej. `15-113 Maria…` → `113 Maria…`, `05-107 Betty…` → `107 Betty…` (números >100 no se tocan). **"Enumerar canciones (01, 02...)"** antepone `01 - `, `02 - `… según la posición 1-based de la fila, quitando antes cualquier prefijo previo (re-enumerar es idempotente). Ambas en vivo, reversibles con "Restaurar".
- **Quitar de la lista / reordenar**: cada fila tiene una **"x"** (`Button` con icono `Dismiss`, 24 px, naranja `#E67E22`, `DismissItem_Click`) que la quita de la lista sin tocar el disco. El **icono de documento** va dentro de `DragHandleGrid` (deriva de `Grid` y fija `ProtectedCursor = InputSystemCursorShape.Hand`); la lista usa `CanReorderItems`/`CanDragItems`/`AllowDrop`, así se arrastra la fila para moverla arriba/abajo (el orden lo refleja `_items`, por lo que "Enumerar" lo respeta).
- **Deshacer general** (`UndoButton`, icono `ArrowUndo`): pila de snapshots `(ítem, nombre)` (máx. 100) que revierte el último cambio de cualquier herramienta (mayúsculas/minúsculas, prefijo, enumerar, patrón, "Restaurar") **y también las ediciones manuales**. Para la edición manual se captura el estado en `GotFocus` y se apila en el primer `TextChanged` de esa sesión (`_suppressUndo` evita capturar cambios programáticos). Se limpia al recargar origen, "Recargar", "Limpiar" y tras "Aplicar cambios".
- **`TitleCaseBase` (Capitalizar Palabras)**: `ToLower` + `TextInfo.ToTitleCase` con cultura `es` (el `ToLower` previo es necesario: `ToTitleCase` trata las palabras EN MAYÚSCULAS como acrónimos y no las toca) + **pase extra que capitaliza la letra tras cada `-` y `_`** (`char.ToUpper(c, culture)`), porque `ToTitleCase` solo corta por espacios → `DANI-FLOW - cancion.mp3` → `Dani-Flow - Cancion.mp3`. No toca `.`, apóstrofes ni guiones tipográficos `–—`.
- **Rename solo-de-case (`QuickRenamer.MoveRespectingCase`)** — fix del reporte `F:\Musik\chicha\QUE CHUCHAQUI\MUJERES` (exFAT, 325 `.mp3`): si destino == origen salvo mayúsculas, se hace rename en **dos pasos** (→ temporal `.onedj-rename-<GUID>.tmp` en la misma carpeta → destino, con rollback mejor-esfuerzo). **Por qué**: en FAT-like (FAT16/FAT32/exFAT), `MoveFile`/`File.Move` de un nombre solo-cambiado-de-case **no aplica el cambio y aun así devuelve éxito** (bug del driver Windows; en NTFS sí funciona directo; referencia: `github.com/vadcx/movefileex-casesensitivity`) → la preview (TextBox) cambiaba pero el disco no. Los renombres con contenido siguen con un solo `File.Move`.
- **Validación** (`ValidateBatch`): destinos duplicados dentro del lote (clave `OrdinalIgnoreCase`) y destinos ya existentes en disco; el caso solo-de-case contra el propio original **no** se marca como conflicto (comparación `OrdinalIgnoreCase` con `OriginalPath`), y el "sin cambios" usa `Ordinal` para que un rename solo-de-case SÍ se ejecute.

## Previsualizador de audio (detalle)

Módulo reutilizable `Features/AudioPreview/` (sin dependencias nuevas; usa la NAudio ya referenciada) integrado en la pestaña de Duplicados para **verificar por audio** antes de borrar.

- **`AudioPreviewPlayer`** — motor de reproducción: `MediaFoundationReader` lee los formatos ya soportados y `MediaFoundationResampler` convierte a 44,1 kHz/16-bit/estéreo PCM (formato que `WaveOutEvent` acepta siempre). Expone `Play/Pause/Stop/Seek/SeekToFraction`, `Position`, `Duration`, estado y el evento `PlaybackEnded`. `Close()` libera el archivo (imprescindible para poder borrar el que estaba sonando).
- **`WaveformPeaks`** — extrae en segundo plano los picos min/max por columna (mezcla a mono) desde `MediaFoundationReader.ToSampleProvider()`.
- **`WaveformView`** — control visual sin Win2D: la onda es una `Path` (un segmento vertical por columna), el playhead una `Line`, y el tramo futuro se atenúa con un `Border` translúcido anclado a la derecha. Soporta **scrub** (arrastrar para adelantar/atrasar): durante el arrastre mueve el playhead y al soltar dispara `SeekRequested(fracción)`.
- **Integración**: botón play (icono `Play`, tooltip "Previsualizar") en cada fila de audio de las pestañas **Exactos/Posibles**, visible solo si `DuplicateItem.IsAudio` (extensión de audio). La pestaña **Dañados no ofrece preview**. La tarjeta `PreviewSection` (entre Resultados y Acciones) muestra nombre, onda de 88 px, Play/Pausa, Stop y reloj `pos / dur`.
- **Ciclo de vida**: un `DispatcherTimer` de 100 ms actualiza playhead y reloj. La reproducción se detiene y el archivo se libera al: cambiar de carpeta (`ResetResults`), eliminar (antes de borrar), cerrar la tarjeta, salir de la página (`Unloaded`) o cambiar de archivo.

## Previsualizador de imágenes (detalle)

Módulo reutilizable `Features/ImagePreview/` (solo API nativa de WinUI 3, sin dependencias nuevas) que complementa al de audio: el botón de preview de las filas es **unificado** — icono `Play` para audio, `Image` para imágenes, `Document` para documentos (`DuplicateItem.IsAudio` / `IsImage` / `IsDocument` / `IsPreviewable` / `PreviewIcon`). Para tipos no visualizables (video, Office legacy `.doc/.xls/.ppt`, etc.) el botón **no se oculta ni deja hueco**: queda **siempre visible pero deshabilitado** con icono `EyeOff` y tooltip "Sin previsualización" (`DuplicateItem.PreviewToolTip`).

- **`ImagePreviewSupport`** — `IsImageFile(path)` (extensiones `.jpg/.jpeg/.png/.gif/.bmp/.tiff/.tif/.webp/.ico/.jfif/.svg`, alineadas con `FileTypeIconConverter`) y `CreateSource(path)` → `BitmapImage` (raster, con `DecodePixelWidth = 1600` para limitar memoria) o `SvgImageSource` (SVG).
- **`ImagePreviewView`** — visor simple: imagen con `Stretch="Uniform"` (se ajusta al espacio, **sin zoom/pan**). Estados **vacío / cargando / error** y la imagen. `Load(path)`, `Clear()` (libera la fuente), `CurrentPath` y eventos `ImageLoaded(int w, int h)` / `ImageLoadFailed`. En SVG las dimensiones no se exponen y se notifica 0×0 (pie: "Vectorial (SVG)").
- **Integración**: tarjeta `ImagePreviewSection` (entre la tarjeta de audio y las acciones) con header (icono `Image` + nombre + cerrar), el visor de 300 px de alto y un pie con **dimensiones reales + tamaño en disco**.
- **Un solo preview activo**: `StopAllPreviews()` (cierra audio con `StopPreviewCore(closeFile: true)` y libera la imagen con `ClearImagePreview()`) se invoca al cambiar de preview, de carpeta (`ResetResults`), antes de borrar (`RunDeletionAsync`) y al salir de la página (`Unloaded`). `ClearImagePreview()` pone `Source = null` para liberar memoria y el posible bloqueo del archivo antes de resetear/borrar.
- **Pestaña Dañados**: sin botón de preview (sin cambios en su template).

## Previsualizador de documentos (detalle)

Módulo reutilizable `Features/DocumentPreview/` (sin dependencias nuevas: OOXML con `System.IO.Compression` + `XmlReader` del propio .NET y PDF con el WebView2 que ya usa el login de YouTube) que completa el botón unificado de las filas — icono `Document` (`DuplicateItem.IsDocument`, sumado a `IsPreviewable` / `PreviewIcon`).

- **`DocumentPreviewSupport`** — `Classify(path)` → `PlainText` (`.txt/.csv/.log/.md`) / `OfficeOpenXml` (`.docx/.xlsx/.pptx`) / `Pdf` (`.pdf`) / `Unsupported` (legacy `.doc/.xls/.ppt`, que quedan con `EyeOff`). `ExtractTextAsync` en hilo de fondo con `FileShare.Read` (no bloquea el borrado): docx → párrafos de `word/document.xml`; xlsx → cadenas compartidas + celdas (tabuladas, 500 filas/hoja); pptx → texto por diapositiva. UTF-8 estricto con fallback a Latin-1 (idéntico a Windows-1252 en el rango del español, sin paquete CodePages). XML con `DtdProcessing.Prohibit`.
- **`DocumentPreviewView`** — estados **vacío / cargando / error** + texto con scroll (Consolas, seleccionable) o `WebView2` para el PDF. `LoadAsync(path, maxBytes, maxLines)`, `Clear()` (texto a vacío + PDF a `about:blank`), `CurrentPath` y eventos `DocumentLoaded(string resumen)` / `DocumentLoadFailed`. El catch es amplio a propósito: un preview nunca tumba la página.
- **Integración**: tarjeta `DocumentPreviewSection` (entre la de imágenes y las acciones) con header (icono `Document` + nombre + cerrar), el visor (texto 300 px / PDF 380 px) y un pie con **líneas + tamaño en disco** ("primeras 3.000 líneas · 210 KB", "PDF · 1,2 MB"). Topes en `AppLimits` (`DuplicatesDocumentPreviewMaxBytes = 256 KB`, `DuplicatesDocumentPreviewMaxLines = 3000`).
- **Un solo preview activo**: `StopAllPreviews()` suma `ClearDocumentPreview()` a los 4 puntos existentes (cambiar preview/carpeta, antes de borrar, `Unloaded`).

## Eliminar y reemplazar etiquetas (detalle)

Módulo `Features/TagRemoval/` con **TagLib#** (paquete `TagLibSharp` 2.3.0). El origen acepta **carpetas (recursivas) y archivos sueltos** — botones "Carpeta..."/"Archivos...", pista de arrastre, botón **"Limpiar"** cuando hay carga y **tinte dorado** (`#B8860B`) en la tarjeta. `TagSourceControl` (una por pestaña) analiza las tags actuales (título/artista/álbum + portada).

- **Modo Eliminar** (`TagMode.Clear`): `RemoveTags(TagTypes.AllTags)` + `Save()` borra ID3v1/ID3v2 **y la portada incrustada**. Además, `DeleteExternalCovers` borra las **portadas externas** de la carpeta (`folder/cover/front/back/album/artwork` × `jpg/jpeg/png/webp/bmp/gif`).
- **Modo Reemplazar** (`TagMode.Replace`): primero vacía las tags (encoge el archivo) y reescribe los **7 campos** (Título, Intérprete, Artistas, Álbum, Género, Año, Comentario) — los vacíos se limpian. Portada: si se elige una nueva la reemplaza; si no, **conserva** la existente. Los inputs solo aparecen cuando hay archivos cargados.
- **Solo lectura**: `EnsureWritable` quita el atributo `FileAttributes.ReadOnly` antes de escribir (el archivo queda grabable). Si no se puede, el archivo reporta "Archivo de solo lectura...".
- **Límite**: `TagsMaxFilesToScan = 1000` (InfoBar/badge compacto "Versión Gratuita") + **tarjeta premium** si el escaneo se truncó.
- Formatos soportados: `.mp3 .flac .m4a .mp4 .wma .asf .ogg .oga .opus .aiff .aif .wav .ape .wv .mka .tta .dsf` (se excluye `.aac` suelto, que TagLib no soporta).

## Arrastre en toda la app (controles reutilizables)

Carpeta `Controls/` con dos controles compartidos por todas las páginas de funcionalidad:

- **`DropTargetControl`** — `UserControl` que envuelve el contenido de la página (`Host` DP), habilita `AllowDrop` en TODA la página (raíz con `Background="Transparent"` para que el área sea válida según la doc de drag-and-drop), muestra un **overlay oscuro** al arrastrar (título/subtítulo configurables + `AccentColor`) y notifica las rutas vía `FilesDropped` (carpetas y archivos). Timer anti-parpadeo de 250 ms. **Robustez Win10**: `OnDrop` captura fallos de `GetStorageItemsAsync` (bug conocido en Win10 aunque el overlay se muestre) y rutas vacías (carpetas virtuales/ZIP): registra en `crash.log` (`App.Log`) y notifica `DropFailed` (motivo mostrable) para que la página lo muestre con `SetStatus` en vez de quedarse en silencio. La ruta de éxito queda intacta.
- **`FileSourceControl`** — tarjeta "Origen" genérica (carpeta/archivos + pista de arrastre + "Limpiar" + tinte al cargar). Configurable: `FileFilter`, `ScanRecursive`, `MaxFiles`, `AccentColor`, `PickerExtensions`, `ShowBrandSite` (marca `www.top-remix.com` centrada en la línea "Origen", opt-in apagado por defecto) y `ShowClearButton` (botón "Limpiar" del origen, visible por defecto; opt-out para páginas con limpieza propia, p. ej. Edición Rápida) y **`HideDropHintWhenLoaded`** (bool, **activo por defecto**: la pista "Arrastra aquí..." de la tarjeta se oculta al cargar archivos — `HasFiles` en `UpdateState`/`ApplyDropHint` — y vuelve al Limpiar/reset; `TagSourceControl` de Etiquetas NO lo usa). Expone `Files/HasFiles/Truncated/TotalFound`, `StateChanged`, `LoadSource/Reset/SetEnabled/SetStatus`.

**Integración:** cada página envuelve su raíz en `DropTargetControl` (con `AccentColor` = color de su feature) y reemplaza su tarjeta de carpeta por `FileSourceControl`. Al soltar/escoger, `StateChanged` dispara la lógica de la página con `Files` (ya no se escanea la carpeta a mano). **Excepción: Duplicados** usa BrowseButton + FolderPicker más **arrastre nativo propio** (overlay local que solo carga la ruta sin auto-escanear, sin DropTargetControl/FileSourceControl tras reversión). **Guardas**: si la página está procesando/analizando/escaneando/sugiriendo, el arrastre se ignora y `SetEnabled(false)` deshabilita los pickers. Sobrecargas por lista en servicios: `AudioNormalizer.GetAudioFiles(list, out totalFound, out alreadyProcessed)`, `FileRenamer.GetAffectedFiles(list, patterns, out totalFound)`.

**Colores por feature** (en `MainWindow.xaml` + overlay/tarjetas): Normalizar `#5B9BD5`, Renombrar `#70AD47`, Editar `#E67E22`, Stems `#9B59B6`, Duplicados `#E74C3C`, **Etiquetas `#B8860B` (dorado)**, Cuenta `#00A88F` (teal), **Descargar `#19376D` (azul marino)**, **Convertir formatos `#607D8B` (pizarra)**, **Organizar `#E84393` (rosa)**.

## Normalización (límite gratuito)

- `AppLimits.NormalizationMaxFilesToScan = 1000` → límite REAL de archivos analizados.
- `AppLimits.NormalizationFreeLimitDisplay = 50` → límite PUBLICADO en la UI (solo texto de marketing; el escaneo real sigue el límite real).
- La fila compacta de límite (badge "Versión Gratuita" + texto en letra 11) se monta en runtime (`NormalizationPage` constructor) usando `AppLimits.NormalizationInfoBarTitle/Message`.

## Normalización (masterización por intensidad)

Selector `IntensityComboBox` en `NormalizationPage` con 3 perfiles (`MasteringIntensity` en `MasteringChain.cs`), por defecto **Hard Limiter**:

1. **Ligera** — cadena original por pico: DC blocker → HPF 30 Hz → EQ → compresor (−15 dB, 2:1) → limitador de pico clásico (−0.3 dB, +2 dB). Conserva la dinámica.
2. **Hard Limiter** — motor pro con **normalización por sonoridad a 2 pasadas**: mide **LUFS Integrated** (`LoudnessMeter`: K-weighting BS.1770-4, bloques 400 ms/75 % solape, gating −70/−10 LU), calcula `ganancia = −10 LUFS − LUFS_origen`, ejecuta la cadena, mide el LUFS real de salida y corrige (topes de seguridad). Cadena: front-end → compresor estéreo-enlazado (−16 dB, 2.5:1, atk 15 ms) → **`SoftClipperSampleProvider`** (tanh, umbral −1 dB) → **`TruePeakLimiterSampleProvider`** (lookahead 6 ms, detección true-peak 4× Catmull-Rom, release adaptativo 60 ms, estéreo-enlazado, techo **−1.0 dBTP**) → **dither TPDF** adaptado a la profundidad.
3. **Comercial EDM** — igual con compresor (−22 dB, 3.5:1, **atk 22 ms** para conservar el punch), clipper −2 dB, lookahead 5 ms, release 50 ms y objetivo **−8.5 LUFS**.

- Los 3 perfiles comparten el front-end (`MasteringChain.BuildInputConditioning` + `BuildEq`): **DC blocker** (~10 Hz) → **HPF 30 Hz** → EQ (graves/medios/agudos). Así nada de subinfrasónicos ni DC come headroom ni asimetra el clipper.
- `AudioNormalizer.NormalizeFile` mide el **pico y LUFS reales** del archivo de salida y los muestra en el mensaje de cada resultado (p. ej. `Hard Limiter · Pico −1.0 dB · LUFS −10.0`), para verificar la mejora sin abrir un DAW.

## Descarga de YouTube (detalle)

Módulo `Features/Downloader/`. Descarga el mejor audio de YouTube y lo encadena con la Normalización.

- **Motor on-demand, sin binarios en el instalador** (`ToolManager`): Python embebido firmado por la Python Software Foundation + wheels `yt-dlp` y `yt-dlp-ejs` de PyPI (código puro Unlicense; evita el `yt-dlp.exe` de PyInstaller que dispara el antivirus) + `deno` (runtime JS para los challenges) + `ffmpeg` LGPL (decodifica Opus a WAV). Todo en `%LOCALAPPDATA%\Remove_Top\tools`, con **auto-update** comparando la versión de PyPI, extracción **anti zip-slip** (verifica que la ruta quede dentro del destino) y borrado del **MOTW** (`File.Delete(path + ":Zone.Identifier")`).
- **`YtDlpService`**: ejecuta `python.exe -m yt_dlp` como `Process` (`CreateNoWindow`, stdout/stderr redirigidas en UTF-8) con `ArgumentList` (nunca concatenación → evita inyección), `--newline`, y plantilla de salida con **centinela** `after_move:onedj:%(filepath)s` para capturar la ruta final (admite espacios, que era el bug original). `-f bestaudio/best -x --audio-format wav` (Opus → WAV con ffmpeg; cae a muxed si no hay audio-only) con `--ffmpeg-location` a la ruta del exe. `--js-runtimes deno:*` + `--remote-components ejs:github`. Estrategia anti-bot: `--extractor-args "youtube:player_client=web_embedded,tv,web_safari,mweb"` + `--sleep-requests 1` (verificado: `web_embedded` da Opus 251 ≈133 kbps sin cookies; `default` da bot-check). Cancelación mata el árbol de procesos (`Kill(entireProcessTree: true)`); salvaguarda del archivo `.wav`/`.m4a` más reciente si no se imprimió la ruta.
- **Flujo** (`DownloaderPage`, ViewModel inline): Fase 0 `ToolManager.EnsureToolsAsync` (salida limpia si el motor no queda listo) → Fase 1 descarga secuencial por URL (fila con porcentaje en vivo) → Fase 2 `AudioNormalizer.ProcessFilesAsync` con perfil fijo **HardLimiter −1.0 dBFS** → `CorrectOutputNames` → borrado del WAV intermedio **solo si masterizó bien** (si no, se conserva para no perder nada). ProgressText narra cada fase ("Limpiando archivos temporales..."). Sin MasterizeCheckBox activado se conserva la descarga tal cual.
- **`DownloadErrorText`**: traduce los errores crudos de yt-dlp a mensajes simples sin códigos (bot-check, red, no disponible, 403, formato); el detalle técnico se registra en `crash.log` y también se muestra en la fila fallida como texto simple.
- **Popup de error** (`ErrorPopupOverlay`/`ErrorPopupCard` + `ErrorPopupShowStoryboard`): mismo patrón que Cuenta (velo `#66000000` que cierra al tocar + tarjeta que sube con `BounceEase`, borde del acento, icono `Warning` ámbar). Se eleva al terminar con fallos o si el motor no está listo; **"Intentar de nuevo"** (`ErrorPopupRetryButton`, sólido con el acento) reprocesa solo los enlaces en estado `Error` (refactor: `RunFlowAsync` compartido); "Cerrar" lo descarta.
- **UI**: acento azul marino `#19376D` centralizado en `Page.Resources` (`DownloaderAccentBrush/Soft/Light`); botón "Pegar" eliminado; botones de acción sólidos unificados (fondo marino, letras blancas) con hover blanco global (`Button*PointerOver/Pressed` en recursos); item de menú "Descargar" con icono `ArrowDownload` en blanco (el azul no se veía); check "Normalizar al descargar" arriba; subtítulo reducido (12 px) que indica la subcarpeta de salida; InfoBar permanente eliminado (queda como aviso contextual solo ante advertencias/errores).

## Organizar (detalle)

Módulo `Features/Organizer/` — reproduce una carpeta y mueve sus canciones a carpetas destino con arrastre. Acento rosa `#E84393`, ítem de menú Tag `organize` (icono `FolderArrowRight`) justo después de "Convertir formatos". Todo el contenido va dentro de **`ScrollViewer`** (patrón estándar de las páginas: cabecera Auto + contenido con scroll) para que la lista y el reproductor nunca queden colapsados con la ventana pequeña.

- **Origen**: `FileSourceControl` estándar con `ScanRecursive="True"` (recursiva, incluye subcarpetas) y `MaxFiles = AppLimits.OrganizerMaxFilesToScan` (1.000). Filtro `OrganizerService.IsSupportedFile` (11 extensiones de audio); el arrastre de página es el `DropTargetControl` normal. El escaneo lo hace el propio control (no hay `LoadFolderAsync`). El hint "Arrastra aquí" de la tarjeta se oculta al cargar archivos (`HideDropHintWhenLoaded`, default global) y vuelve con "Limpiar".
- **Reproductor** (`AudioPlayerBar`, reutilizable en `Features/AudioPreview/`): **visible mientras haya canciones** (se despliega bajo la cabecera en cuanto la lista tiene archivos y se colapsa cuando queda vacía). Sin forma de onda (`WaveformView`/`WaveformPeaks` eliminados del control — siguen vivos en Duplicados/Convertir/Normalizar) ni icono de nota: play arranca tras `LoadAsync` (antes `WaveformPeaks.ComputeAsync` decodificaba el archivo entero antes de sonar). `SyncPlaylist(_songs)` mantiene la playlist interna; si la pista actual desaparece, para y libera el archivo. `TrackIndexChanged` repagina, resalta la fila sonando **y refresca la paginación** (`UpdateUi`: si el avance automático cae en otra página, ◀/▶ se re-habilitan); avance automático dentro del control (`PlaybackEnded` → cola en `DispatcherQueue`). **Seek ágil**: scrub con **seek único al soltar** el pulgar (durante el arrastre solo se previsualiza el reloj; `FinishScrub` dispara un solo `SeekTo`) + `WaveOutEvent` con `DesiredLatency=100` / `NumberOfBuffers=3` (audio nuevo en ~50 ms en vez de 300 ms). La vista **no** se auto-desplaza al reproductor (quitado `StartBringIntoView`: se queda la atención en la lista para poder organizar/borrar).
- **Lista**: `SongItem` (DTO inmutable: ruta, nombre, índice 1-based absoluto). Paginación pura en `SongPager` (10 por página, `AppLimits.OrganizerPageSize`); `RebuildPageItems()` rellena el `ItemsSource` de la página actual, muestra/oculta el estado vacío, pone el contador ("N canciones" o "Mostrando N de M · máx. 1.000" si `Source.Truncated`) y selecciona la pista sonando. Cada fila es una **cajita** (Border 1 px, `CornerRadius=6`, fondo sutil, margen 2 px). **Clic en cualquier parte de la fila reproduce** (`IsItemClickEnabled="True"` + `SongList_ItemClick` → `PlaySongAsync`); el botón ▶ hace lo mismo (los botones internos se tragan el `ItemClick`, sin doble disparo); **clic en la fila que YA suena pausa/reanuda** (`PlaySongAsync` → `TogglePlayPause()` del `AudioPlayerBar`; evento `PlaybackStateChanged` del control con guard `_lastPlaying` en `UpdateUi`, y `Stop_Click` ahora refresca el estado) y el icono de la fila alterna **▶/Pausa** (`SongItem.IsPlaying` INPC con `PlayIconVisibility`/`PauseIconVisibility` superpuestos en el template `x:Bind OneWay`; `RefreshPlayingUi()` en la página pinta la nueva fila sin reconstruir la lista — fix del "salto" al cambiar de pista: `ItemsSource` in-place en la misma página); la **"x" gris de la izquierda** (columna `Auto` antes del número, `Icon="Dismiss"` 12 px + `TextFillColorSecondaryBrush`, calcada a la de los slots) **quita la canción de la lista** con `DismissSong_Click`: solo `_songs.RemoveAt` + `SyncPlaylist` + repaginado (el archivo NO se borra; si sonaba se libera; sesión — recargar la carpeta la vuelve a traer); ✕ rojo borra a la Papelera (`OrganizerService.DeleteAsync` → `RecycleBinHelper`; antes `StopAndClose()` si sonaba) con **confirmación en Flyout** (`OrganizerPage.Delete.cs`: tarjeta "¿Borrar «nombre»?" con [Borrar rojo] [Cancelar], **cierre automático a los 2 s = cancelar**; `InnerButton_Tapped` con `e.Handled=true`).
- **Renombrar (clic derecho)**: el `RightTapped` del `ListView` (**WinUI 3 no tiene `ItemRightTapped` en `ListView`** — es de UWP; el error de compilación se resolvió usando `RightTapped` y resolviendo el ítem en code-behind) sube por la visual tree hasta el `DataContext` `SongItem` y abre un `MenuFlyout` con **"Renombrar"** → popup **velo + tarjeta con `BounceEase`** (`RenamePopupOverlay`/`RenamePopupCard`, patrón de Descargas/Cuenta, borde y botón sólido en rosa `#E84393`, icono `Rename`). El TextBox edita solo la **base** del nombre (la extensión se muestra fija al lado, así nunca se rompe); Enter guarda, Escape o el velo cancelan. Validación en la página: nombre vacío, caracteres inválidos (`Path.GetInvalidFileNameChars`), "ya existe" (la colisión se resuelve en el servicio con `OrdinalIgnoreCase`, de modo que un rename **solo-de-case** no se marca como conflicto). `OrganizerService.RenameAsync` ejecuta `MoveRespectingCase` (dos pasos vía temporal `.onedj-rename-<GUID>.tmp` — mismo fix exFAT/FAT que `QuickRenamer`), libera antes el player si sonaba el archivo y, al guardar, actualiza `_songs[idx]`, `MoveJournal.RenameFile(oldPath, newPath)` (**para que el "deshacer" siga encontrando el archivo renombrado**), `SyncPlaylist` y muestra el toast "Renombrada". Si el nombre no cambió (ni el case), solo cierra el popup. Código en `OrganizerPage.Rename.cs` (partial).
- **Mover (drag interno)**: `List_DragItemsStarting` pone la ruta como texto (`StandardDataFormats.Text`); `DropTargetControl` la ignora (sin `StorageItems` → sin overlay). Cada slot acepta con `Slot_DragOver` (solo slots no vacíos y sin operación en curso, caption "Mover a X") y `Slot_Drop` → `MoveToSlotAsync`: valida que la canción siga en la lista y que no esté ya en esa carpeta, libera el player si sonaba, `OrganizerService.MoveAsync` (mismo volumen `File.Move` con fallback copia+borra; entre volúmenes copia+borra con rollback) y, si fue bien, registra `MoveRecord(OriginPath, CurrentPath, OriginIndex, MovedAt)` en `MoveJournal`, la quita de `_songs`, `SyncPlaylist` + repagina + estado "Movida".
- **Deshacer**: clic derecho en un slot (`Slot_RightTapped`) abre un `MenuFlyout` con las entradas del historial de SU pila (máx. `OrganizerHistoryVisibleEntries = 20`, "↩ nombre"; "…y N más" si hay más) + **"Deshacer último movimiento"**. `UndoRecordAsync`: si `CurrentPath` ya no existe retira el registro (aviso "obsoleto"); si no, `OrganizerService.UndoMoveAsync` devuelve el archivo a `OriginPath` (crea la carpeta con `Directory.CreateDirectory` si faltaba; falla si ya hay un archivo ahí), retira el registro de la pila y **reinserta la canción en `OriginIndex`** de `_songs` + repagina a su página.
- **Slots**: riel derecho **fijo de 300 px** (ColumnDefinitions `*,Auto`, no scrollea) con **7 slots verticales** (`AppLimits.OrganizerMaxFolderSlots = 7`, filas full-width `MinHeight=50`). `FolderSlot` (INPC) con `FolderPath` opcional e `IsDragOver` (resaltado rosa `#33E84393` + borde 2 px `#E84393` mientras se arrastra); el template usa `x:Bind Mode=OneWay` sin convertidores. `ClearDragHighlights()` apaga todos (Drop/DragLeave/`List_DragItemsStarting`/`Page_Unloaded`). Clic (`Slot_Tapped`) → `FolderPicker` con hwnd de `App.MainWindow` → asigna + `FolderSlotsStore.Save`; "x" (`RemoveSlot_Click`) → limpia el slot y `ForgetSlot` (borra su historial); "Limpiar todas" (`ClearSlots_Click`) → vacía todo + `_journal.Clear()`. **Solo las carpetas se persisten** (`organizer_slots.json`, lista de 7 posiciones, `null` = vacío, descarta rutas que ya no existen; `Load` es tolerante a JSON de 10 posiciones de versiones previas); el historial es de sesión.
- **Estados (toast)**: `ShowStatus(InfoBarSeverity, título, mensaje)` pinta un **`TeachingTip` nativo** (`StatusTip`, compacto `MaxWidth=260` `FontSize=11`) que **flota arriba a la derecha** (`PreferredPlacement = TeachingTipPlacementMode.TopRight` — **asignado en code-behind**: el parser XAML no admite valores multi-palabra del enum; el nombre WinUI 3 es `TopRight`, no el UWP `TopEdgeAlignedRight`) y **se cierra solo a los 2 s** (`_statusTimer`, reinicia si hay un estado nuevo; clic fuera lo cierra antes). **Color por severidad** (valor local pisa los Setters del style — verificado en `generic.xaml`): fondo oscuro + borde 2 px verde `#70AD47` (✓ éxito) / rojo `#E74C3C` (✕ error) / ámbar `#E67E22` (⚠ aviso) / azul `#5B9BD5` (ⓘ info). **Icono `FontIconSource` por acción** (el enum `Symbol` NO tiene `Warning`/`Info` ni el miembro es `MoveFolder` — es `MoveToFolder`): glifos Segoe Fluent verificados por la doc de Microsoft — severidad ✓ `E73E` / ✕ `E711` / ⚠ `E7BA` / ⓘ `E946`; acciones mover `E8DE`, papelera `E74D`, renombrar `E8AC`, deshacer `E7A7`, carpeta `E8B7`. `ShowStatus` acepta el parámetro opcional `glyph` y las llamadas lo pasan; los títulos/mensajes son **genéricos sin nombres de archivo** (el nombre solo en la confirmación de borrado). `TeachingTip` en WinUI 3 **no tiene `Severity`, `Icon` ni `Placement`** (son de UWP/InfoBar); tiene `IconSource` (admite `FontIconSource`) y `PreferredPlacement`.
- **Ciclo de vida**: guardas con `_isBusy` en todos los handlers (drop de origen, fila, slot); operaciones cancelables con un `CancellationTokenSource` renovable (`GetToken()`); `Page_Unloaded` cancela, `StopAndClose()` el player, cierra el flyout de borrado y el TeachingTip (para `_statusTimer`).
- **Sin marketing gratuito**: no hay badge "Versión Gratuita" ni textos de límite; el único aviso de tope es el contador real de la lista. Textos del encabezado desde `AppLimits.OrganizerPageTitle/Subtitle`.

## Límites de la versión gratuita (componente central)

**Todos los límites de las funcionalidades se definen en `Helpers/AppLimits.cs`** y se cambian manualmente ahí:

| Funcionalidad | Constante | Valor |
|---------------|-----------|-------|
| Normalización | `NormalizationFreeLimitDisplay` (publicado) · `NormalizationMaxFilesToScan` (real) | 50 · 1.000 |
| Renombrado masivo | `BatchRenameMaxPatterns` | 50 |
| Stems | `VocalRemovalMaxFilesPerBatch` | 1 |
| Duplicados | `DuplicatesMaxFilesToScan` · `DuplicatesMaxDeletionsPerRun` · `DuplicatesMinValidFileSizeBytes` | 1.000 · 1.000 · 6 KB |
| Etiquetas | `TagsMaxFilesToScan` | 1.000 |
| Descarga YouTube | `DownloaderMaxLinksPerBatch` | 20 |
| Convertidor Voz | `ConverterMaxFilesToScan` (real y publicado) | 50 |
| Organizar | `OrganizerMaxFilesToScan` (canciones de la carpeta origen) | 1.000 |

Las funcionalidades **consumen la lógica y los textos de UI desde `AppLimits`**: los servicios los usan en sus `Take(n)`/topes reales y las páginas montan los avisos de límite, contadores y descripciones en runtime desde las propiedades de texto (`AppLimits.NormalizationInfoBar*`, `DuplicatesInfoBar*`, `BatchRenameLimitMessage`, `VocalRemovalPageDescription`). Así los textos nunca se desincronizan de los límites reales. Para cambiar un límite, editar el valor aquí y recompilar.

Además de los límites, `AppLimits` centraliza los **textos del encabezado de cada página** (título, subtítulo) y el badge **"Versión Gratuita"** (`AppLimits.FreeBadgeText`): `NormalizationPageTitle/Subtitle`, `BatchRenamePageTitle/Subtitle`, `QuickRenamePageTitle/Subtitle`, `VocalRemovalPageTitle/Subtitle`, `DuplicatesPageTitle/Subtitle`, `TagsPageTitle/Subtitle`, `AccountPageTitle/Subtitle`. Cada página los monta en su constructor desde estas propiedades, por lo que todos los textos de las funcionalidades se cambian en un solo lugar. También `TagsClearInfoText`/`TagsReplaceInfoText` (descripciones de las pestañas de Etiquetas) y los avisos de la versión gratuita (`TagsInfoBarTitle`, `BatchRenameLimitMessage`, `BatchRenameFilesLimitMessage`, `QuickRenameLimitMessage`, `VocalRemovalPageDescription`), mostrados con badge + **letra reducida** (11-12 px).

### Identidad de la aplicación (branding)

También en `AppLimits` se centraliza la identidad de la app, para cambiar el nombre y textos de marca en un solo lugar:

| Constante | Valor | Dónde se usa |
|-----------|-------|--------------|
| `AppName` | `One Dj App` | Título de ventana, nombre del menú (`BrandNameText`), badges de marca de las 6 páginas (`BrandText`) |
| `AppSubtitle` | `Mejorador de Audio` | Subtítulo del menú (`BrandSubtitleText`) |
| `AppBrandSite` | `www.top-remix.com` | `SiteBrandText` (QuickRename) y `BrandSiteRun` (DuplicateRemoval). **No cambiar el dominio** |
| `AppDataFolderName` | `Remove_Top` | Carpeta de datos en `%LOCALAPPDATA%` (crash.log, patterns.json, models). Conservar para no perder datos |

El ejecutable se genera como `OneDjApp.exe` (AssemblyName en el csproj); el `RootNamespace` sigue siendo `Remove_Top`.

## Sugerencia de patrones con IA (BatchRename)

- `BatchRenamePage` usa `IPatternSuggestionProvider` (interfaz en `Features/BatchRename/PatternSuggestion.cs`): dado los patrones actuales + los primeros 10 nombres de archivos afectados, sugiere NUEVOS patrones a eliminar.
- **`GroqPatternSuggester`**: envía `{ patrones, archivos }` (solo los primeros 10 nombres base sin extensión de los archivos afectados) y pide hasta 10 patrones nuevos. La API key se configura en el cliente compartido.
- El proveedor usa el cliente HTTP `Helpers/TopRemixServerApiClient.cs` (endpoint/modelo/apiKey/configuración de conexión ahí).
- El flujo: la página envía patrones + primeros 10 nombres → el proveedor devuelve `PatternSuggestion` → el usuario aprueba con CheckBox → "Agregar aprobados" los incorpora a los patrones (persistiendo y recalculando la vista previa).

## Cuenta (verificación de correo y sugerencias)

- **Gate de verificación**: solo se admiten cuentas con correo verificado. `AuthService.LoginAsync` devuelve `LoginResult` — si `IsEmailVerified` es false NO abre la sesión y marca `RequiresEmailVerification`, pero **conserva el refresh token como "pendiente"** (el sign-in del paquete ya puebla `User.Info.IsEmailVerified`). `RegisterAsync` devuelve `RegisterResult` (`EmailVerificationSent`): crea la cuenta, envía el enlace y no deja sesión activa (token pendiente). `SendVerificationEmailAsync(email,password)` reenvía el enlace (re-sign-in → envío). `RestoreSession` abre sesión solo si el correo está verificado; si no, deja el token pendiente sin sesión activa.
- **Auto-login tras confirmar (sin deep link)**: el correo usa el enlace estándar de Firebase; el usuario confirma en el navegador y vuelve a la app. `AuthService.CompleteVerificationAsync` refresca el idToken con el refresh token guardado (sin volver a pedir la contraseña), consulta `accounts:getAccountInfo` (`FirebaseRestApi.IsEmailVerifiedAsync`) y, si `emailVerified` es true, marca la `UserInfo` local, la persiste y abre la sesión. `AccountPage` lo invoca con un `DispatcherTimer` de 5 s mientras hay verificación pendiente (`HasPendingVerification`), con tope de ~10 min, y también al cargar la página y al salir. Al loguearse automáticamente se muestran el perfil y las sugerencias.
- **Auto-creación en primer uso**: el login de una cuenta inexistente la crea automáticamente y envía el correo de verificación. `AuthService.LoginOrRegisterAsync` intenta `LoginAsync`; si falla con `INVALID_LOGIN_CREDENTIALS` (Google usa ese único código para correo inexistente y contraseña incorrecta), llama a `RegisterAsync` y devuelve `LoginResult.AccountCreated = true` (la UI muestra solo "Correo de verificación enviado" y arranca el polling de auto-login). Si el registro falla con `EMAIL_EXISTS`, la cuenta ya existía y la contraseña era incorrecta → se muestra "Correo o contraseña incorrectos.". Cualquier otro error (red, etc.) se propaga sin crear nada.
- **Envío del correo por REST**: el paquete `FirebaseAuthentication.net` v4 no expone el envío del correo de verificación, así que `FirebaseRestApi.SendVerificationEmailAsync` lo hace por la REST API de Identity Toolkit: `POST https://identitytoolkit.googleapis.com/v1/accounts:sendOobCode?key={ApiKey}` con `{ "requestType": "VERIFY_EMAIL", "idToken": "..." }`.
- **Sugerencias → Cloud Firestore por REST** (sin paquetes nuevos, sin gRPC): `FirebaseRestApi.AddSuggestionAsync(uid, email, message, idToken)` hace `POST https://firestore.googleapis.com/v1/projects/{ProjectId}/databases/(default)/documents/suggestions` con `Authorization: Bearer <idToken>` (ID auto-asignado) y campos `uid/email/message/createdAt` (timestampValue). `FirebaseConfig` centraliza `ProjectId` y `SuggestionsCollection`.
- **UI (AccountPage)**: panel ámbar (`AuthVerifyNotePanel`, con `ResendVerifyButton` "Reenviar enlace de verificación") cuando el login no se abre por verificación pendiente; panel verde (`AuthSuccessPanel`, título + subtítulo variables) tras registro o reenvío; sección **Sugerencias** (tarjeta `SuggestionsSection`, visible solo con sesión) con `TextBox` multiline `MaxLength=AppLimits.SuggestionsMaxLength` (1000), contador `n/1000`, botón teal `Icon.Send` + `ProgressRing` e `InfoBar` de éxito/error.
- **Requisito manual en Firebase Console** (no se puede hacer desde la app): crear la base de datos Firestore y las reglas de seguridad, p. ej. `match /suggestions/{document=**} { allow create: if request.auth != null && request.auth.token.email_verified == true; allow read, update, delete: if false; }`. Sin esto, el envío falla con un error mapeado (NOT_FOUND / PERMISSION_DENIED).
- Los errores de las REST APIs se traducen con `FirebaseRestApi.MapErrorCode/MapErrorStatus/MapHttpStatus` a mensajes amigables; `AuthService.GetAuthErrorMessage` también cubre `FirebaseApiException`.

## Auto-actualización (Velopack)

| Campo | Valor |
|-------|-------|
| **Paquete** | Velopack 1.2.* (NuGet) |
| **Versión actual** | `0.4.1` (en `Remove_Top.csproj`, `<Version>`) |
| **Fuente de updates** | GitHub Releases: `NavyHernandez/Remove_Top_Remix` |
| **Startup** | `VelopackApp.Build().SetAutoApplyOnStartup(true).Run()` en `App.xaml.cs:OnLaunched` |
| **Check** | `UpdateManager.CheckForUpdatesAsync()` → `UpdateInfo` o `null` |
| **Download** | `UpdateManager.DownloadUpdatesAsync(info, progress, ct)` con callback 0-100 |
| **Apply** | `UpdateManager.ApplyUpdatesAndRestart(info)` — reinicia y aplica |

### Flujo de actualización (usuario)
1. Pestaña **Cuenta** → "Buscar actualizaciones" → consulta GitHub Releases.
2. Si hay versión nueva: badge ámbar + botón **"Descargar vX.Y.Z"**.
3. Click en Descargar → ProgressRing con % → al llegar a 100% se aplica y reinicia.
4. Al reiniciar, `VelopackApp.Build().Run()` aplica los archivos descargados.

### Publicación de releases en GitHub
Para publicar una nueva versión, ejecutar el script `publish.ps1` desde la raíz del repo:

```powershell
# Publicar con versión del .csproj (0.3.1, etc.)
.\publish.ps1

# Forzar versión específica (p. ej. subir de minor/major manualmente)
.\publish.ps1 -Version "1.0.0"

# Solo empaquetar (sin subir a GitHub)
.\publish.ps1 -SkipUpload
```

El script automatiza:
1. `dotnet publish` (Release, win-x64, self-contained, **WindowsAppSDKSelfContained=true**)
2. `vpk pack` (crea .nupkg en `releases/`)
3. **Limpieza local de `releases/`**: borra los `.nupkg` (full y delta) de versiones anteriores — en `releases/` **SOLO queda la última versión**. Va DESPUÉS del pack a propósito (el delta se calcula contra el full anterior); no se tocan `Setup.exe`, `Portable.zip`, `RELEASES` ni manifiestos.
4. **Limpieza idempotente**: borra cualquier release/tag `v$Version` existente (incluidos drafts huérfanos) vía REST API antes de subir. Busca la release por **tag_name o por nombre** (vpk rechaza con "There is already an existing release named" cuando coincide el nombre aunque el tag sea distinto) y borra el tag en ambos formatos (`vX.Y.Z` y `X.Y.Z`). Así re-ejecutar con la misma versión nunca falla con "already exists".
5. `vpk upload github` (sube a GitHub Releases con token), mostrando la salida real de vpk. Se pasa **`--publish`** (sin ese flag vpk deja la release como **borrador** y el update no llega a los usuarios).

**Requisitos:** .NET 8 SDK + Velopack CLI (`dotnet tool install -g vpk`).
**Token:** via parámetro `-Token` o variable de entorno `GH_TOKEN` (no hardcodeado).

### Cómo hacer un NUEVO BUILD (empaquetado para otra PC)

Cuando el usuario pida "hacer un nuevo build" o "empaquetar para pasar a otras PC", el proceso correcto es:

1. **Subir la versión** en `Remove_Top/Remove_Top/Remove_Top.csproj` → `<Version>` (fuente única). Velopack exige versión mayor que la publicada (p. ej. `0.2.0 → 0.2.1`, `0.2.0 → 0.3.0`).
2. **Empaquetar** desde la raíz del repo (autorizado explícitamente por el usuario):
   ```powershell
   .\publish.ps1 -SkipUpload      # Solo genera el paquete en releases/ (sin subir a GitHub)
   ```
   (Para además subir a GitHub Releases: `.\publish.ps1` con `GH_TOKEN` definido.)
3. **El instalador para otra PC es `releases\OneDjApp-win-Setup.exe`** (doble clic → instala). También se generan `OneDjApp-<ver>-full.nupkg`, `OneDjApp-<ver>-delta.nupkg` (update/autoupdate de Velopack) y `OneDjApp-win-Portable.zip` (portátil).
4. **Verificar** que `releases\` contenga SOLO los archivos de la nueva versión (los `.nupkg` antiguos se borran automáticamente en el paso 3 del script) y que el Setup.exe tenga fecha actual.
5. **CI automático**: al pushear a `main`, el workflow `.github/workflows/publish.yml` ejecuta `publish.ps1` y sube la release a GitHub Releases (requiere el secret `GH_TOKEN` en GitHub).

> NUNCA sustituyas esto por un `dotnet build` a secas: un build normal no produce el instalador. El entregable instalable SIEMPRE es el `Setup.exe` de `releases/` generado por `publish.ps1`.

### Auto-bump de versión (CI)

El workflow decide la versión con **`max(csproj, auto-bump)`**:

1. Lee `<Version>` del `Remove_Top.csproj` (la versión "ordenada" por el dev).
2. Calcula **auto-bump** = último tag de GitHub + 1 al patch.
3. Publica:
   - **csproj > último tag** → usa el **csproj** (salto explícito de minor/major, p. ej. `0.3.9` → `0.4.0`).
   - **en otro caso** → usa el **auto-bump** (flujo normal: `v0.3.0` → `0.3.1`, etc.).

Detalles y lecciones (NO repetir):
- El cálculo del último tag **normaliza el prefijo `v`** (`git tag` → quitar `v` → `Sort-Object { [version]$_ }` → máximo). Un tag sin `v` no debe dejar el bump una versión atrás ni re-disparar una release existente (`vpk: There is already an existing release named...`).
- **Convención: los tags del repo son `vX.Y.Z`.**
- **Incidente 2026-09-24 (v0.4.0 → 0.3.10):** el workflow ANTIGUO ignoraba el csproj y solo hacía patch+1. Push con csproj `0.4.0` + último tag `v0.3.9` publicó `0.3.10`. El fix `max(csproj, auto-bump)` ya está en `publish.yml`.
- **Incidente previo (retag v0.4.0):** re-etiquetar una release **sin re-builderar** deja `releases.win.json` y los binarios anunciando la versión vieja. **NUNCA solo re-etiquetar**: siempre re-publicar con `publish.ps1 -Version X.Y.Z` (o dejar que el CI re-buildere).
- **Para subir de minor/major:** basta con poner `<Version>` mayor que el último tag en el csproj y pushear a `main`; el CI publica esa versión. Alternativa manual: `publish.ps1 -Version "0.5.0"`.
- Tras cada push, **verificar en el run del workflow la línea** `csproj=… | último tag=… -> publica …` y que el tag/release de GitHub coincida con el csproj.

### Higiene de releases en GitHub

- Se conservan solo las releases **≥ 0.3.6** (las anteriores se borran: releases + tags).
- Releases/tags viejos no aportan a Velopack (solo mira la última) y ensucian el historial.
- Al resolver un incidente de versión: borrar la release/tag incorrecta y **dejar que el CI publique de nuevo con re-build**; no re-etiquetar a mano.

### Workflow de branches

- **`main`** — única rama de trabajo y producción. Los releases de GitHub se publican automáticamente al pushear a `main` (push directo, sin PR obligatorio).
- **Protección**: `main` está protegida en GitHub con "Restrict who can push → solo `NavyHernandez`". Otros usuarios pueden abrir PRs (repo público), pero solo el dueño puede pushear o mergear.
- **Regla de push**: SOLO el usuario puede pedir que se empuje al repositorio. Los agentes NUNCA hacen push sin orden explícita.
- No hay rama `staging`; el desarrollo se hace en `main` (o en branches temporales que se fusionan directo).

### Orden standing: "empuja al repositorio"

Cuando el usuario diga **"empuja al repositorio"** (o "sube/pushea al repo"), con o sin número de versión, ejecuta SIEMPRE este checklist en orden (es una orden explícita: cubre documentar + versionar + empaquetar + commit + push):

1. **Documentar** — actualizar `AGENTS.md` (filas de funcionalidad afectadas), añadir entrada al final de `progress/history.md` (append-only), `progress/feature_list.json` si cambia el estado de alguna feature, y reescribir `Remove_Top/Assets/release_notes.txt` con las novedades de la versión.
2. **Versionar** — subir `<Version>` en `Remove_Top/Remove_Top.csproj` (patch +1 por defecto, o la versión exacta que indique el usuario, p. ej. "con la versión 0.3.2").
3. **Empaquetar** — ejecutar `.\publish.ps1 -SkipUpload` desde la raíz y verificar que `releases\OneDjApp-win-Setup.exe` tenga fecha actual (los artefactos de `releases/` están gitignoreados y el script deja solo la última versión; el Release de GitHub lo publica el CI).
4. **Commit + push a `main`** — mensaje claro (p. ej. `v0.3.2: ...`), luego `git push`. El workflow CI crea el tag y el Release en GitHub automáticamente.
5. **Reportar** — URL del commit/push y resumen de lo publicado.

## Cómo ejecutar

### Requisitos

- Visual Studio 2022 **17.12+** (para formato `.slnx`)
- .NET 8 SDK
- Windows App SDK Runtime (instalar con `winget install "Windows App SDK Runtime"`)
- Windows 10 build 19041+ (recomendado Windows 11)

### Desde Visual Studio

1. Abrir `Remove_Top.slnx`
2. Seleccionar plataforma **x64** en el combo "Solution Platform"
3. Seleccionar perfil **"Remove_Top (Unpackaged)"** en el menú de depuración
4. **F5** para compilar y ejecutar

### Desde terminal

```bash
cd Remove_Top\Remove_Top
dotnet build -c Debug -p:Platform=x64
bin\x64\Debug\net8.0-windows10.0.19041.0\win-x64\OneDjApp.exe
```

## Solución de problemas

### La ventana se abre y cierra inmediatamente

1. Revisar `%LOCALAPPDATA%\Remove_Top\crash.log`
2. Verificar que el perfil correcto sea "Unpackaged" (no "Package")
3. Verificar que la plataforma sea "x64" (no "x86")
4. Verificar que la app esté compilada con `WindowsAppSDKSelfContained=true` (el Runtime se empaqueta automáticamente):
   ```powershell
   winget list "Windows App Runtime"
   ```

### Los cambios de XAML no se reflejan al ejecutar

- Existen **dos salidas de build**: `bin/Debug/...` (AnyCPU / `dotnet build`) y `bin/x64/Debug/net8.0-windows10.0.19041.0/win-x64/` (Debug|x64). El usuario lanza con **F5 en Visual Studio (Debug|x64)**: para ver los cambios hay que compilar `-p:Platform=x64`.
- El csproj tiene `<DisableFastUpToDateCheck>true</DisableFastUpToDateCheck>` para forzar la recompilación XAML en cada F5.
- **Cerrar instancias de `OneDjApp.exe` en ejecución antes de compilar**: el ejecutable queda bloqueado y la compilación falla.

### Renombrar/capitalizar no cambia el nombre en disco (Edición Rápida)

- **Síntoma**: la preview (TextBox de la lista) muestra el nombre nuevo y el resumen dice "Se cambiaron N…", pero en Explorer el nombre no cambió.
- **Causa**: carpeta en **exFAT/FAT** y el cambio era **solo de mayúsculas/minúsculas** (típico al usar "Capitalizar Palabras"): `MoveFile` no aplica el cambio de case en FAT-like y aún devuelve éxito (bug del driver Windows).
- **Fix**: `QuickRenamer.MoveRespectingCase` hace rename en dos pasos vía temporal. Si un build viejo lo omite, renombrar con un cambio de contenido (o copiar a disco NTFS) confirma el diagnóstico. Verificar el sistema de archivos con `Get-Volume -DriveLetter X` o `fsutil fsinfo volumeinfo X:`.
- Las filas fallidas de un apply real muestran el motivo en la lista de errores ("en uso", "ya existe", "solo lectura").

### Recursos XAML no encontrados

Los recursos visuales de WinUI 3 deben estar en el diccionario `XamlControlsResources`.
Usar siempre recursos estándar como:
- `ControlElevationBorderBrush` (bordes)
- `LayerFillColorDefaultBrush` (fondos)
- `TextFillColorSecondaryBrush` (texto secundario)
- `SystemAccentColorBrush` (acento)

NO usar recursos como `CardBorderBrush` o `CardBackgroundFillColorDefaultBrush`
que no existen en todas las versiones de WinUI 3.

## Pruebas manuales

- Bibliotecas de prueba usadas: `F:\Musik\Corridos`, `F:\Musik\rokola\SEGUNDO ROSERO II`.
- Casos de referencia de la detección de duplicados:
  - **SameName por normalización:** `Jessi Uribe Sobreviviré` ↔ `JESSI URIBE - SOBREVIVIRE`.
  - **Difusa "1 letra":** `Segundo Rosero Incomprencion.wav` ↔ `Segundo rosero Incomprension.wav`; `Ni perdono ni olvido` ↔ `Ni Perdón Ni Olvido`.
  - **NO deben agruparse:** la serie "mosaico 1 / mosaico 2 / mosaico" (dígitos).
- Etiquetas: caso de **solo lectura** real en `F:\GS FARRA 23\SUCIO\98 - 7A - Dani Flow - LMPDGTO (Harmony Extended).mp3` (el módulo quita el atributo, borra tags + portada incrustada + `folder.jpg`).
- Edición Rápida: carpeta `F:\Musik\chicha\QUE CHUCHAQUI\MUJERES` (exFAT, 325 `.mp3` nombres mayormente en MAYÚSCULAS) — caso de referencia del fix solo-de-case: Capitalizar → Aplicar → verificar en Explorer que los nombres **sí** cambian en disco.

## Cómo agregar una nueva página

1. Crear una carpeta `Features/<Feature>/`
2. Crear archivos `NuevaPagina.xaml` y `NuevaPagina.xaml.cs` en esa carpeta (namespace `Remove_Top.Features.<Feature>`)
3. Agregar un `NavigationViewItem` en `MainWindow.xaml` con un Tag único
4. Agregar el case correspondiente en `MainWindow.xaml.cs` → `NavView_ItemInvoked`
5. Si recibe archivos/carpetas: envolver la raíz en `Controls/DropTargetControl` (con `AccentColor` del feature) y usar `Controls/FileSourceControl` para el origen (ver "Arrastre en toda la app").

## Cómo agregar un nuevo servicio

1. Crear archivo en la carpeta de su feature (`Features/<Feature>/`)
2. Definir clases de resultado y progreso (similar a `NormalizationResult` + `NormalizationProgress`)
3. Usar `IProgress<T>` para comunicación con la UI
4. Soporte de `CancellationToken` para cancelación

## Notas de compilación

- El proyecto usa `<WindowsPackageType>None</WindowsPackageType>` para modo unpackaged
- El proyecto usa `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>` para empaquetar el Windows App SDK Runtime con la app (el usuario final NO necesita instalarlo aparte)
- No requiere proyecto `.wapproj` separado
- Los binarios se generan en `bin\$(Platform)\$(Configuration)\`
- La compilación requiere .NET 8 SDK y Windows SDK 10.0.19041+

## Lectura de contexto (directa — sin ayudante HF)

**NO usar el ayudante HF (`bulk_read`)**: cada llamada consume toques/tokens y no da nada que `grep` + `read` por rangos no den mejor y más exacto (el resumen pierde el texto literal que `edit` necesita como `oldString`). Todo el contexto se lee **directo**: bitácora, código y consultas puntuales con snippets locales (cero coste de API).

**Receta fija de arranque:** toda sesión empieza así, en orden, sin verter archivos enteros al contexto:
```bash
# 1) Bitácora: qué se hizo recién (cola de history.md)
cat "progress/history.md" | tail -n 25

# 2) Estado de features SOLO si hace falta: consulta puntual (nunca cat completo)
python3 -c "import json;d=json.load(open('progress/feature_list.json',encoding='utf-8'));print('\n'.join(f\"#{f['id']} {f['name']}: {f['status']}\" for f in d['features']))"

# 3) El código de la tarea: grep dirigido + read por rangos (nunca archivo entero)
grep -rn "SimboloQueBusco" Remove_Top --include="*.cs" | head
# read archivo.cs  offset N  limit 90
```
Primero la bitácora (qué ya está hecho), después el código que toca. Costo fijo y mínimo en cada arranque.

**Reglas:**
- **Nunca volcar un archivo entero** al contexto (`cat archivo` sin pipe ni rango). Archivos `.json`/`.md` grandes → `grep`, `head|tail` con pipe, o `python3 -c` con filtro; código → `grep` + `read offset/limit`.
- Si el hook bloquea `read`/`cat` sin pipe (>350 líneas), usa bypass local: pipe `|`, `grep` o `read offset/limit`. **No** se llama al ayudante.
- **Spot-check anti-alucinación:** todo dato crítico (nombres de constantes, límites, versiones) se confirma con 1 `grep` antes de usarlo en código o docs. El snippet orienta; el `grep` decide.
- Texto grande `.md` (>350 líneas): leer por tramos con `read offset/limit` cortando por heading completo. Para **editar**, re-lee siempre el bloque exacto (un resumen nunca sirve como `oldString`).

**Snippets locales (procesamiento sin API, cero coste):**
```bash
# Headings + nº líneas de cualquier texto (define el plan de lectura)
python3 -c "import re,sys; p=sys.argv[1]; t=open(p,encoding='utf-8').read(); print('\n'.join(re.findall(r'^## .*',t,re.M))); print('lines',len(t.splitlines()))" "progress/history.md"

# Cola o rango concreto con pipe (siempre con |)
cat "progress/history.md" | head -n 80 | tail -n 40

# Símbolo concreto en el código (más eficiente que leer el archivo)
grep -rn "QuickRenameMaxFilesToScan\|QuickRenameLimitMessage" Remove_Top --include="*.cs" | head
# luego: read Remove_Top/Helpers/AppLimits.cs offset 100 limit 90

# Contar líneas antes de leer (decide estrategia)
wc -l AGENTS.md progress/history.md Remove_Top/Features/QuickRename/QuickRenamePage.xaml.cs
```
