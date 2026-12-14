using System.Globalization;

namespace Remove_Top.Helpers
{
    /// <summary>
    /// LÍMITES CENTRALIZADOS DE LA VERSIÓN GRATUITA.
    ///
    /// Este es el ÚNICO lugar donde se definen los límites de cada funcionalidad
    /// de la aplicación. Para cambiar manualmente cualquier límite basta con
    /// editar el valor de la constante correspondiente aquí abajo: toda la
    /// lógica de negocio (los <c>Take(n)</c>, comparaciones y topeos de cada
    /// servicio) y los textos de la UI (InfoBars, contadores y descripciones)
    /// se generan a partir de estas constantes, por lo que nunca se desincronizan.
    ///
    /// Convenciones de nombres:
    ///   - "FreeLimitDisplay"  → límite PUBLICADO en la UI (marketing).
    ///   - "MaxFilesToScan"    → límite REAL de procesamiento/escaneo.
    ///   - "Max...PerBatch"    → tope por lote de ejecución.
    ///   - "Min...Bytes"       → umbral técnico de validación de archivos.
    ///
    /// Si un límite se muestra formateado en la UI (p. ej. "1.000"), se usa la
    /// sobrecarga <see cref="N0(int)"/> para conservar el separador de miles.
    /// </summary>
    public static class AppLimits
    {
        // ====================================================================
        // IDENTIDAD DE LA APLICACIÓN (branding central)
        // ====================================================================

        /// <summary>
        /// Nombre de marca de la aplicación: título de ventana, menú de
        /// navegación y badges de cabecera de todas las páginas.
        /// CAMBIAR AQUÍ para renombrar la app en toda la UI.
        /// </summary>
        public const string AppName = "One Dj App";

        /// <summary>
        /// Subtítulo que acompaña al nombre en el menú de navegación.
        /// CAMBIAR AQUÍ (editable desde el módulo de límites).
        /// </summary>
        public const string AppSubtitle = "Organiza tu mundo musical";

        /// <summary>
        /// Sitio web de marca que se muestra en las páginas (no cambiar el
        /// dominio; solo centraliza el texto para editarlo en un solo lugar).
        /// </summary>
        public const string AppBrandSite = "www.top-remix.com";

        /// <summary>
        /// Nombre de la carpeta de datos persistente en %LOCALAPPDATA%.
        /// Se conserva "Remove_Top" para no perder patrones guardados
        /// (patterns.json) ni el modelo ONNX descargado.
        /// </summary>
        public const string AppDataFolderName = "Remove_Top";

        // ====================================================================
        // NORMALIZACIÓN (Features/Normalization)
        // ====================================================================

        /// <summary>
        /// Límite PUBLICADO de archivos para la versión gratuita. Solo es texto
        /// de marketing: se muestra en el InfoBar de la página de Normalización,
        /// pero el procesamiento real sigue el límite de
        /// <see cref="NormalizationMaxFilesToScan"/>.
        /// </summary>
        public const int NormalizationFreeLimitDisplay = 50;

        /// <summary>
        /// Límite REAL de archivos que se analizan/procesan por ejecución en la
        /// Normalización (AudioNormalizer). Por encima de esta cantidad el resto
        /// de archivos se omite.
        /// </summary>
        public const int NormalizationMaxFilesToScan = 1000;

        // ====================================================================
        // RENOMBRADO MASIVO (Features/BatchRename)
        // ====================================================================

        /// <summary>
        /// Máximo de patrones de texto que el usuario puede tener activos a la
        /// vez en el Renombrado Masivo. Los patrones se persisten en
        /// %LOCALAPPDATA%\Remove_Top\patterns.json y la UI los limita a este tope.
        /// </summary>
        public const int BatchRenameMaxPatterns = 50;

        /// <summary>
        /// Límite REAL de archivos que se procesan por ejecución en el
        /// Renombrado Masivo (FileRenamer). El escaneo es recursivo e incluye
        /// las subcarpetas; por encima de esta cantidad el resto se omite.
        /// </summary>
        public const int BatchRenameMaxFilesToScan = 1000;

        // ====================================================================
        // EDICIÓN RÁPIDA (Features/QuickRename)
        // ====================================================================

