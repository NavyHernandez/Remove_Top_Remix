using FluentIcons.Common;
using Remove_Top.Helpers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Text.RegularExpressions;

namespace Remove_Top.Features.BatchRename
{
    public class RenameResult
    {
        public string OriginalName { get; set; } = "";
        public string NewName { get; set; } = "";
        public bool Success { get; set; }
        public string Message { get; set; } = "";
        public Icon StatusIcon => Success ? Icon.CheckmarkCircle : Icon.DismissCircle;
    }

    public class RenameProgress
    {
        public int CurrentIndex { get; set; }
        public int TotalCount { get; set; }
        public string CurrentFile { get; set; } = "";
        public RenameResult? Result { get; set; }
        public double Percentage => TotalCount > 0 ? (double)CurrentIndex / TotalCount * 100.0 : 0;
    }

    /// <summary>Representa un patrón para eliminar, usado en la UI con chips.</summary>
    public class RenamePattern
    {
        public string Text { get; set; } = "";
        public override string ToString() => Text;
    }

    /// <summary>
    /// Servicio de renombrado masivo.
    /// Aplica múltiples patrones de búsqueda (case-insensitive) a los nombres
    /// de archivos dentro de una carpeta. Soporta extensiones de audio, video,
    /// imagen y documentos. Los archivos no soportados se saltan con mensaje.
    /// </summary>
    public class FileRenamer
    {
        private static readonly string[] AudioExtensions =
        [
            ".mp3", ".wav", ".flac", ".aac", ".m4a",
            ".ogg", ".wma", ".aiff", ".aif", ".wv"
        ];

        private static readonly string[] ImageExtensions =
        [
            ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".tiff", ".tif", ".webp", ".svg"
        ];

        private static readonly string[] VideoExtensions =
        [
            ".mp4", ".avi", ".mkv", ".mov", ".wmv", ".flv", ".webm", ".m4v", ".ts"
        ];

        private static readonly string[] DocumentExtensions =
        [
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".csv"
        ];

        private static readonly string[] AllExtensions =
            AudioExtensions.Concat(ImageExtensions).Concat(VideoExtensions).Concat(DocumentExtensions).ToArray();

        /// <summary>Límite real de archivos procesados (versión gratuita), centralizado en AppLimits.</summary>
        public const int MaxFilesToScan = AppLimits.BatchRenameMaxFilesToScan;

        /// <summary>
        /// Tamaño del lote de procesamiento: los archivos se mueven de 10 en
        /// 10 con un solo Task.Run por lote (en vez de uno por archivo), para
        /// no saturar el pool de hilos ni el hilo UI con lotes grandes.
        /// Con menos de 10 archivos hay un único lote parcial: todo se pinta
        /// en una pasada y ningún resultado se pierde.
        /// </summary>
        private const int ChunkSize = 10;

        /// <summary>Colapsa espacios múltiples (precompilado: se reutiliza en cada archivo del lote).</summary>
        private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);

        public static bool IsSupportedFile(string path)
        {
            var ext = Path.GetExtension(path)?.ToLowerInvariant();
            return ext != null && AllExtensions.Contains(ext);
        }

        /// <summary>
        /// Busca archivos que contengan ALGUNO de los patrones en su nombre.
        /// El escaneo es recursivo (incluye subcarpetas) y devuelve como máximo
        /// <see cref="MaxFilesToScan"/> archivos (versión gratuita).
        /// </summary>
        public static string[] GetAffectedFiles(string folderPath, string[] patterns)
            => GetAffectedFiles(folderPath, patterns, out _);

        /// <summary>
        /// Como <see cref="GetAffectedFiles(string, string[])"/> pero además
        /// expone <paramref name="totalFound"/> con el número TOTAL de archivos
        /// afectados (antes de aplicar el límite). Si totalFound supera el
        /// tamaño del array devuelto, el escaneo se truncó por el límite.
        /// </summary>
        public static string[] GetAffectedFiles(string folderPath, string[] patterns, out int totalFound)
        {
            totalFound = 0;
            if (!Directory.Exists(folderPath) || patterns.Length == 0)
                return [];

            try
            {
                // Patrones plegados una sola vez (minúsculas sin acentos).
                var foldedPatterns = patterns.Select(AccentFolder.Fold)
                                             .Where(p => p.Length > 0)
                                             .ToArray();

                var affected = Directory.EnumerateFiles(folderPath, "*.*", SearchOption.AllDirectories)
                    .Where(IsSupportedFile)
                    .Where(f =>
                    {
                        var name = AccentFolder.Fold(Path.GetFileNameWithoutExtension(f));
                        return foldedPatterns.Any(name.Contains);
                    })
                    .ToList();

                totalFound = affected.Count;
                return affected.Take(MaxFilesToScan).ToArray();
            }
            catch
            {
                return [];
            }
        }

