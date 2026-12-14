using FluentIcons.Common;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NAudio.Wave;
using Remove_Top.Controls;
using Remove_Top.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Remove_Top.Features.VocalRemoval
{
    /// <summary>
    /// Página de Extracción de Stems: separa la canción en voz, bajo, melodía
    /// y batería con IA (modelo single-file HT-Demucs en ONNX, 4 stems en una
    /// sola pasada) usando VocalSeparator. El usuario elige con checkboxes
    /// qué stems exportar (por defecto solo voz); la sesión se carga de forma
    /// perezosa al iniciar el lote y se libera al salir de la página.
    /// Exporta WAV estéreo a la subcarpeta "OneDj_Stems".
    /// Máximo 1 canción estéreo por lote. Muestra una advertencia
    /// informativa (no bloqueante) si hay canciones largas.
    /// </summary>
    public sealed partial class VocalRemovalPage : Page
    {
        private readonly ObservableCollection<string> _queue = [];
        private readonly List<string> _queuePaths = [];
        private readonly ObservableCollection<StemResult> _results = [];
        private CancellationTokenSource? _cts;
        private bool _isProcessing;

        /// <summary>Carpeta de los stems de la última tanda (para "Abrir ubicación").</summary>
        private string _lastOutputFolder = "";

        public VocalRemovalPage()
        {
            InitializeComponent();
            QueueListView.ItemsSource = _queue;
            ResultsListView.ItemsSource = _results;
            DownloadButton.Content = UiHelpers.Content(Icon.ArrowDownload, "Descargar modelo (~166 MB)", semibold: false, foreground: DownloadButton.Foreground);
            StartButton.Content = UiHelpers.Content(Icon.Mic, "Extraer stems seleccionados", foreground: StartButton.Foreground);
            OpenFolderButton.Content = UiHelpers.Content(Icon.FolderOpen, "Abrir ubicación", semibold: false, foreground: OpenFolderButton.Foreground);
            ClearButton.Content = UiHelpers.Content(Icon.Broom, "Limpiar", semibold: false, foreground: ClearButton.Foreground);

            // Configuración del control de origen: solo audio, sin subcarpetas.
            Source.FileFilter = VocalSeparator.IsAudioFile;
            Source.PickerExtensions = [".mp3", ".wav", ".flac", ".m4a", ".aac", ".ogg", ".wma"];

            // Título y descripción del encabezado, centralizados en AppLimits
            // para que el máximo de canciones por lote coincida siempre con el real.
            PageTitleText.Text = AppLimits.VocalRemovalPageTitle;
            PageDescriptionText.Text = AppLimits.VocalRemovalPageSubtitle;
            BrandText.Text = AppLimits.AppName;
            ModelInfoText.Text =
                $"{AppLimits.AppName} necesita descargar 1 modelo de IA (~166 MB) " +
                "para separar voz, bajo, melod\u00eda y bater\u00eda en una sola pasada. " +
                "La descarga ocurre solo una vez. Despu\u00e9s funciona sin internet.";

            // Por defecto solo Voz (caso principal "Remove Top"); el usuario
            // marca bajo/melod\u00eda/bater\u00eda si quiere exportarlos tambi\u00e9n.
            VocalsCheck.IsChecked = true;
            BassCheck.IsChecked = false;
            MelodyCheck.IsChecked = false;
            DrumsCheck.IsChecked = false;

            InitializePage();

            // MainWindow cambia ContentFrame.Content sin Frame.Navigate, así
            // que OnNavigatedFrom no se dispara: el hook correcto es Unloaded.
            Unloaded += VocalRemovalPage_Unloaded;
        }

        /// <summary>
        /// Al salir de la página se libera la sesión ONNX (cientos de MB de
        /// GPU/CPU) si no hay un lote en curso. La próxima vez se recarga
        /// en perezoso al pulsar "Extraer".
        /// </summary>
        private void VocalRemovalPage_Unloaded(object sender, RoutedEventArgs e)
        {
            if (!_isProcessing)
                App.VocalSeparator.UnloadModel();
        }

        private void InitializePage()
        {
            // Si el modelo ya está descargado, no se carga nada aquí:
            // la sesión se carga de forma perezosa al pulsar "Extraer".
            if (ModelDownloader.ModelsExist())
            {
                // Migración: borra el bag FT anterior (~1.26 GB) si quedó.
                ModelDownloader.CleanupLegacyModels();
                ModelSection.Visibility = Visibility.Collapsed;
                FolderSection.Visibility = Visibility.Visible;
                return;
            }

            ModelStatusText.Text = "No descargado";
            ModelProgressBar.IsIndeterminate = false;
            DownloadButton.IsEnabled = true;
        }

        private async void DownloadButton_Click(object sender, RoutedEventArgs e)
        {
            DownloadButton.IsEnabled = false;
            DownloadButton.Content = UiHelpers.Content(Icon.ArrowClockwise, "Descargando...", semibold: false, foreground: DownloadButton.Foreground);
            ModelProgressBar.IsIndeterminate = false;
            ModelProgressBar.Visibility = Visibility.Visible;

            var progress = new Progress<ModelProgress>(p =>
            {
                ModelProgressBar.Value = p.Percentage;
                ModelStatusText.Text = p.Status;
                ModelInfoText.Text = p.TotalBytes > 0
                    ? $"Descargando... {p.BytesDownloaded / 1024 / 1024} MB de {p.TotalBytes / 1024 / 1024} MB"
                    : $"Descargando... {p.BytesDownloaded / 1024 / 1024} MB";
            });

            try
            {
                var downloader = new ModelDownloader();
                await downloader.DownloadModelsAsync(progress);

                if (ModelDownloader.ModelsExist())
                {
                    ModelStatusText.Text = "Listo";
                    ModelInfoText.Text = "Modelo de IA descargado correctamente.";
                    await Task.Delay(500);
                    ModelSection.Visibility = Visibility.Collapsed;
                    FolderSection.Visibility = Visibility.Visible;
                }
                else
                {
                    ModelStatusText.Text = "Descarga incompleta";
                    ModelInfoText.Text = "Falta el modelo. Intenta descargar de nuevo.";
                    DownloadButton.IsEnabled = true;
                    DownloadButton.Content = UiHelpers.Content(Icon.ArrowClockwise, "Reintentar descarga", semibold: false, foreground: DownloadButton.Foreground);
                }
            }
            catch (Exception ex)
            {
                ModelStatusText.Text = "Error";
                ModelInfoText.Text = $"Error de descarga: {ex.Message}";
                DownloadButton.IsEnabled = true;
                DownloadButton.Content = UiHelpers.Content(Icon.ArrowClockwise, "Reintentar descarga", semibold: false, foreground: DownloadButton.Foreground);
            }
        }

        /// <summary>
        /// Al soltar contenido sobre la página (carpetas o archivos) se carga en
        /// el control de origen. Solo se acepta si el modelo ya está listo y
        /// la app no está procesando.
        /// </summary>
        private void DropTarget_FilesDropped(object? sender, DropFilesEventArgs e)
        {
            if (_isProcessing) return;
            if (FolderSection.Visibility != Visibility.Visible) return;
            Source.LoadSource(e.Paths);
        }

        /// <summary>
        /// Si el arrastre no se pudo leer (fallo Win10), se muestra el motivo
        /// en la línea de estado del origen en vez de quedarse en silencio.
        /// </summary>
        private void DropTarget_DropFailed(object? sender, DropFailedEventArgs e)
        {
            if (_isProcessing) return;
            if (FolderSection.Visibility != Visibility.Visible) return;
            Source.SetStatus(e.Reason);
        }

        /// <summary>
        /// Al cambiar el estado del origen (carga/reset) se reconstruye la cola
        /// de canción estéreo (máx. <see cref="AppLimits.VocalRemovalMaxFilesPerBatch"/>)
        /// y se evalúa la advertencia de canciones largas.
        /// </summary>
        private void Source_StateChanged(object? sender, EventArgs e)
        {
            if (_isProcessing) return;
            if (Source.HasFiles)
                LoadQueue();
            else
            {
                _queue.Clear();
                _queuePaths.Clear();
                QueueSection.Visibility = Visibility.Collapsed;
                FileCountText.Visibility = Visibility.Collapsed;
                StemsSection.Visibility = Visibility.Collapsed;
                LongSongWarning.IsOpen = false;
                StartButton.IsEnabled = false;
            }
        }

        /// <summary>
        /// Llena la cola con la canción estéreo de los archivos cargados
        /// (hasta el máximo por lote), actualiza los contadores de la UI y
        /// muestra la advertencia de canción larga si aplica.
        /// </summary>
        private void LoadQueue()
        {
            var stereoFiles = Source.Files
                .Where(f => IsStereo(f))
                .Take(AppLimits.VocalRemovalMaxFilesPerBatch)
                .ToArray();

            _queue.Clear();
            _queuePaths.Clear();
            foreach (var f in stereoFiles)
            {
                _queue.Add(Path.GetFileName(f));
                _queuePaths.Add(f);
            }

            if (_queue.Count > 0)
            {
                QueueSection.Visibility = Visibility.Visible;
                StemsSection.Visibility = Visibility.Visible;
                QueueCountText.Text = $"{_queue.Count}/{AppLimits.VocalRemovalMaxFilesPerBatch}";
                FileCountText.Text = AppLimits.VocalRemovalMaxFilesPerBatch == 1
                    ? (Source.Files.Count > 1
                        ? $"Se procesar\u00e1 1 de {Source.Files.Count} archivo(s) (una canci\u00f3n a la vez)"
                        : $"{Source.Files.Count} archivo(s) de audio encontrado(s)")
                    : $"{Source.Files.Count} archivo(s) de audio encontrado(s) \u00b7 {_queue.Count} compatible(s)";
                UpdateLongSongWarning();
            }
            else
            {
                QueueSection.Visibility = Visibility.Collapsed;
                StemsSection.Visibility = Visibility.Collapsed;
                LongSongWarning.IsOpen = false;
                FileCountText.Text = $"{Source.Files.Count} archivo(s) de audio encontrado(s) \u00b7 Ninguno compatible (se requiere est\u00e9reo)";
            }
            FileCountText.Visibility = Visibility.Visible;
            StartButton.IsEnabled = _queue.Count > 0 && !_isProcessing && GetSelectedStems().Count > 0;
        }

        private static bool IsStereo(string path)
        {
            try
            {
                using var reader = new MediaFoundationReader(path);
                return reader.WaveFormat.Channels >= 2;
            }
            catch { return false; }
        }

        /// <summary>
        /// Muestra (solo informativa, no bloqueante) la advertencia de canción
        /// larga si la canción de la cola supera el umbral de
        /// <see cref="AppLimits.VocalRemovalLongSongSeconds"/>: una canción
        /// muy larga puede demorar varios minutos en CPU.
        /// </summary>
        private void UpdateLongSongWarning()
        {
            long threshold = AppLimits.VocalRemovalLongSongSeconds;
            string? longestName = null;
            double longestSeconds = 0;

            foreach (var path in _queuePaths)
            {
                double seconds = VocalSeparator.GetDurationSeconds(path);
                if (seconds >= threshold && seconds > longestSeconds)
                {
                    longestSeconds = seconds;
                    longestName = Path.GetFileName(path);
                }
            }

            if (longestName == null)
            {
                LongSongWarning.IsOpen = false;
                return;
            }

            int minutes = (int)(longestSeconds / 60);
            int secs = (int)(longestSeconds % 60);
            LongSongWarning.Title = "Canci\u00f3n larga";
            LongSongWarning.Message =
                $"\u00ab{longestName}\u00bb dura {minutes}:{secs:00} min. " +
                "El procesamiento puede demorar varios minutos " +
                "(especialmente en CPU). Solo es una advertencia.";
            LongSongWarning.IsOpen = true;
        }

        /// <summary>Devuelve las claves de los stems marcados en los checkboxes (orden de AllStems).</summary>
        private List<string> GetSelectedStems()
        {
            var selected = new List<string>();
            foreach (var stem in VocalSeparator.AllStems)
            {
                bool isChecked = stem.Key switch
                {
                    "drums" => DrumsCheck.IsChecked == true,
                    "bass" => BassCheck.IsChecked == true,
                    "other" => MelodyCheck.IsChecked == true,
                    "vocals" => VocalsCheck.IsChecked == true,
                    _ => false
                };
                if (isChecked) selected.Add(stem.Key);
            }
            return selected;
        }

        private void StemCheck_Changed(object sender, RoutedEventArgs e)
        {
            // IsChecked="True" en la XAML dispara Checked durante
            // InitializeComponent, ANTES de que StartButton exista.
            if (StartButton == null) return;
            StartButton.IsEnabled = _queue.Count > 0 && !_isProcessing && GetSelectedStems().Count > 0;
        }

        private async void StartButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isProcessing)
            {
                _cts?.Cancel();
                return;
            }

            if (_queuePaths.Count == 0) return;

            var stemKeys = GetSelectedStems();
            if (stemKeys.Count == 0) return;

            var files = _queuePaths.ToArray();

            _results.Clear();
            _isProcessing = true;
            CompleteBadge.Visibility = Visibility.Collapsed;
            EndActionsSection.Visibility = Visibility.Collapsed;
            _lastOutputFolder = "";
            StartButton.Content = UiHelpers.Content(Icon.Dismiss, "Cancelar", foreground: StartButton.Foreground);
            Source.SetEnabled(false);
            VocalsCheck.IsEnabled = false;
            BassCheck.IsEnabled = false;
            MelodyCheck.IsEnabled = false;
            DrumsCheck.IsEnabled = false;
            ProgressSection.Visibility = Visibility.Visible;
            ResultsSection.Visibility = Visibility.Visible;
            OverallProgressBar.Value = 0;
            FileProgressBar.Value = 0;
            FileProgressBar.IsIndeterminate = true;
            ProgressText.Text = "Cargando modelo de IA...";

            _cts = new CancellationTokenSource();

            var progress = new Progress<StemProgress>(p =>
            {
                OverallProgressBar.Value = p.Percentage;
                ProgressCountText.Text = $"{p.CurrentIndex}/{p.TotalCount}";
                FileProgressBar.IsIndeterminate = false;
                FileProgressBar.Value = p.FileProgress;

                if (p.FileProgress < 100)
                    ProgressText.Text = $"Procesando: {p.CurrentFile} ({p.FileProgress:F0}%)";
                else
                    ProgressText.Text = $"Finalizado: {p.CurrentFile}";

                if (p.Result != null)
                {
                    _results.Add(p.Result);
                    ResultsListView.ScrollIntoView(p.Result);
                    UpdateSummary();
                }
            });

            try
            {
                // Carga perezosa del modelo single-file (una sola sesión).
                bool loaded = await App.VocalSeparator.EnsureModelLoadedAsync(
                    null, _cts.Token);

                if (!loaded)
                {
                    _results.Add(new StemResult
                    {
                        FileName = "ERROR",
                        Success = false,
                        Message = "No se pudo cargar el modelo de IA. Revisa el espacio en disco o vuelve a intentarlo."
                    });
                    UpdateSummary();
                    CompleteText.Text = "\u2715 Error al cargar";
                    CompleteBadge.Visibility = Visibility.Visible;
                    return;
                }

                await App.VocalSeparator.ProcessFilesAsync(files, stemKeys, progress, _cts.Token);

                var ok = _results.Count(r => r.Success);
                var fail = _results.Count(r => !r.Success);
                CompleteText.Text = fail == 0 ? "\u2713 Completado" : "\u2713 Completado con errores";
                CompleteBadge.Visibility = Visibility.Visible;
                OverallProgressBar.Value = 100;
                ProgressText.Text = "Proceso finalizado";
            }
            catch (OperationCanceledException)
            {
                var canceled = new StemResult
                {
                    FileName = "---",
                    Success = false,
                    Message = "Proceso cancelado"
                };
                _results.Add(canceled);
                UpdateSummary();
            }
            catch (Exception ex)
            {
                var error = new StemResult
                {
                    FileName = "ERROR",
                    Success = false,
                    Message = $"Error general: {ex.Message}"
                };
                _results.Add(error);
                UpdateSummary();
            }
            finally
            {
                _isProcessing = false;
                StartButton.Content = UiHelpers.Content(Icon.Mic, "Extraer stems seleccionados", foreground: StartButton.Foreground);
                Source.SetEnabled(true);
                VocalsCheck.IsEnabled = true;
                BassCheck.IsEnabled = true;
                MelodyCheck.IsEnabled = true;
                DrumsCheck.IsEnabled = true;
                FileProgressBar.IsIndeterminate = false;
                _cts?.Dispose();
                _cts = null;

                // Carpeta de salida de la última tanda (para "Abrir ubicación")
                // y barra final: siempre Limpiar; "Abrir ubicación" solo si la
                // carpeta de los stems existe.
                _lastOutputFolder = _results.LastOrDefault(r => r.Success)?.OutputPath ?? "";
                if (_results.Count > 0)
                    ShowEndActions();
            }
        }

        /// <summary>
        /// Muestra la barra final: siempre Limpiar; "Abrir ubicación" solo si
        /// la tanda dejó stems en una carpeta que existe.
        /// </summary>
        private void ShowEndActions()
        {
            OpenFolderButton.Visibility = Directory.Exists(_lastOutputFolder)
                ? Visibility.Visible : Visibility.Collapsed;
            EndActionsSection.Visibility = Visibility.Visible;
        }

        private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
        {
            if (!Directory.Exists(_lastOutputFolder))
            {
                CompleteText.Text = "Carpeta no disponible";
                CompleteBadge.Visibility = Visibility.Visible;
                return;
            }
            try
            {
                Process.Start("explorer.exe", _lastOutputFolder);
            }
            catch (Exception ex)
            {
                App.Log("VocalRemovalPage.OpenFolderButton_Click", _lastOutputFolder + " :: " + ex.Message);
            }
        }

        /// <summary>
        /// Reset completo de la página (patrón Descargas): resultados,
        /// progreso, barra final y origen cargado; la sesión ONNX se
        /// conserva hasta salir de la página.
        /// </summary>
        private void ClearButton_Click(object sender, RoutedEventArgs e)
        {
            try { _cts?.Cancel(); } catch { }

            _results.Clear();
            SummaryText.Text = "";
            CompleteBadge.Visibility = Visibility.Collapsed;
            CompleteText.Text = "";

            ProgressSection.Visibility = Visibility.Collapsed;
            ResultsSection.Visibility = Visibility.Collapsed;
            EndActionsSection.Visibility = Visibility.Collapsed;
            _lastOutputFolder = "";

            OverallProgressBar.Value = 0;
            FileProgressBar.Value = 0;
            FileProgressBar.IsIndeterminate = false;
            ProgressText.Text = "";
            StartButton.IsEnabled = false;

            Source.Reset();
        }

        private void UpdateSummary()
        {
            int ok = _results.Count(r => r.Success);
            int fail = _results.Count(r => !r.Success);
            SummaryText.Text = $"{ok} correctos \u00b7 {fail} errores \u00b7 {_results.Count} total";
        }
    }
}