        /// <summary>
        /// Máximo de archivos .mp3/.wav que se listan por ejecución en la
        /// Edición Rápida (QuickRenamer). El escaneo es recursivo e incluye
        /// las subcarpetas; solo se muestran los primeros N archivos.
        /// </summary>
        public const int QuickRenameMaxFilesToScan = 1000;

        /// <summary>
        /// Máximo de caracteres del texto en "Agregar patrón" (Edición Rápida).
        /// Se aplica al TextBox del popup (MaxLength + contador).
        /// </summary>
        public const int QuickRenameMaxPatternLength = 15;

        // ====================================================================
        // EXTRACCIÓN DE STEMS (Features/VocalRemoval)
        // ====================================================================

        /// <summary>
        /// Máximo de canciones estéreo que se pueden procesar por lote en la
        /// Extracción de Stems (VocalSeparator). La UI encola hasta este número
        /// de archivos por ejecución (1 a la vez: menos memoria y el equipo
        /// se mantiene responsive).
        /// </summary>
        public const int VocalRemovalMaxFilesPerBatch = 1;

        /// <summary>
        /// Duración mínima (segundos) para mostrar la advertencia de
        /// canción larga en Stems: una canción muy larga aún puede tardar
        /// varios minutos en CPU. Solo es una advertencia, no bloquea.
        /// </summary>
        public const int VocalRemovalLongSongSeconds = 360;

        // ====================================================================
        // ETIQUETAS (Features/TagRemoval)
        // ====================================================================

        /// <summary>
        /// Límite REAL de archivos que se analizan/procesan por ejecución en
        /// Eliminar/Reemplazar Etiquetas (TagService). El escaneo es recursivo
        /// e incluye las subcarpetas; por encima de esta cantidad el resto de
        /// archivos se omite.
        /// </summary>
        public const int TagsMaxFilesToScan = 1000;

        // ====================================================================
        // ELIMINACIÓN DE DUPLICADOS (Features/DuplicateRemoval)
        // ====================================================================

        /// <summary>
        /// Límite REAL de archivos que se escanean por ejecución en la detección
        /// de duplicados (DuplicateScanner). Los archivos que superen esta
        /// cantidad se ignoran en el escaneo.
        /// </summary>
        public const int DuplicatesMaxFilesToScan = 1000;

        /// <summary>
        /// Máximo de archivos que se eliminan por ejecución en la Eliminación de
        /// Duplicados (DuplicateRemover). Se aplica tanto a la Papelera como al
        /// borrado definitivo.
        /// </summary>
        public const int DuplicatesMaxDeletionsPerRun = 1000;

        /// <summary>
        /// Tamaño mínimo (en bytes) para considerar válido un archivo en la
        /// detección de duplicados. Los archivos más pequeños se clasifican como
        /// "dañados" y se excluyen de la agrupación de duplicados (evita falsos
        /// positivos por hash de archivos vacíos).
        /// </summary>
        public const long DuplicatesMinValidFileSizeBytes = 6 * 1024;

        /// <summary>
        /// Similitud mínima (0..1) entre dos huellas acústicas (Chromaprint)
        /// para considerar que dos archivos son la MISMA grabación. 0.90 es
        /// conservador: las copias reales de una misma toma quedan muy por
        /// encima (bit error rate bajo) y canciones distintas muy por debajo.
        /// Se aplica además la verificación de tamaño/duración del escáner.
        /// </summary>
        public const double DuplicatesAcousticSimilarity = 0.90;

        /// <summary>
        /// Segundos de audio que analiza fpcalc por archivo para generar la
        /// huella acústica (flag -length). 60 s basta para distinguir
        /// grabaciones y cuesta la mitad que los 120 s por defecto de
        /// Chromaprint (la fase es CPU intensiva en bibliotecas grandes).
        /// </summary>
        public const int DuplicatesAcousticFingerprintSeconds = 60;

        /// <summary>
        /// Tope de lectura del previsualizador de documentos en Duplicados:
        /// bytes leídos de texto plano (o caracteres extraídos de Office) por
        /// archivo. Evita cargar documentos enormes en memoria.
        /// </summary>
        public const int DuplicatesDocumentPreviewMaxBytes = 256 * 1024;

