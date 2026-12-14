using Remove_Top.Helpers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Remove_Top.Features.Organizer
{
    /// <summary>Resultado de una operación simple (mover / borrar / deshacer).</summary>
    public sealed record OrganizerOpResult(bool Success, string? Error = null)
    {
        public static readonly OrganizerOpResult Ok = new(true);
        public static OrganizerOpResult Fail(string error) => new(false, error);
    }

    /// <summary>Resultado del renombrado (incluye la ruta final para actualizar lista/historial).</summary>
    public sealed record RenameOpResult(bool Success, string? NewPath = null, string? Error = null)
    {
        public static RenameOpResult Ok(string newPath) => new(true, newPath);
        public static RenameOpResult Fail(string error) => new(false, null, error);
    }

    /// <summary>Resultado de una canción dentro de un movimiento en lote.</summary>
    public sealed record MoveOutcome(string SourcePath, string? DestPath, string? Error)
    {
        public bool Success => DestPath != null;
    }

    /// <summary>
    /// Servicio del Organizador: movimiento de canciones a carpetas destino
    /// (con soporte entre volúmenes), borrado a la Papelera de Windows y
    /// deshacer de un movimiento. El escaneo del origen lo hace
    /// FileSourceControl (filtro + tope de 1.000 en AppLimits); aquí solo
    /// vive la lógica de disco. Cada operación es cancelable y sus fallos se
    /// traducen a mensajes simples (el detalle va a crash.log).
    /// </summary>
    public class OrganizerService
    {
        /// <summary>Extensiones de audio que acepta el Organizador (filtro + selector del origen).</summary>
        public static readonly string[] SupportedExtensions =
            [".mp3", ".wav", ".flac", ".m4a", ".aac", ".ogg", ".wma", ".aiff", ".aif", ".wv", ".opus"];

        /// <summary>Indica si un archivo es de audio soportado (filtro del origen).</summary>
        public static bool IsSupportedFile(string path)
        {
            var ext = Path.GetExtension(path)?.ToLowerInvariant();
            return ext != null && Array.IndexOf(SupportedExtensions, ext) >= 0;
        }

        /// <summary>
        /// Mueve una canción a la carpeta destino. En el mismo volumen usa
        /// File.Move (rápido, sin copia); entre volúmenes hace copia + borrado.
        /// Valida existencia, colisión de nombre y permisos con mensajes simples.
        /// </summary>
        public Task<OrganizerOpResult> MoveAsync(string sourceFile, string destFolder, CancellationToken ct) =>
            Task.Run(() =>
            {
                try
                {
                    ct.ThrowIfCancellationRequested();
                    if (!File.Exists(sourceFile))
                        return OrganizerOpResult.Fail("La canción ya no existe en el disco.");
                    if (!Directory.Exists(destFolder))
                        return OrganizerOpResult.Fail("La carpeta destino ya no existe.");

                    string fileName = Path.GetFileName(sourceFile);
                    string destPath = Path.Combine(destFolder, fileName);

                    if (string.Equals(Path.GetFullPath(sourceFile), Path.GetFullPath(destPath),
                            StringComparison.OrdinalIgnoreCase))
                        return OrganizerOpResult.Fail("La canción ya está en esa carpeta.");

                    if (File.Exists(destPath))
                        return OrganizerOpResult.Fail("Ya existe una canción con ese nombre en la carpeta destino.");

                    MoveCore(sourceFile, destPath);
                    return OrganizerOpResult.Ok;
                }
                catch (UnauthorizedAccessException)
                {
                    return OrganizerOpResult.Fail("Sin permisos para mover la canción.");
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    App.Log("OrganizerService.Move", $"{sourceFile} -> {destFolder} :: {ex.Message}");
                    return OrganizerOpResult.Fail("No se pudo mover la canción.");
                }
            }, ct);

        /// <summary>
        /// Mueve varias canciones a la MISMA carpeta destino en una sola
        /// operación (selección múltiple). Valida el lote completo antes de
        /// tocar el disco y luego ejecuta con hasta 4 movimientos en paralelo:
        /// en el mismo volumen <c>File.Move</c> es casi instantáneo, y entre
        /// volúmenes las copias concurrentes aprovechan mejor el disco/USB.
        /// Devuelve un resultado por canción, en el mismo orden que la entrada.
        /// </summary>
        public Task<IReadOnlyList<MoveOutcome>> MoveManyAsync(
            IReadOnlyList<string> sourceFiles,
            string destFolder,
            IProgress<(int Done, int Total)>? progress,
            CancellationToken ct) =>
            Task.Run<IReadOnlyList<MoveOutcome>>(async () =>
            {
                var outcomes = new MoveOutcome[sourceFiles.Count];
                if (!Directory.Exists(destFolder))
                {
                    for (int i = 0; i < sourceFiles.Count; i++)
                        outcomes[i] = new MoveOutcome(sourceFiles[i], null, "La carpeta destino ya no existe.");
                    return outcomes;
                }

                string destFull = Path.GetFullPath(destFolder);
                var reservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var toMove = new List<int>();

                // Validación previa (secuencial y barata): existencia, mismo
                // destino, colisión con archivos ya presentes y nombres
                // repetidos dentro del propio lote (para que la copia en
                // paralelo no choque consigo misma).
                for (int i = 0; i < sourceFiles.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    string source = sourceFiles[i];
                    try
                    {
                        if (!File.Exists(source))
                        {
                            outcomes[i] = new MoveOutcome(source, null, "La canción ya no existe en el disco.");
                            continue;
                        }

                        string fileName = Path.GetFileName(source);
                        string destPath = Path.Combine(destFull, fileName);

                        if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(destPath),
                                StringComparison.OrdinalIgnoreCase))
                        {
                            outcomes[i] = new MoveOutcome(source, null, "La canción ya está en esa carpeta.");
                            continue;
                        }
                        if (File.Exists(destPath))
                        {
                            outcomes[i] = new MoveOutcome(source, null, "Ya existe una canción con ese nombre en la carpeta destino.");
                            continue;
                        }
                        if (!reservedNames.Add(fileName))
                        {
                            outcomes[i] = new MoveOutcome(source, null, "Otra canción del lote tiene el mismo nombre.");
                            continue;
                        }

                        toMove.Add(i);
                    }
                    catch (Exception ex)
                    {
                        App.Log("OrganizerService.MoveMany", $"{source} :: {ex.Message}");
                        outcomes[i] = new MoveOutcome(source, null, "No se pudo mover la canción.");
                    }
                }

                int done = 0;
                int total = toMove.Count;
                if (total == 0)
                    return outcomes;
                progress?.Report((0, total));

                var options = new ParallelOptions
                {
                    MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount, 1, 4),
                    CancellationToken = ct
                };

                await Parallel.ForEachAsync(toMove, options, (i, token) =>
                {
                    token.ThrowIfCancellationRequested();
                    string source = sourceFiles[i];
                    string destPath = Path.Combine(destFull, Path.GetFileName(source));
                    try
                    {
                        MoveCore(source, destPath);
                        outcomes[i] = new MoveOutcome(source, destPath, null);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (UnauthorizedAccessException)
                    {
                        outcomes[i] = new MoveOutcome(source, null, "Sin permisos para mover la canción.");
                    }
                    catch (Exception ex)
                    {
                        App.Log("OrganizerService.MoveMany", $"{source} -> {destFolder} :: {ex.Message}");
                        outcomes[i] = new MoveOutcome(source, null, "No se pudo mover la canción.");
                    }

                    progress?.Report((Interlocked.Increment(ref done), total));
                    return ValueTask.CompletedTask;
                });

                return outcomes;
            }, ct);

        /// <summary>
        /// Envía una canción a la Papelera de Windows (recuperable). Quita el
        /// atributo de solo lectura primero para que la operación no falle.
        /// </summary>
        public Task<OrganizerOpResult> DeleteAsync(string file, CancellationToken ct) =>
            Task.Run(() =>
            {
                try
                {
                    ct.ThrowIfCancellationRequested();
                    if (!File.Exists(file))
                        return OrganizerOpResult.Fail("La canción ya no existe en el disco.");

                    EnsureWritable(file);
                    RecycleBinHelper.SendToRecycleBin(file);
                    return OrganizerOpResult.Ok;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    App.Log("OrganizerService.Delete", $"{file} :: {ex.Message}");
                    return OrganizerOpResult.Fail("No se pudo borrar la canción.");
                }
            }, ct);

        /// <summary>
        /// Devuelve una canción movida a su carpeta original (deshacer). Si la
        /// carpeta de origen ya no existe, la vuelve a crear. La lista de la
        /// página se reintegra aparte, en el mismo índice que tenía.
        /// </summary>
        public Task<OrganizerOpResult> UndoMoveAsync(MoveRecord record, CancellationToken ct) =>
            Task.Run(() =>
            {
                try
                {
                    ct.ThrowIfCancellationRequested();
                    if (!File.Exists(record.CurrentPath))
                        return OrganizerOpResult.Fail("La canción movida ya no existe en la carpeta destino.");
                    if (File.Exists(record.OriginPath))
                        return OrganizerOpResult.Fail("Ya hay un archivo en la ubicación original.");

                    string? originDir = Path.GetDirectoryName(record.OriginPath);
                    if (string.IsNullOrEmpty(originDir))
                        return OrganizerOpResult.Fail("Ubicación original inválida.");
                    Directory.CreateDirectory(originDir);

                    EnsureWritable(record.CurrentPath);

                    bool sameVolume = string.Equals(
                        Path.GetPathRoot(record.CurrentPath), Path.GetPathRoot(record.OriginPath),
                        StringComparison.OrdinalIgnoreCase);

                    if (sameVolume)
                    {
                        try
                        {
                            File.Move(record.CurrentPath, record.OriginPath);
                        }
                        catch (IOException)
                        {
                            CopyThenDelete(record.CurrentPath, record.OriginPath);
                        }
                    }
                    else
                    {
                        CopyThenDelete(record.CurrentPath, record.OriginPath);
                    }

                    return OrganizerOpResult.Ok;
                }
                catch (UnauthorizedAccessException)
                {
                    return OrganizerOpResult.Fail("Sin permisos para devolver la canción.");
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    App.Log("OrganizerService.UndoMove", $"{record} :: {ex.Message}");
                    return OrganizerOpResult.Fail("No se pudo deshacer el movimiento.");
                }
            }, ct);

        /// <summary>
        /// Renombra una canción en su misma carpeta (nombre completo con
        /// extensión). Valida existencia, colisión y caracteres inválidos con
        /// mensajes simples. Los renombres SOLO-de-case (mayúsculas/minúsculas)
        /// se hacen en dos pasos vía temporal, porque en exFAT/FAT
        /// <c>File.Move</c> no aplica el cambio y aun así devuelve éxito
        /// (mismo fix que QuickRename).
        /// </summary>
        public Task<RenameOpResult> RenameAsync(string sourceFile, string newNameWithExtension, CancellationToken ct) =>
            Task.Run(() =>
            {
                try
                {
                    ct.ThrowIfCancellationRequested();
                    if (!File.Exists(sourceFile))
                        return RenameOpResult.Fail("La canción ya no existe en el disco.");

                    string? dir = Path.GetDirectoryName(sourceFile);
                    if (string.IsNullOrEmpty(dir))
                        return RenameOpResult.Fail("Ubicación de la canción inválida.");

                    string newPath = Path.Combine(dir, newNameWithExtension);

                    // Sin cambio real (misma ruta, incluido el case).
                    if (string.Equals(Path.GetFullPath(sourceFile), Path.GetFullPath(newPath),
                            StringComparison.Ordinal))
                        return RenameOpResult.Ok(sourceFile);

                    // Colisión real (File.Exists es case-insensitive en Windows,
                    // por eso un rename solo-de-case NO se marca como conflicto).
                    if (File.Exists(newPath) &&
                        !string.Equals(sourceFile, newPath, StringComparison.OrdinalIgnoreCase))
                        return RenameOpResult.Fail("Ya existe un archivo con ese nombre en esta carpeta.");

                    EnsureWritable(sourceFile);
                    MoveRespectingCase(sourceFile, newPath);
                    return RenameOpResult.Ok(newPath);
                }
                catch (UnauthorizedAccessException)
                {
                    return RenameOpResult.Fail("Sin permisos para renombrar la canción.");
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    App.Log("OrganizerService.Rename", $"{sourceFile} -> {newNameWithExtension} :: {ex.Message}");
                    return RenameOpResult.Fail("No se pudo renombrar la canción.");
                }
            }, ct);

        /// <summary>
        /// Movimiento físico de un archivo ya validado: mismo volumen usa
        /// <c>File.Move</c> (renombre, sin copia); entre volúmenes copia+borra.
        /// </summary>
        private static void MoveCore(string sourceFile, string destPath)
        {
            EnsureWritable(sourceFile);

            bool sameVolume = string.Equals(
                Path.GetPathRoot(sourceFile), Path.GetPathRoot(destPath),
                StringComparison.OrdinalIgnoreCase);

            if (sameVolume)
            {
                try
                {
                    File.Move(sourceFile, destPath);
                }
                catch (IOException)
                {
                    // Defender/reparse points u otros casos raros: copia+borra.
                    CopyThenDelete(sourceFile, destPath);
                }
            }
            else
            {
                CopyThenDelete(sourceFile, destPath);
            }
        }

        /// <summary>Quita el atributo de solo lectura si lo tuviera (no lanza si ya es escribible).</summary>
        private static void EnsureWritable(string path)
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReadOnly) != 0)
                File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        }

        /// <summary>
        /// Copia + borrado para cambio entre volúmenes (File.Move no cruza
        /// discos). Si el borrado del origen falla, revierte la copia para no
        /// dejar el archivo duplicado.
        /// </summary>
        private static void CopyThenDelete(string source, string dest)
        {
            File.Copy(source, dest, overwrite: false);
            try
            {
                File.Delete(source);
            }
            catch
            {
                try { File.Delete(dest); } catch { /* revolución mejor-esfuerzo */ }
                throw;
            }
        }

        /// <summary>
        /// Renombra aplicando el cambio aunque SOLO sea de mayúsculas/minúsculas.
        /// En FAT-like (FAT16/FAT32/exFAT) <c>File.Move</c> no cambia el case y
        /// aun así devuelve éxito (bug del driver Windows); el workaround es
        /// rename en dos pasos vía temporal en la misma carpeta.
        /// </summary>
        private static void MoveRespectingCase(string filePath, string newPath)
        {
            bool caseOnly = string.Equals(filePath, newPath, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(filePath, newPath, StringComparison.Ordinal);

            if (!caseOnly)
            {
                File.Move(filePath, newPath);
                return;
            }

            var dir = Path.GetDirectoryName(filePath)!;
            var tempPath = Path.Combine(dir, $".onedj-rename-{Guid.NewGuid():N}.tmp");

            File.Move(filePath, tempPath);
            try
            {
                File.Move(tempPath, newPath);
            }
            catch
            {
                // Rollback mejor-esfuerzo: si el segundo paso falla, se
                // devuelve el archivo a su nombre original (si se puede).
                try
                {
                    if (File.Exists(tempPath) && !File.Exists(filePath))
                        File.Move(tempPath, filePath);
                }
                catch { /* el temporal queda para la próxima limpieza */ }
                throw;
            }
        }
    }
}
