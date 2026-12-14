using Remove_Top.Features.DuplicateRemoval.Detection;
using Remove_Top.Helpers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Remove_Top.Features.DuplicateRemoval
{
    /// <summary>
    /// Servicio de detección de archivos duplicados.
    /// Escanea de forma recursiva una o varias carpetas (máx. MaxFilesToScan)
    /// y agrupa el resultado ejecutando los detectores por prioridad:
    /// misma canción por nombre normalizado (SameName) → nombre contenido
    /// (SubsetMatch) → exactos por hash → HUELLA ACÚSTICA (Chromaprint) →
    /// palabra clave. Cada archivo cae en un único grupo. El hash SHA-256 solo
    /// se calcula (en paralelo) para los archivos NO reclamados por nombre y
    /// con tamaño repetido, lo que reduce mucho el trabajo en bibliotecas
    /// musicales (la mayoría de los duplicados comparten nombre); la huella
    /// acústica cubre después la misma GRABACIÓN con nombres y codificaciones
    /// distintas. Mantiene separada la detección de archivos dañados
    /// (&lt; MinValidFileSizeBytes).
    /// </summary>
    public class DuplicateScanner
    {
        /// <summary>
        /// Límite de archivos analizados por ejecución (versión gratuita).
        /// Valor centralizado en <see cref="AppLimits.DuplicatesMaxFilesToScan"/>.
        /// </summary>
        public const int MaxFilesToScan = AppLimits.DuplicatesMaxFilesToScan;

        /// <summary>
        /// Tamaño mínimo (en bytes) para considerar un archivo válido.
        /// Archivos menores se consideran probablemente dañados y se excluyen
        /// de la agrupación de duplicados (evita falsos positivos por hash de
        /// archivos vacíos). Valor centralizado en
        /// <see cref="AppLimits.DuplicatesMinValidFileSizeBytes"/>.
        /// </summary>
        public const int MinValidFileSizeBytes = (int)AppLimits.DuplicatesMinValidFileSizeBytes;

        /// <summary>Paso de notificación de progreso (archivos) para no saturar la UI.</summary>
        private const int ProgressStep = 25;

        /// <summary>
        /// Encuentra todos los archivos de la carpeta (búsqueda recursiva:
        /// incluye subcarpetas anidadas), tolerando errores de permisos.
        /// Excluye archivos basura de macOS (sidecars AppleDouble "._*" y
        /// ".DS_Store") que tienen contenido idéntico y provocarían
        /// falsos positivos de duplicados, y las salidas propias de la app
        /// (carpetas OneDj_*: normalizados y originales descargados), que no
        /// son parte de la biblioteca sino derivados de ella.
        /// </summary>
        public static string[] GetAllFiles(string folderPath)
        {
            if (!Directory.Exists(folderPath)) return [];

            try
            {
                return Directory.EnumerateFiles(folderPath, "*.*", SearchOption.AllDirectories)
                    .Where(p => !IsMacJunk(Path.GetFileName(p)) && !IsOneDjOutput(p))
                    .ToArray();
            }
            catch
            {
                return [];
            }
        }

        /// <summary>
        /// Indica si el nombre corresponde a un archivo basura de macOS
        /// (sidecar AppleDouble "._*" o índice ".DS_Store").
        /// </summary>
        private static bool IsMacJunk(string fileName) =>
            fileName.StartsWith("._", StringComparison.Ordinal) ||
            string.Equals(fileName, ".DS_Store", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Indica si la ruta está bajo una carpeta de salida propia (cualquier
        /// segmento "OneDj_*"): no se escanea para no marcar como duplicados
        /// los derivados (normalizados u originales conservados).
        /// </summary>
        private static bool IsOneDjOutput(string filePath)
        {
            var dir = Path.GetDirectoryName(filePath);
            if (string.IsNullOrEmpty(dir))
                return false;
            return dir.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(s => s.StartsWith("OneDj_", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Normaliza el nombre de un archivo para comparar duplicados por
        /// nombre (delegado en <see cref="NameNormalizer"/>).
        /// </summary>
        public static string NormalizeName(string filePath) => NameNormalizer.Normalize(filePath);

        /// <summary>
        /// Escanea la carpeta (incluyendo subcarpetas), analiza hasta
        /// MaxFilesToScan archivos y agrupa los duplicados: misma canción por
        /// nombre normalizado (SameName, marcados), nombre contenido
        /// (SubsetMatch), exactos por hash y la MISMA GRABACIÓN por huella
        /// acústica (AcousticMatch, marcados) entre lo que queda; los posibles
        /// por palabra clave cierran el pipeline. Los grupos por nombre,
        /// contenido y huella se verifican después con la duración real de los
        /// archivos de audio (DurationVerifier). Por rendimiento el hash
        /// SHA-256 solo se calcula para los archivos cuyo tamaño se repite
        /// entre los no reclamados por nombre, y en paralelo; las huellas
        /// Chromaprint solo se generan para el audio NO reclamado (viven solo
        /// en memoria durante el escaneo). Reporta fases y avance mediante
        /// IProgress y soporta cancelación.
        ///
        /// TODO el pipeline (enumeración, tamaños, detectores, hashes, huellas
        /// y duraciones) se ejecuta en un HILO DE FONDO: la UI queda
        /// responsive y el Progress&lt;T&gt; (que captura el SynchronizationContext
        /// de la UI) actualiza el texto de fase en vivo. Antes la enumeración y
        /// la detección corrían en el hilo de la UI, por lo que una carpeta
        /// grande/lenta dejaba la interfaz congelada en "Leyendo tamaños...".
        /// </summary>
        public Task<DuplicateScanResult> ScanAsync(
            string folderPath,
            IProgress<ScanProgress> progress,
            CancellationToken cancellationToken = default)
        {
            progress.Report(new ScanProgress { Phase = "Enumerando archivos..." });
            return Task.Run(() => ScanCoreAsync(folderPath, progress, cancellationToken), cancellationToken);
        }

        /// <summary>
        /// Núcleo del escaneo, ejecutado en un hilo de fondo por
        /// <see cref="ScanAsync"/>. Contiene el pipeline completo de detección.
        /// </summary>
        private static async Task<DuplicateScanResult> ScanCoreAsync(
            string folderPath,
            IProgress<ScanProgress> progress,
            CancellationToken cancellationToken)
        {
            var allFiles = GetAllFiles(folderPath);
            int totalFound = allFiles.Length;
            var files = allFiles.Take(MaxFilesToScan).ToArray();
            int total = files.Length;

            // Fase 1: leer el tamaño de cada archivo (rápido, sin hashear) y
            // precalcular una sola vez el nombre normalizado y sus palabras.
            var records = new FileRecord[total];
            for (int i = 0; i < total; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (ShouldReport(i, total))
                {
                    progress.Report(new ScanProgress
                    {
                        Phase = "Leyendo tamaños...",
                        Current = i + 1,
                        Total = total
                    });
                }
                records[i] = BuildRecord(files[i]);
            }

            var damagedRecords = records
                .Where(r => r.Size >= 0 && r.Size < MinValidFileSizeBytes)
                .ToArray();

            var valid = records.Where(r => r.Size >= MinValidFileSizeBytes).ToArray();

            // Detección por prioridad, optimizada para bibliotecas musicales:
            //   1) MISMA CANCIÓN por NOMBRE NORMALIZADO (barato: compara strings,
            //      sin hashear). "Pipe Bueno   Te Parece Poco" vs "PIPE BUENO -
            //      TE PARECE POCO" o "JESSI URIBE - SOBREVIVIRE" vs "Jessi Uribe
            //      Sobreviviré" caen aquí y quedan marcados como exactos.
            //   2) Exactos por HASH entre lo NO reclamado por nombre (solo tamaños
            //      repetidos, en paralelo). Captura duplicados byte-idénticos con
            //      nombres distintos.
            //   3) Posibles por PALABRA CLAVE entre lo restante.
            // Como el nombre explica la mayoría de los duplicados de una biblioteca
            // musical, se reduce drásticamente el número de hashes a calcular.
            progress.Report(new ScanProgress { Phase = "Agrupando por nombre..." });
            var byNameGroups = new NormalizedNameDetector().Detect(valid).ToList();
            var used = CollectPaths(byNameGroups);

            // Fase 1.5: nombre contenido — archivos donde todas las palabras del
            // nombre más corto aparecen en el más largo (subconjunto). Se ejecuta
            // después del nombre exacto y antes del hash.
            var remainingForSubset = valid.Where(r => !used.Contains(r.FilePath)).ToArray();
            progress.Report(new ScanProgress { Phase = "Detectando nombres contenidos..." });
            var subsetGroups = new SubsetNameDetector().Detect(remainingForSubset).ToList();
            used.UnionWith(CollectPaths(subsetGroups));

            var remainingForHash = valid.Where(r => !used.Contains(r.FilePath)).ToArray();

            // Solo se hashean los archivos cuyo tamaño se repite, porque un
            // archivo único en tamaño no puede tener un duplicado exacto.
            var toHash = remainingForHash
                .GroupBy(r => r.Size)
                .Where(g => g.Count() > 1)
                .SelectMany(g => g)
                .ToArray();

            if (toHash.Length > 0)
            {
                int totalHash = toHash.Length;
                int processed = 0;
                progress.Report(new ScanProgress
                {
                    Phase = "Calculando hashes (solo tamaños repetidos)..."
                });
                await Task.Run(() =>
                {
                    Parallel.For(0, totalHash, new ParallelOptions
                    {
                        MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount),
                        CancellationToken = cancellationToken
                    }, i =>
                    {
                        var record = toHash[i];
                        record.Hash = ComputeHash(record.FilePath);
                        int n = Interlocked.Increment(ref processed);
                        if (n == 1 || n == totalHash || n % ProgressStep == 0)
                        {
                            progress.Report(new ScanProgress
                            {
                                Phase = "Calculando hashes (solo tamaños repetidos)...",
                                Current = n,
                                Total = totalHash
                            });
                        }
                    });
                }, cancellationToken);
            }

            var exactByHashGroups = new ExactHashDetector().Detect(remainingForHash).ToList();
            used.UnionWith(CollectPaths(exactByHashGroups));

            // Fase 2.5: HUELLA ACÚSTICA (Chromaprint vía fpcalc) — captura la
            // MISMA GRABACIÓN con nombres y/o codificaciones distintas: el
            // hash falla (bytes distintos) y el nombre ni siquiera coincide.
            // Solo se analiza AUDIO no reclamado por las fases anteriores; si
            // no hay 2 archivos comparables, o no se puede aprovisionar fpcalc
            // (p. ej. sin conexión la primera vez), la fase se omite y los
            // archivos siguen el camino normal (palabra clave).
            IReadOnlyList<DuplicateGroup> acousticGroups = [];
            var remainingForAcoustic = valid
                .Where(r => !used.Contains(r.FilePath))
                .Where(r => DurationVerifier.IsAudioPath(r.FilePath))
                .ToArray();
            if (remainingForAcoustic.Length >= 2)
            {
                acousticGroups = await new AcousticFingerprintDetector()
                    .DetectAsync(remainingForAcoustic, progress, cancellationToken);
                used.UnionWith(CollectPaths(acousticGroups));
            }

            var remainingByKeyword = valid.Where(r => !used.Contains(r.FilePath)).ToArray();
            progress.Report(new ScanProgress { Phase = "Agrupando por palabras clave..." });
            var keywordGroups = new KeywordDetector().Detect(remainingByKeyword).ToList();

            // Verificación por duración de audio:
            //   - SameName (misma canción por nombre): adjunta la duración para
            //     mostrar y aplica una salvaguarda (duración MUY distinta > 2x
            //     degrade el ítem a desmarcado para evitar títulos idénticos de
            //     canciones distintas).
            //   - Keyword: elimina falsos positivos por duración muy distinta.
            //   - AcousticMatch (huella): confirma por tamaño o duración ±10 %
            //     (cubre radio-edits que comparten el prefijo analizado).
            var verified = await DurationVerifier.VerifyAsync(
                byNameGroups.Concat(subsetGroups).Concat(acousticGroups).Concat(keywordGroups).ToList(),
                progress,
                cancellationToken);

            var exactGroups = exactByHashGroups.Concat(
                verified.Where(g => g.Duplicates.Count > 0 &&
                    g.Duplicates[0].MatchKind == DuplicateMatchKind.SameName)).ToList();
            var possibleGroups = verified.Where(g => g.Duplicates.Count > 0 &&
                g.Duplicates[0].MatchKind != DuplicateMatchKind.SameName &&
                g.Duplicates[0].MatchKind != DuplicateMatchKind.SubsetMatch &&
                g.Duplicates[0].MatchKind != DuplicateMatchKind.AcousticMatch).ToList();
            var subsetGroupsResult = verified.Where(g => g.Duplicates.Count > 0 &&
                g.Duplicates[0].MatchKind == DuplicateMatchKind.SubsetMatch).ToList();
            var acousticGroupsResult = verified.Where(g => g.Duplicates.Count > 0 &&
                g.Duplicates[0].MatchKind == DuplicateMatchKind.AcousticMatch).ToList();

            return new DuplicateScanResult
            {
                // Exactos: hash + misma canción por nombre + nombre contenido +
                // huella acústica (los 4 son coincidencias de alta confianza).
                ExactGroups = exactGroups.Concat(subsetGroupsResult).Concat(acousticGroupsResult).ToList(),
                PossibleGroups = possibleGroups,
                DamagedFiles = DamagedFileDetector.Detect(damagedRecords),
                ScannedFiles = total,
                TotalFilesFound = totalFound
            };
        }

        /// <summary>
        /// Decide si se notifica el progreso en el paso <paramref name="index"/>
        /// (0-based): primero, último o cada ProgressStep archivos.
        /// </summary>
        private static bool ShouldReport(int index, int total) =>
            total <= 0 || index == 0 || index == total - 1 || index % ProgressStep == 0;

        /// <summary>Construye el registro de un archivo con sus datos precalculados.</summary>
        private static FileRecord BuildRecord(string filePath)
        {
            return new FileRecord
            {
                FilePath = filePath,
                Size = GetFileSize(filePath),
                NormalizedName = NameNormalizer.Normalize(filePath),
                Words = NameNormalizer.GetTitleWords(filePath)
            };
        }

        /// <summary>Reúne todas las rutas (keeper + duplicados) de los grupos.</summary>
        private static HashSet<string> CollectPaths(IEnumerable<DuplicateGroup> groups)
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var group in groups)
            {
                if (group.KeeperPath.Length > 0) paths.Add(group.KeeperPath);
                foreach (var duplicate in group.Duplicates)
                    paths.Add(duplicate.FilePath);
            }
            return paths;
        }

        /// <summary>Obtiene el tamaño de un archivo; -1 si no se puede leer.</summary>
        private static long GetFileSize(string path)
        {
            try
            {
                return new FileInfo(path).Length;
            }
            catch
            {
                return -1;
            }
        }

        /// <summary>Calcula el hash SHA-256 de un archivo.</summary>
        private static string ComputeHash(string path)
        {
            using var stream = File.OpenRead(path);
            using var sha = System.Security.Cryptography.SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(stream));
        }
    }
}