        /// <summary>
        /// Tope de líneas mostradas por el previsualizador de documentos en
        /// Duplicados. Si el texto supera este número, se muestran solo las
        /// primeras N líneas.
        /// </summary>
        public const int DuplicatesDocumentPreviewMaxLines = 3000;

        // ====================================================================
        // DESCARGA DE YOUTUBE (Features/Downloader)
        // ====================================================================

        /// <summary>Título del encabezado de la página de Descarga.</summary>
        public const string DownloaderPageTitle = "Descargar de YouTube";

        /// <summary>
        /// Máximo de enlaces que se pueden procesar por descarga en la página
        /// de Descarga de YouTube (DownloaderPage). La UI bloquea al agregar
        /// por encima de este tope.
        /// </summary>
        public const int DownloaderMaxLinksPerBatch = 20;

        /// <summary>Subtítulo del encabezado de la página de Descarga (incluye dónde queda el archivo final).</summary>
        public const string DownloaderPageSubtitle =
            "Descarga el mejor audio de YouTube y lo normaliza. " +
            "El archivo final queda listo en la subcarpeta OneDj_Normalized.";

        /// <summary>Aviso de límite de enlaces en la Descarga de YouTube (junto al badge "Versión Gratuita").</summary>
        public static string DownloaderLimitMessage =>
            $"Hasta {N0(DownloaderMaxLinksPerBatch)} enlaces por descarga.";

        /// <summary>Título de la tarjeta opcional de cuenta de YouTube (Descarga).</summary>
        public const string YouTubeAccountTitle = "Cuenta de YouTube (opcional)";

        /// <summary>Nota de la cuenta de YouTube: recomienda secundaria y explica el beneficio.</summary>
        public const string YouTubeAccountNote =
            "Inicia sesión con tu cuenta para descargar videos con restricción de edad, " +
            "de miembros o cuando YouTube pida verificación. De preferencia usa una cuenta secundaria. " +
            "Tu contraseña solo se escribe en la página de Google.";

        /// <summary>Estado: sin cuenta conectada.</summary>
        public const string YouTubeAccountDisconnected = "Sin conectar";

        /// <summary>Estado: cuenta conectada y vigente.</summary>
        public const string YouTubeAccountConnected = "Conectada";

        /// <summary>Estado: la sesión caducó, hay que repetir el login.</summary>
        public const string YouTubeAccountExpired = "Sesión caducada, vuelve a conectar";

        /// <summary>Texto mientras se espera el login en el diálogo.</summary>
        public const string YouTubeAccountWaiting = "Esperando inicio de sesión…";

        /// <summary>Error genérico del diálogo de login.</summary>
        public const string YouTubeAccountError = "No se pudo abrir el inicio de sesión.";

        /// <summary>Botón conectar / desconectar cuenta.</summary>
        public const string YouTubeAccountConnect = "Conectar";
        /// <summary>Botón conectar / desconectar cuenta.</summary>
        public const string YouTubeAccountDisconnect = "Desconectar";

        /// <summary>Sugerencia ante fallos autenticables (edad/miembros/login).</summary>
        public const string YouTubeAccountSuggest =
            "Conecta tu cuenta de YouTube para este tipo de videos.";

        // ====================================================================
        // CONVERTIDOR VOZ (Features/Converter)
        // ====================================================================

        /// <summary>
        /// Límite REAL y PUBLICADO de archivos por lote en el Convertidor Voz
        /// (AudioConverter). A diferencia de otras páginas, aquí ambos coinciden:
        /// 50 archivos por ejecución; el resto se omite.
        /// </summary>
        public const int ConverterMaxFilesToScan = 50;

        /// <summary>Nombre de la subcarpeta donde quedan los archivos convertidos.</summary>
        public const string ConverterOutputFolderName = "OneDj_Convertidos";

        /// <summary>Título del encabezado de la página de Convertir Formatos.</summary>
        public const string ConverterPageTitle = "Convertir Formatos";

        /// <summary>Subtítulo del encabezado de la página de Convertir Formatos.</summary>
        public const string ConverterPageSubtitle =
            "Convierte OGG/MPEG a WAV o MP3 320 kbps en estéreo, con reducción de ruido y mejora de voz.";