        /// <summary>
        /// Filtra una lista ya obtenida de archivos, dejando solo los afectados
        /// por algún patrón (mismo criterio que la versión por carpeta, sin
        /// escanear el disco). Aplica el límite de <see cref="MaxFilesToScan"/>.
        /// </summary>
        public static string[] GetAffectedFiles(
            IEnumerable<string> files,
            string[] patterns,
            out int totalFound)
        {
            var affected = new List<string>();
            var foldedPatterns = patterns.Select(AccentFolder.Fold)
                                         .Where(p => p.Length > 0)
                                         .ToArray();
            foreach (var file in files)
            {
                if (!IsSupportedFile(file)) continue;
                var name = AccentFolder.Fold(Path.GetFileNameWithoutExtension(file));
                if (foldedPatterns.Any(name.Contains))
                    affected.Add(file);
            }

            totalFound = affected.Count;
            return affected.Take(MaxFilesToScan).ToArray();
        }

        /// <summary>
        /// Procesa los archivos aplicando todos los patrones a cada nombre.
        /// Reporta progreso mediante IProgress y soporta cancelación.
        /// Los archivos no soportados se omiten con mensaje informativo.
        /// </summary>
        public async Task ProcessFolderAsync(
            string folderPath,
            string[] patterns,
            IProgress<RenameProgress> progress,
            CancellationToken cancellationToken = default,
            bool replaceSeparatorsWithSpace = true)
        {
            if (!Directory.Exists(folderPath))
                throw new DirectoryNotFoundException($"No se encontró la carpeta: {folderPath}");

            if (patterns.Length == 0)
                throw new ArgumentException("Debe agregar al menos un patrón.");

            var files = GetAffectedFiles(folderPath, patterns);
            await ProcessFilesAsync(files, patterns, progress, cancellationToken, replaceSeparatorsWithSpace);
        }

