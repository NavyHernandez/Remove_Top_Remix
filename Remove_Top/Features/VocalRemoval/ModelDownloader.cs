using Remove_Top.Helpers;
using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Remove_Top.Features.VocalRemoval
{
    /// <summary>Datos de progreso de la descarga del modelo para la UI.</summary>
    public class ModelProgress
    {
        public string Status { get; set; } = "";
        public double Percentage { get; set; }
        public long BytesDownloaded { get; set; }
        public long TotalBytes { get; set; }
        public int FileIndex { get; set; } = 1;
        public int FileTotal { get; set; } = 1;
    }

    /// <summary>
    /// Descarga el modelo ONNX single-file HT-Demucs (4 stems en una sola
    /// pasada: drums, bass, other, vocals) desde HuggingFace a
    /// %LOCALAPPDATA%\Remove_Top\models. Usa la variante fp16weights
    /// (~166 MB, misma velocidad y RAM de runtime que fp32). También
    /// elimina los modelos de versiones anteriores (bag FT ~1.26 GB y la
    /// pareja vocals/accompaniment) si existen (migración). Reporta
    /// progreso mediante IProgress y soporta cancelación.
    /// </summary>
    public class ModelDownloader
    {
        /// <summary>Tamaño mínimo válido del modelo single-file (fp16 ≈ 166 MB).</summary>
        private const long MinValidSize = 50_000_000;

        private static readonly string ModelsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppLimits.AppDataFolderName, "models");

        /// <summary>
        /// Modelo single-file htdemucs (fp16weights): 4 stems en un solo
        /// archivo ONNX, ~30 % más rápido que el bag FT para 4 stems y una
        /// sola sesión en memoria. Misma interfaz: input "mix" [1,2,N],
        /// output [1,4,2,N] (drums→0, bass→1, other→2, vocals→3).
        /// </summary>
        private const string ModelFile = "htdemucs_fp16weights.onnx";

        private const string ModelUrl =
            "https://huggingface.co/StemSplitio/htdemucs-onnx/resolve/main/" + ModelFile;

        /// <summary>
        /// Modelos del bag FT anterior (4 especialistas, ~1.26 GB) y de la
        /// versión 2-modelos vocals/accompaniment. Se borran al detectar que
        /// el single-file ya está presente.
        /// </summary>
        private static readonly string[] LegacyBagFiles =
        [
            "htdemucs_ft_drums.onnx",
            "htdemucs_ft_bass.onnx",
            "htdemucs_ft_other.onnx",
            "htdemucs_ft_vocals.onnx",
            "vocals.onnx",
            "accompaniment.onnx",
        ];

        /// <summary>Ruta completa al modelo single-file.</summary>
        public static string GetModelPath() => Path.Combine(ModelsDir, ModelFile);

        /// <summary>Devuelve true si el modelo single-file ya está descargado y válido.</summary>
        public static bool ModelsExist()
        {
            var info = new FileInfo(GetModelPath());
            return info.Exists && info.Length > MinValidSize;
        }

        /// <summary>
        /// Borra los 4 modelos FT del bag anterior (migración a single-file)
        /// para liberar ~1.26 GB. Idempotente; tolera errores de permisos.
        /// </summary>
        public static void CleanupLegacyModels()
        {
            foreach (var file in LegacyBagFiles)
            {
                try
                {
                    var path = Path.Combine(ModelsDir, file);
                    if (File.Exists(path))
                        File.Delete(path);
                }
                catch { /* el antivirus u otro proceso puede retener el archivo */ }
            }
        }

        /// <summary>
        /// Descarga el modelo single-file (si falta) y limpia el bag FT
        /// anterior. Reporta progreso y soporta cancelación.
        /// </summary>
        public async Task DownloadModelsAsync(
            IProgress<ModelProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            Directory.CreateDirectory(ModelsDir);

            progress?.Report(new ModelProgress
            {
                Status = "Descargando modelo HT-Demucs single-file (~166 MB)...",
                Percentage = 0,
                BytesDownloaded = 0,
                TotalBytes = 0,
                FileIndex = 1,
                FileTotal = 1
            });

            var outputPath = GetModelPath();
            var info = new FileInfo(outputPath);

            if (!(info.Exists && info.Length > MinValidSize))
            {
                using var httpClient = new HttpClient();
                httpClient.Timeout = TimeSpan.FromMinutes(30);

                using var response = await httpClient.GetAsync(
                    ModelUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                response.EnsureSuccessStatusCode();

                var totalBytes = response.Content.Headers.ContentLength ?? -1;
                var totalBytesKnown = totalBytes > 0;

                // Descarga a .tmp y renombra: así un corte a media descarga
                // no deja un modelo a medias que ModelsExist daría por válido.
                var tempPath = outputPath + ".download";

                await using (var contentStream = await response.Content
                    .ReadAsStreamAsync(cancellationToken))
                await using (var fileStream = new FileStream(
                    tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var buffer = new byte[8192 * 16];
                    long fileRead = 0;
                    int bytesJustRead;

                    while ((bytesJustRead = await contentStream.ReadAsync(
                        buffer, 0, buffer.Length, cancellationToken)) > 0)
                    {
                        await fileStream.WriteAsync(buffer, 0, bytesJustRead,
                            cancellationToken);
                        fileRead += bytesJustRead;

                        var pctFile = totalBytesKnown
                            ? (double)fileRead / totalBytes * 100.0
                            : (double)fileRead / (166 * 1024 * 1024) * 100.0;

                        double mb = fileRead / (1024.0 * 1024.0);
                        progress?.Report(new ModelProgress
                        {
                            Status = totalBytesKnown
                                ? $"Descargando modelo... {mb:F0} MB de {totalBytes / (1024 * 1024)} MB"
                                : $"Descargando modelo... {mb:F0} MB",
                            Percentage = Math.Min(pctFile, 99.9),
                            BytesDownloaded = fileRead,
                            TotalBytes = totalBytesKnown ? totalBytes : fileRead,
                            FileIndex = 1,
                            FileTotal = 1
                        });
                    }
                }

                // Reemplaza el modelo definitivo solo si el .tmp es válido.
                var tmpInfo = new FileInfo(tempPath);
                if (!tmpInfo.Exists || tmpInfo.Length <= MinValidSize)
                {
                    try { File.Delete(tempPath); } catch { }
                    throw new IOException("La descarga del modelo quedó incompleta.");
                }

                if (File.Exists(outputPath))
                    File.Delete(outputPath);
                File.Move(tempPath, outputPath);
            }

            // Migración: libera los ~1.26 GB del bag FT anterior.
            CleanupLegacyModels();

            progress?.Report(new ModelProgress
            {
                Status = "Modelo listo",
                Percentage = 100,
                BytesDownloaded = 1,
                TotalBytes = 1,
                FileIndex = 1,
                FileTotal = 1
            });
        }
    }
}