        /// <summary>Aviso de límite del Convertidor Voz (junto al badge "Versión Gratuita").</summary>
        public static string ConverterLimitMessage =>
            $"Versión gratuita: hasta {N0(ConverterMaxFilesToScan)} archivos por lote.";

        // ====================================================================
        // ORGANIZAR (Features/Organizer)
        // ====================================================================

        /// <summary>
        /// Máximo de canciones de la carpeta origen que carga el Organizador
        /// (escaneo NO recursivo; FileSourceControl trunca con este tope).
        /// </summary>
        public const int OrganizerMaxFilesToScan = 1000;

        /// <summary>Canciones por página de la lista (paginación ◀ ▶).</summary>
        public const int OrganizerPageSize = 10;

        /// <summary>Slots fijos de carpetas destino en la franja inferior.</summary>
        public const int OrganizerMaxFolderSlots = 7;

        /// <summary>Entradas máximas del historial de movimientos que muestra el menú de un slot.</summary>
        public const int OrganizerHistoryVisibleEntries = 20;

        /// <summary>Título del encabezado de la página de Organizar.</summary>
        public const string OrganizerPageTitle = "Organizar";

        /// <summary>Subtítulo (descripción) del encabezado de la página de Organizar.</summary>
        public const string OrganizerPageSubtitle =
            "Arrastra una carpeta para organizar tus canciones.";

        // ====================================================================
        // TEXTOS DE LA UI (generados a partir de las constantes)
        // ====================================================================