        /// <summary>
        /// Procesa una lista ya calculada de archivos (con el límite gratuito
        /// ya aplicado) aplicando todos los patrones a cada nombre.
        /// Reporta progreso mediante IProgress y soporta cancelación.
        ///
        /// Rendimiento: trabaja por lotes de <see cref="ChunkSize"/> archivos
        /// (un Task.Run por lote en vez de uno por archivo) para no saturar el
        /// pool de hilos con lotes grandes (p. ej. 700 archivos = 70 saltos en
        /// vez de 1400). El reporte sigue siendo por archivo, así que la UI
        /// muestra el avance exacto (n/N) igual que antes.
        /// </summary>
        public async Task ProcessFilesAsync(
            string[] files,
            string[] patterns,
            IProgress<RenameProgress> progress,
            CancellationToken cancellationToken = default,
            bool replaceSeparatorsWithSpace = true)
        {
            int total = files.Length;
            int done = 0;

            for (int start = 0; start < total; start += ChunkSize)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Un solo salto al pool por lote: mueve hasta ChunkSize archivos
                // y devuelve sus resultados ya calculados.
                int end = Math.Min(start + ChunkSize, total);
                var chunk = await Task.Run(() =>
                {
                    var batch = new List<(string file, RenameResult result)>(end - start);
                    for (int i = start; i < end; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        RenameResult result;
                        try
                        {
                            result = RenameFile(files[i], patterns, replaceSeparatorsWithSpace);
                        }
                        catch (Exception ex)
                        {
                            result = new RenameResult
                            {
                                OriginalName = Path.GetFileName(files[i]),
                                NewName = "",
                                Success = false,
                                Message = $"ERROR: {ex.Message}"
                            };
                        }
                        batch.Add((files[i], result));
                    }
                    return batch;
                }, cancellationToken);

                // Reporte por archivo (orden original): la UI decide el ritmo
                // de pintado; el avance n/N siempre es exacto.
                foreach (var (file, result) in chunk)
                {
                    done++;
                    progress.Report(new RenameProgress
                    {
                        CurrentIndex = done,
                        TotalCount = total,
                        CurrentFile = Path.GetFileName(file),
                        Result = result
                    });
                }
            }
        }

        /// <summary>
        /// Elimina TODAS las ocurrencias del patrón del nombre, insensible a
        /// mayúsculas y acentos («CANCION» borra «canción»). Localiza cada
        /// tramo en la forma plegada (minúsculas sin acentos) y lo borra del
        /// nombre ORIGINAL traduciendo los índices con el mapa de
        /// <see cref="AccentFolder.FoldWithMap"/>; borra de derecha a
        /// izquierda para que los índices pendientes sigan válidos.
        /// Un patrón que pliega a vacío (p. ej. solo marcas combinantes) se
        /// ignora.
        /// </summary>
        private static string RemovePatternOccurrences(string name, string pattern)
        {
            var foldedPattern = AccentFolder.Fold(pattern);
            if (foldedPattern.Length == 0 || name.Length == 0) return name;

            var folded = AccentFolder.FoldWithMap(name, out var map);

            // Encuentra todas las ocurrencias no solapadas (avance por la
            // longitud del patrón, igual que String.Replace).
            var spans = new List<(int Start, int End)>();
            int at = 0;
            while ((at = folded.IndexOf(foldedPattern, at, StringComparison.Ordinal)) >= 0)
            {
                spans.Add((map[at], map[at + foldedPattern.Length - 1] + 1));
                at += foldedPattern.Length;
            }
            if (spans.Count == 0) return name;

            // Borra en el nombre original de derecha a izquierda; el fin se
            // acota a la longitud vigente por si dos tramos solaparon (defensa,
            // no debería ocurrir: el mapa de FormD es monótono).
            var sb = new StringBuilder(name);
            for (int i = spans.Count - 1; i >= 0; i--)
            {
                int start = spans[i].Start;
                if (start >= sb.Length) continue;
                int length = Math.Min(spans[i].End, sb.Length) - start;
                if (length > 0) sb.Remove(start, length);
            }

            return sb.ToString();
        }

        /// <summary>
        /// Indica si un patrón está compuesto SOLO por separadores (guiones
        /// bajos «_», guiones medios «-» y espacios). Con la opción de
        /// conservar separadores activa estos patrones no se borran: se
        /// convierten en espacio mediante <see cref="ReplaceSeparatorsWithSpace"/>.
        /// </summary>
        private static bool IsSeparatorOnly(string pattern)
        {
            if (string.IsNullOrEmpty(pattern)) return false;
            foreach (var c in pattern)
            {
                if (c != '_' && c != '-' && !char.IsWhiteSpace(c)) return false;
            }
            return true;
        }

        /// <summary>
        /// Convierte los guiones bajos y guiones medios del nombre en espacios
        /// (en vez de borrarlos), para que «Hola_mi_amor» quede «Hola mi amor»
        /// y no «Holamiamor». Los espacios repetidos se colapsan después.
        /// </summary>
        private static string ReplaceSeparatorsWithSpace(string name)
            => name.Replace('_', ' ').Replace('-', ' ');

        /// <summary>
        /// Renombra un archivo eliminando TODOS los patrones de su nombre (sin extensión).
        /// Si el nuevo nombre ya existe, agrega un contador "(1)", "(2)", etc.
        /// Si no hay cambios en el nombre, retorna Success=false sin mover el archivo.
        /// Con <paramref name="replaceSeparatorsWithSpace"/> los guiones bajos y
        /// medios se convierten en espacio en lugar de eliminarse.
        /// </summary>
        private RenameResult RenameFile(string filePath, string[] patterns, bool replaceSeparatorsWithSpace)
        {
            var dir = Path.GetDirectoryName(filePath)!;
            var nameWithoutExt = Path.GetFileNameWithoutExtension(filePath);
            var ext = Path.GetExtension(filePath);

            var newNameWithoutExt = nameWithoutExt;
            foreach (var pattern in patterns)
            {
                // Con la opción activa, un patrón que es solo separadores no se
                // borra: se deja para que el paso siguiente lo vuelva espacio.
                if (replaceSeparatorsWithSpace && IsSeparatorOnly(pattern)) continue;
                newNameWithoutExt = RemovePatternOccurrences(newNameWithoutExt, pattern);
            }
            if (replaceSeparatorsWithSpace)
                newNameWithoutExt = ReplaceSeparatorsWithSpace(newNameWithoutExt);
            newNameWithoutExt = newNameWithoutExt.Trim();
            // Colapsa espacios múltiples con el Regex precompilado (sin recompilar por archivo).
            newNameWithoutExt = WhitespaceRegex.Replace(newNameWithoutExt, " ");

            if (string.IsNullOrWhiteSpace(newNameWithoutExt))
            {
                return new RenameResult
                {
                    OriginalName = Path.GetFileName(filePath),
                    Success = false,
                    Message = "El nombre resultante quedaría vacío"
                };
            }

            if (newNameWithoutExt.Equals(nameWithoutExt, StringComparison.Ordinal))
            {
                return new RenameResult
                {
                    OriginalName = Path.GetFileName(filePath),
                    Success = false,
                    Message = "Ningún patrón coincide en el nombre"
                };
            }

            var newPath = Path.Combine(dir, newNameWithoutExt + ext);
            if (File.Exists(newPath))
            {
                var baseName = newNameWithoutExt;
                int counter = 1;
                while (File.Exists(Path.Combine(dir, baseName + ext)))
                {
                    baseName = $"{newNameWithoutExt} ({counter})";
                    counter++;
                }
                newPath = Path.Combine(dir, baseName + ext);
            }

            try
            {
                File.Move(filePath, newPath);
            }
            catch (UnauthorizedAccessException)
            {
                return new RenameResult
                {
                    OriginalName = Path.GetFileName(filePath),
                    Success = false,
                    Message = "Sin permisos para renombrar el archivo"
                };
            }
            catch (IOException)
            {
                return new RenameResult
                {
                    OriginalName = Path.GetFileName(filePath),
                    Success = false,
                    Message = "El archivo está en uso por otro programa"
                };
            }

            return new RenameResult
            {
                OriginalName = Path.GetFileName(filePath),
                NewName = Path.GetFileName(newPath),
                Success = true,
                Message = $"Renombrado → {Path.GetFileName(newPath)}"
            };
        }
    }
}
