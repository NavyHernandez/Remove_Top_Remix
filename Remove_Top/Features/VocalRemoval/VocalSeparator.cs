using FluentIcons.Common;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Remove_Top.Helpers;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Remove_Top.Features.VocalRemoval
{
    /// <summary>Definición de un stem del modelo single-file HT-Demucs.</summary>
    public sealed record StemDefinition(string Key, int RowIndex, string FileSuffix, string DisplayName);

    /// <summary>Resultado de la extracción de stems de un archivo de audio.</summary>
    public class StemResult
    {
        public string FileName { get; set; } = "";
        public bool Success { get; set; }
        public string Message { get; set; } = "";
        public string OutputPath { get; set; } = "";
        public Icon StatusIcon => Success ? Icon.CheckmarkCircle : Icon.DismissCircle;
    }

    /// <summary>
    /// Datos de progreso por archivo para la UI.
    /// Percentage es global (archivos completados) y FileProgress del archivo actual.
    /// </summary>
    public class StemProgress
    {
        public int CurrentIndex { get; set; }
        public int TotalCount { get; set; }
        public string CurrentFile { get; set; } = "";
        public StemResult? Result { get; set; }
        public double Percentage =>
            TotalCount > 0 ? (double)CurrentIndex / TotalCount * 100.0 : 0;
        public double FileProgress { get; set; }
    }

    /// <summary>
    /// Separador de stems con IA (modelo single-file HT-Demucs en ONNX:
    /// 4 stems — drums, bass, other→melodía, vocals — en UNA sola pasada
    /// y una sola sesión en memoria). El tensor de salida es [1,4,2,N]
    /// (drums→fila 0, bass→1, other→2, vocals→3); solo se exportan las
    /// filas seleccionadas. Chunking de 7.8 s con overlap 25 % y
    /// overlap-add con ventana de transición. Primero intenta DirectML
    /// (GPU); si falla, CPU multi-hilo con 2 cores libres para que el
    /// equipo siga siendo usable. Las sesiones se pueden liberar con
    /// <see cref="UnloadModel"/>.
    /// </summary>
    public class VocalSeparator
    {
        private const int TargetSampleRate = 44100;
        private const double SegmentDuration = 7.8;
        private const int NSamples = (int)(SegmentDuration * TargetSampleRate);
        private const double OverlapFraction = 0.25;
        private const int Overlap = (int)(NSamples * OverlapFraction);
        private const int Stride = NSamples - Overlap;

        /// <summary>
        /// Máximo de canciones estéreo por lote. Valor centralizado en
        /// <see cref="AppLimits.VocalRemovalMaxFilesPerBatch"/>.
        /// </summary>
        private const int MaxFiles = AppLimits.VocalRemovalMaxFilesPerBatch;

        /// <summary>
        /// Filas del tensor de salida [1, 4, 2, NSamples] del single-file:
        /// drums→0, bass→1, other→2, vocals→3. FileSuffix en inglés para
        /// los nombres de salida.
        /// </summary>
        public static readonly IReadOnlyList<StemDefinition> AllStems =
        [
            new("drums", 0, "_drums", "Bater\u00eda"),
            new("bass", 1, "_bass", "Bajo"),
            new("other", 2, "_melody", "Melod\u00eda"),
            new("vocals", 3, "_vocals", "Voz"),
        ];

        private static readonly string[] AudioExtensions =
            [".mp3", ".wav", ".flac", ".m4a", ".aac", ".ogg", ".wma"];

        private readonly float[] _transitionWindow;
        private InferenceSession? _session;
        private readonly object _lock = new();

        /// <summary>Devuelve true si la sesión ONNX del modelo está cargada.</summary>
        public bool IsModelLoaded
        {
            get { lock (_lock) return _session != null; }
        }

        /// <summary>Crea el separador y precalcula la ventana de transición para overlap-add.</summary>
        public VocalSeparator()
        {
            _transitionWindow = BuildTransitionWindow();
        }

        /// <summary>
        /// Carga (si falta) la sesión ONNX del modelo single-file.
        /// Intenta DirectML primero (GPU, mucho más rápido); si la creación o
        /// el warm-up fallan, recrea en CPU multi-hilo (con 2 cores libres).
        /// Devuelve false si el modelo no se pudo cargar. Reporta estado vía IProgress.
        /// </summary>
        public async Task<bool> EnsureModelLoadedAsync(
            IProgress<string>? status = null,
            CancellationToken ct = default)
        {
            lock (_lock)
            {
                if (_session != null) return true;
            }

            status?.Report("Cargando modelo de IA...");

            var modelPath = ModelDownloader.GetModelPath();
            var session = await Task.Run(() => CreateSession(modelPath, ct), ct);
            if (session == null) return false;

            lock (_lock)
            {
                _session = session;
            }
            return true;
        }

        /// <summary>
        /// Libera la sesión ONNX (pesos y arena de memoria de GPU/CPU).
        /// Se llama al salir de la página para no dejar cientos de MB
        /// residentes mientras el usuario usa otras funciones.
        /// </summary>
        public void UnloadModel()
        {
            lock (_lock)
            {
                _session?.Dispose();
                _session = null;
            }
        }

        /// <summary>
        /// Crea una sesión ONNX validada: intenta DirectML (con warm-up para
        /// fallar temprano si el driver no soporta el modelo); si falla, usa
        /// CPU dejando 2 núcleos libres (el equipo sigue usable).
        /// </summary>
        private InferenceSession? CreateSession(string modelPath, CancellationToken ct)
        {
            // 1. Intento DirectML (GPU).
            try
            {
                var opts = new SessionOptions();
                opts.GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL;
                opts.AppendExecutionProvider_DML(0);
                var session = new InferenceSession(modelPath, opts);
                try
                {
                    WarmUp(session, ct);
                    Debug.WriteLine(
                        $"VocalSeparator: sesión creada con DirectML ({Path.GetFileName(modelPath)})");
                    return session;
                }
                catch (Exception warmEx)
                {
                    session.Dispose();
                    Debug.WriteLine(
                        $"VocalSeparator: warm-up DirectML falló ({Path.GetFileName(modelPath)}): {warmEx.Message} → CPU");
                }
            }
            catch (Exception dmlEx)
            {
                Debug.WriteLine(
                    $"VocalSeparator: DirectML no disponible ({Path.GetFileName(modelPath)}): {dmlEx.Message} → CPU");
            }

            // 2. Fallback CPU: 2 cores menos que el total para no congelar
            //    el sistema (mínimo 1 hilo).
            try
            {
                var opts = new SessionOptions();
                opts.InterOpNumThreads = 1;
                opts.IntraOpNumThreads = Math.Max(1, Environment.ProcessorCount - 2);
                var session = new InferenceSession(modelPath, opts);
                Debug.WriteLine(
                    $"VocalSeparator: sesión creada con CPU ({opts.IntraOpNumThreads} hilos, {Path.GetFileName(modelPath)})");
                return session;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(
                    $"VocalSeparator.CreateSession error ({Path.GetFileName(modelPath)}): {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Warm-up: ejecuta un chunk de silencio para validar la sesión y
        /// disparar la compilación de kernels DML antes del primer chunk real.
        /// </summary>
        private static void WarmUp(InferenceSession session, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var inputName = session.InputNames.First();
            var zeros = new DenseTensor<float>(new[] { 1, 2, NSamples });
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor(inputName, zeros)
            };
            using var results = session.Run(inputs);
        }

        /// <summary>
        /// Construye una ventana de transición (fade-in/fade-out) usada en el
        /// overlap-add para suavizar la unión entre segmentos.
        /// </summary>
        private static float[] BuildTransitionWindow()
        {
            var w = new float[NSamples];
            Array.Fill(w, 1f);
            for (int i = 0; i < Overlap; i++)
            {
                float fade = (float)i / Overlap;
                w[i] = fade;
                w[NSamples - 1 - i] = fade;
            }
            return w;
        }

        /// <summary>Verifica si la extensión del archivo corresponde a un formato de audio soportado.</summary>
        public static bool IsAudioFile(string path)
        {
            var ext = Path.GetExtension(path)?.ToLowerInvariant();
            return ext != null && AudioExtensions.Contains(ext);
        }

        /// <summary>
        /// Lista los archivos de audio de la carpeta (sin recursión), limitado a
        /// un máximo de 1 archivo estéreo por lote. Devuelve un array vacío si
        /// la carpeta no existe o hay error de permisos.
        /// </summary>
        public static string[] GetAudioFiles(string folderPath)
        {
            if (!Directory.Exists(folderPath)) return [];
            try
            {
                return Directory.EnumerateFiles(
                    folderPath, "*.*", SearchOption.TopDirectoryOnly)
                    .Where(IsAudioFile)
                    .Take(MaxFiles)
                    .ToArray();
            }
            catch { return []; }
        }

        /// <summary>
        /// Obtiene la duración en segundos de un archivo de audio (para la
        /// advertencia de canciones largas en la UI). Devuelve -1 si falla.
        /// </summary>
        public static double GetDurationSeconds(string path)
        {
            try
            {
                using var reader = new MediaFoundationReader(path);
                return reader.TotalTime.TotalSeconds;
            }
            catch { return -1; }
        }

        /// <summary>
        /// Procesa una lista de archivos de audio extrayendo los stems
        /// SELECCIONADOS de cada uno (una sola inferencia por chunk del
        /// modelo single-file). La sesión debe estar cargada
        /// (EnsureModelLoadedAsync). Reporta progreso por archivo mediante
        /// IProgress y soporta cancelación. Los errores por archivo no detienen
        /// el lote: se reportan como StemResult fallido.
        /// </summary>
        public async Task ProcessFilesAsync(
            string[] files,
            IReadOnlyList<string> stemKeys,
            IProgress<StemProgress> progress,
            CancellationToken cancellationToken = default)
        {
            if (stemKeys.Count == 0)
                throw new ArgumentException("Debe seleccionar al menos un stem.", nameof(stemKeys));

            lock (_lock)
            {
                if (_session == null)
                    throw new InvalidOperationException("El modelo de IA no está cargado.");
            }

            // Prioridad por debajo del normal: la laptop sigue usable
            // (explorador, navegador) mientras corre la inferencia.
            var prevPriority = Process.GetCurrentProcess().PriorityClass;
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
            try
            {
                int total = Math.Min(files.Length, MaxFiles);
                for (int i = 0; i < total; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var file = files[i];
                    try
                    {
                        var result = await Task.Run(() =>
                            ProcessFile(file, stemKeys, progress, i, total, cancellationToken),
                            cancellationToken);

                        progress.Report(new StemProgress
                        {
                            CurrentIndex = i + 1,
                            TotalCount = total,
                            CurrentFile = Path.GetFileName(file),
                            Result = result,
                            FileProgress = 100
                        });
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        progress.Report(new StemProgress
                        {
                            CurrentIndex = i + 1,
                            TotalCount = total,
                            CurrentFile = Path.GetFileName(file),
                            Result = new StemResult
                            {
                                FileName = Path.GetFileName(file),
                                Success = false,
                                Message = $"ERROR: {ex.Message}"
                            },
                            FileProgress = 100
                        });
                    }
                }
            }
            finally
            {
                try { Process.GetCurrentProcess().PriorityClass = prevPriority; }
                catch { /* el proceso puede haber salido */ }
            }
        }

        /// <summary>
        /// Extrae los stems seleccionados de un único archivo estéreo:
        ///   1. Lee y opcionalmente resamplea la señal a 44.1 kHz
        ///      deinterleaveando directo a los buffers por canal (sin copia
        ///      intercalada intermedia).
        ///   2. Libera el reader y, tras el OLA, libera la mezcla: el pico
        ///      de memoria es solo la ventana de trabajo + los stems.
        ///   3. Por cada chunk ejecuta UNA sola inferencia del single-file y
        ///      acumula las filas seleccionadas con la ventana de transición.
        ///   4. Normaliza por el peso acumulado y aplica una ganancia
        ///      compartida (pico máximo entre los stems exportados).
        ///   5. Guarda cada stem como WAV float estéreo en "OneDj_Stems" y
        ///      libera su buffer al escribirlo.
        /// </summary>
        private StemResult ProcessFile(
            string inputPath,
            IReadOnlyList<string> stemKeys,
            IProgress<StemProgress> progress,
            int fileIndex,
            int fileTotal,
            CancellationToken ct)
        {
            var outputDir = Path.Combine(
                Path.GetDirectoryName(inputPath)!,
                "OneDj_Stems");
            Directory.CreateDirectory(outputDir);

            ct.ThrowIfCancellationRequested();

            InferenceSession session;
            lock (_lock)
            {
                session = _session
                    ?? throw new InvalidOperationException("El modelo de IA no está cargado.");
            }

            // 1. Leer y deinterleave directo a mix[canal].
            float[] left;
            float[] right;
            int totalSamples;

            using (var reader = new MediaFoundationReader(inputPath))
            {
                if (reader.WaveFormat.Channels < 2)
                {
                    return new StemResult
                    {
                        FileName = Path.GetFileName(inputPath),
                        Success = false,
                        Message = "El archivo debe ser est\u00e9reo"
                    };
                }

                var sampleProvider = reader.ToSampleProvider();
                if (reader.WaveFormat.SampleRate != TargetSampleRate)
                {
                    sampleProvider = new WdlResamplingSampleProvider(
                        sampleProvider, TargetSampleRate);
                }

                // Capacidad estimada desde la duración (con 1 s de margen
                // por el resampler); se recorta al número real de frames.
                double seconds = reader.TotalTime.TotalSeconds;
                int capacity = Math.Max(
                    TargetSampleRate,
                    (int)(seconds * TargetSampleRate) + TargetSampleRate);

                left = new float[capacity];
                right = new float[capacity];
                int frames = 0;

                var readBuf = ArrayPool<float>.Shared.Rent(TargetSampleRate * 2);
                try
                {
                    int samplesRead;
                    while ((samplesRead = sampleProvider.Read(readBuf, 0, readBuf.Length)) > 0)
                    {
                        ct.ThrowIfCancellationRequested();

                        int framesRead = samplesRead / 2;
                        if (frames + framesRead > capacity)
                        {
                            // Por si la duración estimada se quedó corta.
                            int newCap = Math.Max(capacity * 2, frames + framesRead);
                            Array.Resize(ref left, newCap);
                            Array.Resize(ref right, newCap);
                            capacity = newCap;
                        }

                        for (int j = 0; j < framesRead; j++)
                        {
                            left[frames + j] = readBuf[j * 2];
                            right[frames + j] = readBuf[j * 2 + 1];
                        }
                        frames += framesRead;
                    }
                }
                finally
                {
                    ArrayPool<float>.Shared.Return(readBuf);
                }

                totalSamples = frames;
            } // reader liberado aquí (no bloquea el archivo durante la inferencia)

            if (totalSamples == 0)
            {
                return new StemResult
                {
                    FileName = Path.GetFileName(inputPath),
                    Success = false,
                    Message = "Archivo vac\u00edo o ilegible"
                };
            }

            if (totalSamples < left.Length)
            {
                Array.Resize(ref left, totalSamples);
                Array.Resize(ref right, totalSamples);
            }

            // Stems seleccionados (solo las filas que se exportan).
            var defs = AllStems.Where(s => stemKeys.Contains(s.Key)).ToArray();
            int nStems = defs.Length;
            var rows = new int[nStems];
            var suffixes = new string[nStems];
            for (int s = 0; s < nStems; s++)
            {
                rows[s] = defs[s].RowIndex;
                suffixes[s] = defs[s].FileSuffix;
            }

            // 3. Chunking con overlap-add (una inferencia por chunk).
            int nChunks = Math.Max(1,
                (totalSamples + Stride - 1) / Stride);

            var outL = new float[nStems][];
            var outR = new float[nStems][];
            for (int s = 0; s < nStems; s++)
            {
                outL[s] = new float[totalSamples];
                outR[s] = new float[totalSamples];
            }
            var weight = new float[totalSamples];

            ct.ThrowIfCancellationRequested();

            long totalSteps = nChunks; // 1 inferencia por chunk (single-file)
            long doneSteps = 0;
            var lastReportAt = DateTime.UtcNow;

            for (int chunk = 0; chunk < nChunks; chunk++)
            {
                ct.ThrowIfCancellationRequested();

                int start = chunk * Stride;
                int end = Math.Min(start + NSamples, totalSamples);
                int chunkLen = end - start;

                var inputValue = new DenseTensor<float>(
                    new[] { 1, 2, NSamples });
                var inputSpan = inputValue.Buffer.Span;

                var leftSpan = left.AsSpan(start, chunkLen);
                var rightSpan = right.AsSpan(start, chunkLen);
                leftSpan.CopyTo(inputSpan.Slice(0, NSamples));
                rightSpan.CopyTo(inputSpan.Slice(NSamples, NSamples));

                // Acumular el peso (OLA) una sola vez por chunk.
                for (int j = 0; j < chunkLen; j++)
                {
                    weight[start + j] += _transitionWindow[j];
                }

                var inputName = session.InputNames.First();
                var inputs = new List<NamedOnnxValue>
                {
                    NamedOnnxValue.CreateFromTensor(inputName, inputValue)
                };
                using var results = session.Run(inputs);
                var stems = results.First().AsTensor<float>();
                // stems shape: [1, 4, 2, NSamples]; una sola pasada da los 4.

                for (int s = 0; s < nStems; s++)
                {
                    int row = rows[s];
                    var outLs = outL[s];
                    var outRs = outR[s];

                    for (int j = 0; j < chunkLen; j++)
                    {
                        float w = _transitionWindow[j];
                        int pos = start + j;
                        outLs[pos] += stems[0, row, 0, j] * w;
                        outRs[pos] += stems[0, row, 1, j] * w;
                    }
                }

                doneSteps++;

                // Throttle: como máximo ~10 reportes/s (no inundar el UI thread).
                var now = DateTime.UtcNow;
                if ((now - lastReportAt).TotalMilliseconds >= 100 || doneSteps == totalSteps)
                {
                    lastReportAt = now;
                    progress.Report(new StemProgress
                    {
                        CurrentIndex = fileIndex + 1,
                        TotalCount = fileTotal,
                        CurrentFile = Path.GetFileName(inputPath),
                        FileProgress = totalSteps > 0
                            ? (double)doneSteps / totalSteps * 100.0
                            : 0
                    });
                }
            }

            // La mezcla ya no se necesita: libera ~2×4 bytes×frames antes del pico.
            left = null!;
            right = null!;

            // 4. Normalizar por overlap (peso compartido).
            for (int j = 0; j < totalSamples; j++)
            {
                if (weight[j] > 1e-8f)
                {
                    float inv = 1f / weight[j];
                    for (int s = 0; s < nStems; s++)
                    {
                        outL[s][j] *= inv;
                        outR[s][j] *= inv;
                    }
                }
            }

            // Ganancia compartida: pico máximo entre los stems exportados
            // (así la suma reproduce la mezcla sin clipping).
            float peak = 0;
            for (int s = 0; s < nStems; s++)
            {
                for (int j = 0; j < totalSamples; j++)
                {
                    float a = Math.Abs(outL[s][j]);
                    if (a > peak) peak = a;
                    a = Math.Abs(outR[s][j]);
                    if (a > peak) peak = a;
                }
            }
            float scale = peak > 0.99f ? 0.99f / peak : 1f;

            // 5. Guardar WAV estéreo por stem y liberar cada buffer al escribirlo.
            var baseName = Path.GetFileNameWithoutExtension(inputPath);
            var outputFormat = WaveFormat.CreateIeeeFloatWaveFormat(
                TargetSampleRate, 2);
            var interleaved = new float[totalSamples * 2];

            for (int s = 0; s < nStems; s++)
            {
                ct.ThrowIfCancellationRequested();

                var stemName = baseName + suffixes[s] + ".wav";
                var outputPath = Path.Combine(outputDir, stemName);

                var outLs = outL[s];
                var outRs = outR[s];
                for (int j = 0; j < totalSamples; j++)
                {
                    interleaved[j * 2] = outLs[j] * scale;
                    interleaved[j * 2 + 1] = outRs[j] * scale;
                }

                using (var writer = new WaveFileWriter(outputPath, outputFormat))
                {
                    writer.WriteSamples(interleaved, 0, totalSamples * 2);
                }

                outL[s] = Array.Empty<float>();
                outR[s] = Array.Empty<float>();
            }

            return new StemResult
            {
                FileName = Path.GetFileName(inputPath),
                Success = true,
                Message = nStems == 1
                    ? $"Stem extra\u00eddo \u2192 OneDj_Stems"
                    : $"{nStems} stems \u2192 OneDj_Stems",
                OutputPath = outputDir
            };
        }
    }
}