        /// <summary>Formatea un número entero con separador de miles ("1.000").</summary>
        public static string N0(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

        /// <summary>Título del InfoBar de la página de Normalización.</summary>
        public static string NormalizationInfoBarTitle =>
            $"Versión gratuita: arrastra y analiza hasta {N0(NormalizationFreeLimitDisplay)} archivos";

        /// <summary>Mensaje del InfoBar de la página de Normalización.</summary>
        public static string NormalizationInfoBarMessage => "";

        /// <summary>Título del InfoBar de la página de Eliminación de Duplicados.</summary>
        public static string DuplicatesInfoBarTitle =>
            $"Versión gratuita: hasta {N0(DuplicatesMaxFilesToScan)} archivos";

        /// <summary>Mensaje del InfoBar de la página de Eliminación de Duplicados.</summary>
        public static string DuplicatesInfoBarMessage =>
            $"Se escanean hasta {N0(DuplicatesMaxFilesToScan)} archivos (incluye subcarpetas).";

        /// <summary>Aviso de límite de patrones en el Renombrado Masivo.</summary>
        public static string BatchRenameLimitMessage =>
            $"M\u00e1x. {BatchRenameMaxPatterns} patrones.";

        /// <summary>Aviso de límite de archivos en el Renombrado Masivo (junto al badge "Versión Gratuita").</summary>
        public static string BatchRenameFilesLimitMessage =>
            $"Hasta {N0(BatchRenameMaxFilesToScan)} archivos por ejecuci\u00f3n.";

        /// <summary>Aviso de límite de archivos en la Edición Rápida.</summary>
        public static string QuickRenameLimitMessage =>
            $"Se muestran los primeros {N0(QuickRenameMaxFilesToScan)} archivos .mp3/.wav.";

        /// <summary>Título del InfoBar de la página de Eliminar/Reemplazar Etiquetas.</summary>
        public static string TagsInfoBarTitle =>
            $"Versión gratuita: hasta {N0(TagsMaxFilesToScan)} archivos";

        /// <summary>Descripción de la página de Extracción de Stems.</summary>
        public static string VocalRemovalPageDescription =>
            $"Separa la canci\u00f3n en voz, bajo, melod\u00eda y bater\u00eda con IA. " +
            (VocalRemovalMaxFilesPerBatch == 1
                ? "Una canci\u00f3n a la vez."
                : $"M\u00e1x. {VocalRemovalMaxFilesPerBatch} canciones por lote.");

        // ====================================================================
        // TÍTULOS, SUBTÍTULOS Y BADGES DE LAS PÁGINAS
        // (textos del encabezado de cada funcionalidad, montados en runtime
        // por cada página para que se cambien en un solo lugar)
        // ====================================================================

        /// <summary>Texto del badge "Versión Gratuita" que acompaña a los avisos de límite.</summary>
        public const string FreeBadgeText = "Versión Gratuita";

        /// <summary>Título del encabezado de la página de Normalización.</summary>
        public const string NormalizationPageTitle = "Normalización de Audio";

        /// <summary>Subtítulo del encabezado de la página de Normalización.</summary>
        public const string NormalizationPageSubtitle =
            "Ajusta el nivel de pico de todos los archivos de audio a un objetivo común (dBFS).";

        /// <summary>Título del encabezado de la página de Renombrado Masivo.</summary>
        public const string BatchRenamePageTitle = "Renombrado Masivo";

        /// <summary>Subtítulo del encabezado de la página de Renombrado Masivo.</summary>
        public const string BatchRenamePageSubtitle =
            "Elimina texto específico del nombre de archivos. Soporta audio, video, imagen y documentos.";

        /// <summary>Título del encabezado de la página de Edición Rápida.</summary>
        public const string QuickRenamePageTitle = "Edición Rápida de Nombres";

        /// <summary>Subtítulo del encabezado de la página de Edición Rápida.</summary>
        public const string QuickRenamePageSubtitle =
            "Lista los archivos .mp3 y .wav de la carpeta y edita sus nombres de forma rápida.";

        /// <summary>Título del encabezado de la página de Extracción de Stems.</summary>
        public const string VocalRemovalPageTitle = "Stems \u2014 4 pistas";

        /// <summary>
        /// Subtítulo del encabezado de la página de Extracción de Stems
        /// (alias de <see cref="VocalRemovalPageDescription"/>, que ya incluye
        /// el máximo de canciones por lote).
        /// </summary>
        public static string VocalRemovalPageSubtitle => VocalRemovalPageDescription;

        /// <summary>Título del encabezado de la página de Eliminación de Duplicados.</summary>
        public const string DuplicatesPageTitle = "Eliminación de Duplicados";

        /// <summary>Subtítulo del encabezado de la página de Eliminación de Duplicados.</summary>
        public const string DuplicatesPageSubtitle =
            "Escanea una carpeta (incluye subcarpetas), detecta duplicados, posibles y archivos dañados";

        /// <summary>Título del encabezado de la página de Eliminar/Reemplazar Etiquetas.</summary>
        public const string TagsPageTitle = "Eliminar y reemplazar etiquetas";

        /// <summary>Subtítulo del encabezado de la página de Eliminar/Reemplazar Etiquetas.</summary>
        public const string TagsPageSubtitle =
            "Borra o reemplaza las etiquetas (título, artista, álbum, portada...) de tus archivos de audio.";

        /// <summary>Descripción de la tarjeta "Eliminar etiquetas".</summary>
        public static string TagsClearInfoText =>
            "Borra TODAS las etiquetas de los archivos cargados (título, artista, álbum, género, " +
            "comentario...) y la imagen de portada incrustada. También elimina las portadas externas " +
            "de la carpeta (folder.jpg, cover.jpg, front.jpg, back.jpg). La operación no se puede deshacer.";

        /// <summary>Descripción de la tarjeta "Reemplazar etiquetas".</summary>
        public static string TagsReplaceInfoText =>
            "Escribe los valores nuevos: se aplicarán a TODOS los archivos cargados. " +
            "Los campos que dejes vacíos se limpian.";

        /// <summary>Título del encabezado de la página Cuenta (perfil/uso/actualizaciones).</summary>
        public const string AccountPageTitle = "Cuenta";

        /// <summary>Subtítulo del encabezado de la página Cuenta.</summary>
        public const string AccountPageSubtitle =
            "Tu perfil, el estado de la aplicación y las estadísticas de tu uso.";

        /// <summary>Máximo de caracteres permitidos en el cuadro de sugerencias (página Cuenta).</summary>
        public const int SuggestionsMaxLength = 1000;

        /// <summary>Título de la sección de sugerencias de la página Cuenta.</summary>
        public const string SuggestionsTitle = "Sugerencias y feedback";

        /// <summary>Subtítulo de la sección de sugerencias de la página Cuenta.</summary>
        public const string SuggestionsSubtitle =
            "Tu opinión nos ayuda a mejorar One Dj App. Cuéntanos qué te gustaría añadir o qué encontramos mal.";
    }
}
