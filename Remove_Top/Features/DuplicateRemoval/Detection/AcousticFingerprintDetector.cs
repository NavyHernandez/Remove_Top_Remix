using Remove_Top.Features.Downloader;
using Remove_Top.Helpers;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Remove_Top.Features.DuplicateRemoval.Detection
{
    /// <summary>
    /// Detector de duplicados por HUELLA ACÚSTICA (Chromaprint vía fpcalc).
    ///
    /// Cubre el hueco que dejan los demás detectores: la MISMA GRABACIÓN con
    /// nombres distintos (el nombre no coincide) y con codificaciones/tamaños
    /// distintos (el hash SHA-256 no coincide porque los bytes difieren). Ej.:
    /// "taki taki snk 128.mp3" y "DJ Snake - Taki Taki (320).mp3".
    ///
    /// Flujo:
    ///   1) Filtra solo audio (mismas extensiones que DurationVerifier).
    ///   2) Aprovisiona fpcalc on-demand (ToolManager.EnsureFpcalcAsync); si
    ///      no está disponible (sin conexión la 1.ª vez) se omite la fase y el
    ///      escaneo continúa con nombre/hash/palabra clave.
    ///   3) Genera la huella cruda de cada archivo con `fpcalc -json -raw
    ///      -length 60` (proceso propio, paralelo limitado, timeout por
    ///      archivo, kill del árbol en cancelación).
    ///   4) Compara todos los pares por tasa de bits distintos (bit error rate)
    ///      y agrupa en clusters transitivos (union-find) los que superan
    ///      AppLimits.DuplicatesAcousticSimilarity.
    ///
    /// Las huellas son SOLO memoria de escaneo (decisión de diseño: sin caché
    /// persistente en disco); el % de similitud de cada copia contra la
    /// conservada queda en DuplicateItem.AcousticSimilarity para la UI.
    ///
    /// No implementa IDuplicateDetector porque su firma es síncrona sin
    /// progreso: esta fase es de segundos/minutos y debe reportar avance y
    /// aceptar cancelación como el resto del pipeline de DuplicateScanner.
    /// </summary>
    internal sealed class AcousticFingerprintDetector
    {
        /// <summary>Similitud mínima de huella para agrupar (0..1), desde AppLimits.</summary>
        public const double MinSimilarity = AppLimits.DuplicatesAcousticSimilarity;

        /// <summary>Segundos de audio analizados por archivo (flag -length de fpcalc), desde AppLimits.</summary>
        public const int FingerprintSeconds = AppLimits.DuplicatesAcousticFingerprintSeconds;

        /// <summary>
        /// Procesos fpcalc simultáneos: cada uno decodifica audio (CPU + RAM).
        /// Limitado a 4 para no saturar la máquina en bibliotecas grandes.
        /// </summary>
        private const int MaxParallelProcesses = 4;

        /// <summary>Timeout por archivo: un archivo ilegible/atascado no frena la fase.</summary>
        private const int FingerprintTimeoutMs = 30_000;

        /// <summary>Paso de notificación de progreso (archivos) para no saturar la UI.</summary>
        private const int ProgressStep = 25;

        /// <summary>Textos de fase (mostrados en ScanStatusText de la página).</summary>
        private const string PhaseTool = "Preparando Chromaprint (fpcalc)...";
        private const string PhaseGenerate = "Generando huellas de audio...";
        private const string PhaseCompare = "Comparando huellas de audio...";
        private const string PhaseNoTool = "Huellas no disponibles (sin conexión la primera vez): se omite esta comprobación.";

        /// <summary>
        /// Ejecuta la fase acústica sobre los registros ya filtrados por el
        /// scanner (audio NO reclamado por nombre/hash) y devuelve los grupos
        /// de la misma grabación. Nunca lanza por fallos de fpcalc/archivos:
        /// solo propaga la cancelación del escaneo.
        /// </summary>
        public async Task<IReadOnlyList<DuplicateGroup>> DetectAsync(
            IReadOnlyList<FileRecord> records,
            IProgress<ScanProgress>? progress,
            CancellationToken cancellationToken = default)
        {
            // 1) Solo audio soportado; hacen falta ≥ 2 archivos para comparar.
            var candidates = records
                .Where(r => DurationVerifier.IsAudioPath(r.FilePath))
                .ToArray();
            if (candidates.Length < 2) return [];

            // 2) fpcalc on-demand. Sin herramienta → fase omitida sin tumbar
            //    el escaneo (los archivos siguen el camino nombre/hash/keyword).
            progress?.Report(new ScanProgress { Phase = PhaseTool });
            var toolProgress = new ScanProgressAdapter(progress, PhaseTool);
            bool ready = await new ToolManager().EnsureFpcalcAsync(toolProgress, cancellationToken);
            string? fpcalcPath = ready ? ToolManager.FpcalcExe : null;
            if (fpcalcPath == null)
            {
                progress?.Report(new ScanProgress { Phase = PhaseNoTool });
                return [];
            }

            // 3) Huellas en memoria (viven solo durante este escaneo).
            var fingerprints = await ComputeFingerprintsAsync(
                fpcalcPath, candidates, progress, cancellationToken);

            // 4) Comparación por pares → clusters → grupos marcados como AcousticMatch.
            return BuildGroups(candidates, fingerprints, progress, cancellationToken);
        }

        // ================================================================
        // GENERACIÓN DE HUELLAS (fpcalc)
        // ================================================================

        /// <summary>
        /// Genera las huellas de todos los candidatos en paralelo (mismo
        /// patrón que el hash del scanner: Task.Run + Parallel.For + progreso
        /// intercalado). Los archivos fallidos se omiten sin abortar la fase.
        /// </summary>
        private static async Task<Dictionary<string, uint[]>> ComputeFingerprintsAsync(
            string fpcalcPath,
            FileRecord[] candidates,
            IProgress<ScanProgress>? progress,
            CancellationToken cancellationToken)
        {
            var fingerprints = new Dictionary<string, uint[]>(StringComparer.OrdinalIgnoreCase);
            int total = candidates.Length;
            if (total == 0) return fingerprints;

            progress?.Report(new ScanProgress { Phase = PhaseGenerate, Current = 0, Total = total });
            int processed = 0;

            await Task.Run(() =>
            {
                Parallel.For(0, total, new ParallelOptions
                {
                    MaxDegreeOfParallelism = Math.Min(MaxParallelProcesses, Math.Max(1, Environment.ProcessorCount)),
                    CancellationToken = cancellationToken
                }, i =>
                {
                    var record = candidates[i];
                    uint[]? values = ComputeOne(fpcalcPath, record.FilePath, cancellationToken);
                    if (values != null)
                    {
                        // Diccionario compartido entre hilos: escrituras bajo lock
                        // (lecturas solo después de la fase, sin contención).
                        lock (fingerprints) fingerprints[record.FilePath] = values;
                    }

                    int n = Interlocked.Increment(ref processed);
                    if (n == 1 || n == total || n % ProgressStep == 0)
                    {
                        progress?.Report(new ScanProgress
                        {
                            Phase = PhaseGenerate,
                            Current = n,
                            Total = total
                        });
                    }
                });
            }, cancellationToken);

            return fingerprints;
        }

        /// <summary>
        /// Ejecuta `fpcalc -json -raw -length N &lt;archivo&gt;` y parsea la huella
        /// cruda (array de sub-huellas de 32 bits). Devuelve null si el archivo
        /// no se pudo analizar (formato ilegible, timeout, error puntual): esos
        /// archivos quedan fuera de la comparación acústica y el scanner los
        /// sigue tratando con nombre/hash/palabra clave.
        /// </summary>
        private static uint[]? ComputeOne(string fpcalcPath, string filePath, CancellationToken cancellationToken)
        {
            Process? process = null;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                process = new Process
                {
                    StartInfo =
                    {
                        FileName = fpcalcPath,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        // Solo se redirige stdout: stderr sin redirigir va al
                        // handle heredado (la app no tiene consola) y así un
                        // mensaje de error largo nunca llena el buffer del pipe
                        // y bloquea WaitForExit (los fallos salen por exit code).
                        RedirectStandardOutput = true
                    }
                };

                // ArgumentList en vez de una cadena concatenada: rutas con
                // espacios, acentos o "&" no necesitan comillas ni escaping.
                process.StartInfo.ArgumentList.Add("-json");
                process.StartInfo.ArgumentList.Add("-raw");
                process.StartInfo.ArgumentList.Add("-length");
                process.StartInfo.ArgumentList.Add(FingerprintSeconds.ToString(CultureInfo.InvariantCulture));
                process.StartInfo.ArgumentList.Add(filePath);

                if (!process.Start()) return null;

                // Cancelación global: mata el árbol del proceso al instante
                // (mismo criterio que YtDlpService con su árbol de procesos).
                using var killOnCancel = cancellationToken.Register(() => TryKill(process));

                // stdout se lee de forma ASÍNCRONA antes de esperar la salida:
                // con WaitForExit puro, un buffer lleno bloquearía para siempre.
                var stdoutTask = process.StandardOutput.ReadToEndAsync();
                if (!process.WaitForExit(FingerprintTimeoutMs))
                {
                    TryKill(process);
                    return null;
                }

                cancellationToken.ThrowIfCancellationRequested();
                return ParseFingerprint(stdoutTask.GetAwaiter().GetResult());
            }
            catch (OperationCanceledException)
            {
                throw; // cancelación del escaneo: propaga al scanner/página
            }
            catch
            {
                return null; // archivo problemático: se omite sin tumbar la fase
            }
            finally
            {
                process?.Dispose();
            }
        }

        /// <summary>Mata el árbol de procesos de fpcalc (mejor esfuerzo).</summary>
        private static void TryKill(Process? process)
        {
            try
            {
                if (process != null && !process.HasExited) process.Kill(entireProcessTree: true);
            }
            catch
            {
                // Ya terminado o sin permisos: no hay nada que liberar.
            }
        }

        /// <summary>
        /// Parsea el JSON de fpcalc y extrae el array "fingerprint" de
        /// sub-huellas de 32 bits (modo -raw). Devuelve null si no trae una
        /// huella utilizable.
        /// </summary>
        private static uint[]? ParseFingerprint(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;

            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("fingerprint", out var fp) ||
                fp.ValueKind != JsonValueKind.Array)
                return null;

            var values = new uint[fp.GetArrayLength()];
            int index = 0;
            foreach (var element in fp.EnumerateArray())
            {
                // Algunas builds imprimen sub-huellas como enteros con signo
                // (> 2^31): se reinterpreta sin signo para no perder bits.
                values[index++] = unchecked((uint)element.GetInt64());
            }

            return values.Length > 0 ? values : null;
        }

        // ================================================================
        // COMPARACIÓN Y AGRUPACIÓN
        // ================================================================

        /// <summary>
        /// Compara todos los pares de huellas por tasa de bits distintos y
        /// agrupa en clusters transitivos (union-find) los que alcanzan
        /// <see cref="MinSimilarity"/>. Devuelve los grupos listos para la UI,
        /// con la similitud de cada copia frente a la conservada rellena.
        /// </summary>
        private static List<DuplicateGroup> BuildGroups(
            IReadOnlyList<FileRecord> candidates,
            IReadOnlyDictionary<string, uint[]> fingerprints,
            IProgress<ScanProgress>? progress,
            CancellationToken cancellationToken)
        {
            progress?.Report(new ScanProgress { Phase = PhaseCompare });

            // Solo se comparan los archivos con huella (los fallidos quedan fuera
            // y siguen el camino de keyword en el scanner).
            var comparable = candidates
                .Where(r => fingerprints.ContainsKey(r.FilePath))
                .ToArray();
            int n = comparable.Length;
            if (n < 2) return [];

            var parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;

            int Find(int x)
            {
                while (parent[x] != x)
                {
                    parent[x] = parent[parent[x]];
                    x = parent[x];
                }
                return x;
            }

            var values = new uint[n][];
            for (int i = 0; i < n; i++)
                values[i] = fingerprints[comparable[i].FilePath];

            // O(n²) de pares: con el tope de MaxFilesToScan son como máximo
            // ~500k comparaciones de ~1.800 enteros (≤ 1-2 s), de order mucho
            // menor que la generación de las propias huellas.
            for (int i = 0; i < n; i++)
            {
                if ((i & 63) == 0) cancellationToken.ThrowIfCancellationRequested();
                for (int j = i + 1; j < n; j++)
                {
                    if (Similarity(values[i], values[j]) < MinSimilarity) continue;
                    int ri = Find(i), rj = Find(j);
                    if (ri != rj) parent[ri] = rj;
                }
            }

            // Extrae los clusters con ≥ 2 miembros (misma grabación).
            var clusters = new Dictionary<int, List<FileRecord>>();
            for (int i = 0; i < n; i++)
            {
                int root = Find(i);
                if (!clusters.TryGetValue(root, out var list))
                    clusters[root] = list = [];
                list.Add(comparable[i]);
            }

            var groups = new List<DuplicateGroup>();
            foreach (var cluster in clusters.Values)
            {
                if (cluster.Count < 2) continue;
                cancellationToken.ThrowIfCancellationRequested();

                var group = GroupBuilder.Build(cluster, DuplicateMatchKind.AcousticMatch, keepLargest: false);
                groups.Add(group);

                // Similitud de cada copia contra la conservada: es lo que
                // muestra la UI en "huella de audio · 97% similar".
                if (fingerprints.TryGetValue(group.KeeperPath, out var keeperFingerprint))
                {
                    foreach (var item in group.Duplicates)
                    {
                        if (fingerprints.TryGetValue(item.FilePath, out var duplicateFingerprint))
                            item.AcousticSimilarity = Similarity(duplicateFingerprint, keeperFingerprint);
                    }
                }
            }

            return groups;
        }

        /// <summary>
        /// Similitud entre dos huellas crudas (0 = distintas, 1 = idénticas):
        /// 1 menos la tasa de bits distintos (bit error rate). Las sub-huellas
        /// se comparan alineadas desde el inicio (ambos archivos arrancan en
        /// t=0); si duran distinto se recorta al más corto. Comparación
        /// posicional: un silencio inicial extra desplaza la huella y produce
        /// un falso NEGATIVO (seguro: nunca agrupa de más).
        /// </summary>
        private static double Similarity(uint[] a, uint[] b)
        {
            int length = Math.Min(a.Length, b.Length);
            if (length == 0) return 0;

            long differing = 0;
            for (int i = 0; i < length; i++)
                differing += BitOperations.PopCount(a[i] ^ b[i]);

            return 1.0 - differing / (32.0 * length);
        }

        // ================================================================
        // ADAPTADOR DE PROGRESO
        // ================================================================

        /// <summary>
        /// Reenvía el progreso de ToolManager (Status + %) al ScanProgress de
        /// la página de forma SINCRONA: sin el salto de contexto de
        /// Progress&lt;T&gt;, la fase de descarga nunca se "cuela" después de las
        /// fases siguientes del escaneo. Se muestra indeterminada (el zip son
        /// ~1,8 MB): solo importa el texto de la fase.
        /// </summary>
        private sealed class ScanProgressAdapter : IProgress<ToolProgress>
        {
            private readonly IProgress<ScanProgress>? _target;
            private readonly string _fallbackPhase;

            public ScanProgressAdapter(IProgress<ScanProgress>? target, string fallbackPhase)
            {
                _target = target;
                _fallbackPhase = fallbackPhase;
            }

            public void Report(ToolProgress value)
            {
                string phase = string.IsNullOrWhiteSpace(value.Status) ? _fallbackPhase : value.Status;
                _target?.Report(new ScanProgress { Phase = phase });
            }
        }
    }
}
