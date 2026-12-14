using FluentIcons.Common;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Remove_Top.Controls;
using Remove_Top.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Remove_Top.Features.BatchRename
{
    /// <summary>
    /// Página de Renombrado Masivo: elimina patrones de texto de los nombres de
    /// archivos (audio, video, imagen, documentos) directamente sobre los originales.
    /// Los patrones se persisten en %LOCALAPPDATA%\Remove_Top\patterns.json.
    /// </summary>
    public sealed partial class BatchRenamePage : Page
    {
        private static readonly string PatternsFile =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppLimits.AppDataFolderName, "patterns.json");

        private readonly ObservableCollection<RenamePattern> _patterns = [];
        private readonly ObservableCollection<RenameResult> _results = [];
        private readonly ObservableCollection<PatternSuggestion> _patternSuggestions = [];
        private CancellationTokenSource? _cts;
        private bool _isProcessing;
        private bool _isSuggesting;
        private IReadOnlyList<string> _selectedFiles = [];

        // Control de la tarjeta premium: se muestra solo si el escaneo se
        // truncó (la carpeta tenía más de FileRenamer.MaxFilesToScan archivos
        // afectados) y el renombrado terminó correctamente.
        private bool _batchTruncated;
        private int _totalAffected;
        private bool _renamingCompleted;

        public BatchRenamePage()
        {
            InitializeComponent();
            PatternsItemsControl.ItemsSource = _patterns;
            ResultsListView.ItemsSource = _results;
            PatternSuggestionsListView.ItemsSource = _patternSuggestions;
            Source.FileFilter = FileRenamer.IsSupportedFile;
            AddPatternButton.Content = UiHelpers.Content(Icon.Add, "Agregar", semibold: false, foreground: AddPatternButton.Foreground);
            StartButton.Content = UiHelpers.Content(Icon.Delete, "Eliminar patrones de los nombres", foreground: StartButton.Foreground);
            CancelButton.Content = UiHelpers.Content(Icon.Dismiss, "Cancelar", semibold: false, foreground: CancelButton.Foreground);
            SuggestPatternsButton.Content = UiHelpers.Content(Icon.Sparkle, "Sugerir patrones con IA", foreground: SuggestPatternsButton.Foreground);
            RestartButton.Content = UiHelpers.Content(Icon.Broom, "Limpiar", semibold: false, foreground: RestartButton.Foreground);

            // Título y subtítulo del encabezado, centralizados en AppLimits.
            PageTitleText.Text = AppLimits.BatchRenamePageTitle;
            PageSubtitleText.Text = AppLimits.BatchRenamePageSubtitle;
            FreeBadgeText.Text = AppLimits.FreeBadgeText;
            BrandText.Text = AppLimits.AppName;

            // Aviso de límite de patrones, generado desde AppLimits para que
            // coincida siempre con el máximo real (BatchRenameMaxPatterns).
            LimitInfoText.Text = AppLimits.BatchRenameLimitMessage;

            // Aviso del límite de archivos (máx. BatchRenameMaxFilesToScan),
            // generado desde AppLimits junto al badge "Versión Gratuita".
            FilesLimitInfoText.Text = AppLimits.BatchRenameFilesLimitMessage;

            LoadPatterns();
            UpdateUI();
        }

        // ================================================================
        // PERSISTENCIA DE PATRONES (guardar/cargar como JSON)
        // ================================================================

        private void SavePatterns()
        {
            try
            {
                var dir = Path.GetDirectoryName(PatternsFile);
                if (dir != null) Directory.CreateDirectory(dir);

                var texts = _patterns.Select(p => p.Text).ToArray();
                var json = JsonSerializer.Serialize(texts);
                File.WriteAllText(PatternsFile, json);
            }
            catch { }
        }

        private void LoadPatterns()
        {
            try
            {
                if (!File.Exists(PatternsFile)) return;
                var json = File.ReadAllText(PatternsFile);
                var texts = JsonSerializer.Deserialize<string[]>(json);
                if (texts != null)
                {
                    // Limpia los patrones heredados del JSON (espacios de la
                    // versión previa que solo hacía Trim, o ninguno).
                    foreach (var t in texts.Take(AppLimits.BatchRenameMaxPatterns))
                    {
                        var clean = CleanPattern(t);
                        if (clean.Length > 0 &&
                            !_patterns.Any(p => AccentFolder.AreEquivalent(p.Text, clean)))
                            _patterns.Add(new RenamePattern { Text = clean });
                    }
                }
            }
            catch { }
        }

        // ================================================================
        // SELECCIÓN DE CARPETA
        // ================================================================

        // ================================================================
        // SELECCIÓN DE ORIGEN (carpeta / archivos / arrastre)
        // ================================================================

        /// <summary>
        /// Al soltar contenido sobre la página (carpetas o archivos) se carga en
        /// el control de origen. Si la app está procesando o sugiriendo, se ignora.
        /// </summary>
        private void DropTarget_FilesDropped(object? sender, DropFilesEventArgs e)
        {
            if (_isProcessing || _isSuggesting) return;
            Source.LoadSource(e.Paths);
        }

        /// <summary>
        /// Si el arrastre no se pudo leer (fallo Win10), se muestra el motivo
        /// en la línea de estado del origen en vez de quedarse en silencio.
        /// </summary>
        private void DropTarget_DropFailed(object? sender, DropFailedEventArgs e)
        {
            if (_isProcessing || _isSuggesting) return;
            Source.SetStatus(e.Reason);
        }

        /// <summary>
        /// Al cambiar el estado del origen (carga/reset) se guardan los archivos
        /// seleccionados y se recalculan la vista previa y la UI.
        /// </summary>
        private void Source_StateChanged(object? sender, EventArgs e)
        {
            if (_isProcessing || _isSuggesting) return;

            _selectedFiles = Source.HasFiles ? Source.Files : [];
            ClearSuggestions();
            UpdatePreview();
            UpdateUI();
        }

        // ================================================================
        // GESTIÓN DE PATRONES
        // ================================================================

        private void PatternInput_TextChanged(object sender, TextChangedEventArgs e)
        {
            AddPatternButton.IsEnabled = !string.IsNullOrWhiteSpace(PatternInput.Text)
                                         && _patterns.Count < AppLimits.BatchRenameMaxPatterns;
        }

        private void PatternInput_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                e.Handled = true;
                AddPattern();
            }
        }

        private void AddPatternButton_Click(object sender, RoutedEventArgs e) => AddPattern();

        private void AddPattern()
        {
            // Si el patrón ya existe (sin distinguir mayúsculas ni acentos) se
            // avisa con un popup en vez de fallar en silencio.
            var text = CleanPattern(PatternInput.Text);
            if (text.Length > 0 && _patterns.Any(p => AccentFolder.AreEquivalent(p.Text, text)))
            {
                ShowDuplicatePopup(text);
                return;
            }

            if (TryAddPattern(PatternInput.Text))
            {
                PatternInput.Text = "";
                PatternInput.Focus(FocusState.Programmatic);
            }
        }

        /// <summary>
        /// Muestra el popup de "patrón duplicado" con el texto rechazado.
        /// El velo y la tarjeta se animan con rebote (patrón de Descargas/Cuenta).
        /// </summary>
        private void ShowDuplicatePopup(string pattern)
        {
            DuplicatePopupSubtitle.Text = $"El patrón «{pattern}» ya está en la lista.";
            DuplicatePopupOverlay.Visibility = Visibility.Visible;
            DuplicatePopupShowStoryboard.Begin();
        }

        private void DuplicatePopupCloseButton_Click(object sender, RoutedEventArgs e)
            => DuplicatePopupOverlay.Visibility = Visibility.Collapsed;

        private void DuplicatePopupOverlay_Tapped(object sender, TappedRoutedEventArgs e)
            => DuplicatePopupOverlay.Visibility = Visibility.Collapsed;

        /// <summary>
        /// Agrega un patrón a la lista si es válido (no vacío, no duplicado y
        /// dentro del máximo). Se limpia al entrar: Trim + colapso de espacios
        /// internos múltiples («DJ  Mix» → «DJ Mix»), y el anti-duplicado
        /// compara sin mayúsculas ni acentos («canción» y «CANCION» se
        /// rechazan como el mismo patrón). Persiste, actualiza la UI y la vista previa.
        /// Devuelve false si no se pudo agregar.
        /// </summary>
        private bool TryAddPattern(string? rawText)
        {
            var text = CleanPattern(rawText);
            if (string.IsNullOrEmpty(text) || _patterns.Count >= AppLimits.BatchRenameMaxPatterns) return false;
            if (_patterns.Any(p => AccentFolder.AreEquivalent(p.Text, text))) return false;

            _patterns.Add(new RenamePattern { Text = text });
            SavePatterns();
            UpdateUI();
            UpdatePreview();
            return true;
        }

        /// <summary>
        /// Limpia un patrón tal como se guarda: quita espacios de los bordes
        /// y colapsa los espacios internos múltiples a uno solo.
        /// </summary>
        private static string CleanPattern(string? rawText) =>
            WhitespaceRegex.Replace((rawText ?? "").Trim(), " ");

        private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);

        private void RemovePattern_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is string text)
            {
                var pattern = _patterns.FirstOrDefault(p => p.Text == text);
                if (pattern != null)
                {
                    _patterns.Remove(pattern);
                    SavePatterns();
                    UpdateUI();
                    UpdatePreview();
                }
            }
        }

        // ================================================================
        // VISTA PREVIA
        // ================================================================

        private void UpdatePreview()
        {
            var patterns = _patterns.Select(p => p.Text).ToArray();

            if (_selectedFiles.Count == 0 || patterns.Length == 0)
            {
                PreviewSection.Visibility = Visibility.Collapsed;
                UpdateUI();
                return;
            }

            try
            {
                var files = FileRenamer.GetAffectedFiles(_selectedFiles, patterns, out _);

                if (files.Length > 0)
                {
                    PreviewListView.ItemsSource = files.Select(Path.GetFileName).ToArray();
                    AffectedCountText.Text = $"{files.Length} archivo(s)";
                    PreviewSection.Visibility = Visibility.Visible;
                }
                else
                {
                    PreviewListView.ItemsSource = null;
                    AffectedCountText.Text = "0 archivos afectados";
                    PreviewSection.Visibility = Visibility.Visible;
                }
            }
            catch
            {
                PreviewSection.Visibility = Visibility.Collapsed;
            }
            finally
            {
                UpdateUI();
            }
        }

        // ================================================================
        // ESTADO DE LA UI
        // ================================================================

        private void UpdateUI()
        {
            PatternCountText.Text = $"{_patterns.Count}/{AppLimits.BatchRenameMaxPatterns}";
            PatternsContainer.Visibility = _patterns.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            AddPatternButton.IsEnabled = !string.IsNullOrWhiteSpace(PatternInput.Text)
                                         && _patterns.Count < AppLimits.BatchRenameMaxPatterns;
            bool hasResults = _results.Count > 0;
            bool hasSource = _selectedFiles.Count > 0;
            StartButton.IsEnabled = hasSource
                                    && _patterns.Count > 0 && !_isProcessing && !hasResults;
            StartButton.Visibility = hasResults ? Visibility.Collapsed : Visibility.Visible;
            bool showCancel = hasSource && !_isProcessing && !hasResults;
            CancelButton.Visibility = showCancel ? Visibility.Visible : Visibility.Collapsed;
            CancelButton.IsEnabled = showCancel;
            AiSection.Visibility = hasSource && _patterns.Count > 0
                && !hasResults
                ? Visibility.Visible
                : Visibility.Collapsed;

            // La tarjeta premium solo aparece si el escaneo se truncó (carpeta
            // con más de FileRenamer.MaxFilesToScan archivos afectados) y el
            // renombrado ya terminó correctamente. En cualquier otro momento
            // permanece oculta.
            if (_renamingCompleted && _batchTruncated)
            {
                PremiumMessageText.Text = $"Se procesaron solo los primeros {AppLimits.N0(AppLimits.BatchRenameMaxFilesToScan)} de " +
                    $"{_totalAffected} archivos encontrados. Con la versión premium podrás procesar carpetas completas " +
                    "sin límites y renombrar todos los archivos de una sola vez.";
                PremiumSection.Visibility = Visibility.Visible;
            }
            else
            {
                PremiumSection.Visibility = Visibility.Collapsed;
            }

            UpdateAiStatus();
        }

        // ================================================================
        // PROCESO DE RENOMBRADO
        // ================================================================

        private async void StartButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isProcessing)
            {
                _cts?.Cancel();
                return;
            }

            var patterns = _patterns.Select(p => p.Text).ToArray();
            if (_selectedFiles.Count == 0 || patterns.Length == 0) return;

            var files = FileRenamer.GetAffectedFiles(_selectedFiles, patterns, out int totalFound);
            if (files.Length == 0) return;

            // El escaneo se truncó si la carpeta tenía más archivos afectados de
            // los que se procesarán (FileRenamer.MaxFilesToScan). Esto habilita
            // la tarjeta premium, que solo se muestra al terminar el renombrado.
            _batchTruncated = totalFound > files.Length;
            _totalAffected = totalFound;
            _renamingCompleted = false;
            PremiumSection.Visibility = Visibility.Collapsed;

            _results.Clear();
            PreviewListView.ItemsSource = null;
            PreviewSection.Visibility = Visibility.Collapsed;
            RestartButton.Visibility = Visibility.Collapsed;
            CancelButton.Visibility = Visibility.Collapsed;
            _isProcessing = true;
            UpdateAiStatus();
            CompleteBadge.Visibility = Visibility.Collapsed;
            StartButton.Content = UiHelpers.Content(Icon.Dismiss, "Cancelar", foreground: StartButton.Foreground);
            Source.SetEnabled(false);
            PatternInput.IsEnabled = false;
            AddPatternButton.IsEnabled = false;
            SeparatorSpaceCheckBox.IsEnabled = false;
            ProgressSection.Visibility = Visibility.Visible;
            ResultsSection.Visibility = Visibility.Visible;

            _cts = new CancellationTokenSource();
            var renamer = new FileRenamer();

            // Contadores incrementales O(1): antes el resumen recorría toda la
            // lista con LINQ en cada reporte (costo cuadrático con lotes grandes).
            int okCount = 0, failCount = 0;
            var progress = new Progress<RenameProgress>(p =>
            {
                // Barra y contador por reporte (barato); el nombre del archivo
                // cada 10 y siempre en el último (evita 700 re-mediciones de
                // texto; con pocos archivos todo se pinta en una pasada).
                ProgressBar.Value = p.Percentage;
                ProgressCountText.Text = $"{p.CurrentIndex}/{p.TotalCount}";
                if (p.CurrentIndex % 10 == 0 || p.CurrentIndex == p.TotalCount)
                    ProgressText.Text = p.CurrentFile;

                if (p.Result != null)
                {
                    _results.Add(p.Result);
                    if (p.Result.Success) okCount++; else failCount++;
                    SummaryText.Text = $"{okCount} correctos · {failCount} errores · {_results.Count} total";
                }

                // Sin ScrollIntoView por archivo (era 1 re-layout por fila):
                // un solo scroll al final, tras el await.
            });

            try
            {
                await renamer.ProcessFilesAsync(files, patterns, progress, _cts.Token,
                    SeparatorSpaceCheckBox.IsChecked == true);

                // Un solo scroll al final (antes era uno por archivo).
                if (_results.Count > 0)
                    ResultsListView.ScrollIntoView(_results[_results.Count - 1]);

                var ok = _results.Count(r => r.Success);
                var fail = _results.Count(r => !r.Success);
                CompleteText.Text = fail == 0 ? "✓ Completado" : "✓ Completado con errores";
                CompleteBadge.Visibility = Visibility.Visible;
                ProgressBar.Value = 100;
                ProgressText.Text = "Proceso finalizado";
                _renamingCompleted = true;
            }
            catch (OperationCanceledException)
            {
                _results.Add(new RenameResult
                {
                    OriginalName = "---",
                    Success = false,
                    Message = "Proceso cancelado por el usuario"
                });
                UpdateSummary();
            }
            catch (Exception ex)
            {
                _results.Add(new RenameResult
                {
                    OriginalName = "ERROR",
                    Success = false,
                    Message = $"Error general: {ex.Message}"
                });
                UpdateSummary();
            }
            finally
            {
                _isProcessing = false;
                StartButton.Content = UiHelpers.Content(Icon.Delete, "Eliminar patrones de los nombres", foreground: StartButton.Foreground);
                Source.SetEnabled(true);
                PatternInput.IsEnabled = true;
                AddPatternButton.IsEnabled = true;
                SeparatorSpaceCheckBox.IsEnabled = true;
                _cts?.Dispose();
                _cts = null;
                RestartButton.Visibility = Visibility.Visible;
                UpdateUI();
            }
        }

        private void UpdateSummary()
        {
            int ok = _results.Count(r => r.Success);
            int fail = _results.Count(r => !r.Success);
            SummaryText.Text = $"{ok} correctos · {fail} errores · {_results.Count} total";
        }

        /// <summary>
        /// "Limpiar": vuelve la página a su estado inicial tras un
        /// renombrado. Limpia la ruta, los resultados, la vista previa, el
        /// progreso y las sugerencias de IA. Los patrones se conservan porque
        /// son preferencias persistentes (patterns.json).
        /// </summary>
        private void RestartButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isProcessing) return;

            _selectedFiles = [];
            Source.Reset();
            _results.Clear();
            _renamingCompleted = false;
            _batchTruncated = false;
            PremiumSection.Visibility = Visibility.Collapsed;

            PreviewListView.ItemsSource = null;
            PreviewSection.Visibility = Visibility.Collapsed;
            ProgressSection.Visibility = Visibility.Collapsed;
            ResultsSection.Visibility = Visibility.Collapsed;
            CompleteBadge.Visibility = Visibility.Collapsed;
            RestartButton.Visibility = Visibility.Collapsed;
            CancelButton.Visibility = Visibility.Collapsed;

            ProgressBar.Value = 0;
            ProgressText.Text = "";
            ProgressCountText.Text = "";

            ClearSuggestions();
            UpdateUI();
        }

        /// <summary>
        /// "Cancelar": resetea la página al estado inicial tras el análisis
        /// ( limpia ruta, resultados, vista previa, progreso y sugerencias).
        /// Los patrones se conservan.
        /// </summary>
        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isProcessing) return;

            _selectedFiles = [];
            Source.Reset();
            _results.Clear();
            _renamingCompleted = false;
            _batchTruncated = false;
            PremiumSection.Visibility = Visibility.Collapsed;

            PreviewListView.ItemsSource = null;
            PreviewSection.Visibility = Visibility.Collapsed;
            ProgressSection.Visibility = Visibility.Collapsed;
            ResultsSection.Visibility = Visibility.Collapsed;
            CompleteBadge.Visibility = Visibility.Collapsed;
            RestartButton.Visibility = Visibility.Collapsed;
            CancelButton.Visibility = Visibility.Collapsed;

            ProgressBar.Value = 0;
            ProgressText.Text = "";
            ProgressCountText.Text = "";

            ClearSuggestions();
            UpdateUI();
        }

        // ================================================================
        // VERSIÓN PREMIUM
        // ================================================================

        /// <summary>
        /// Abre en el navegador la URL de la versión premium. El destino se
        /// centraliza en <see cref="PremiumLinks.UpgradeUrl"/> para poder
        /// cambiarlo manualmente en un solo lugar. Si la apertura falla se
        /// muestra el motivo en la línea de estado del progreso.
        /// </summary>
        private async void UpgradeButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var uri = new Uri(PremiumLinks.UpgradeUrl);
                await Windows.System.Launcher.LaunchUriAsync(uri);
            }
            catch (Exception ex)
            {
                ProgressText.Text = $"No se pudo abrir el enlace premium: {ex.Message}";
            }
        }

        // ================================================================
        // MEJORA DE PATRONES CON IA
        // ================================================================

        private void UpdateAiStatus()
        {
            bool ready = _selectedFiles.Count > 0
                         && _patterns.Count > 0 && !_isProcessing && !_isSuggesting;

            AiStatusText.Text = ready
                ? "Se enviarán los patrones y los primeros 10 nombres de archivos afectados al servidor Topremix."
                : "Carga una carpeta o archivos y agrega patrones para habilitar la sugerencia de IA.";
            SuggestPatternsButton.IsEnabled = ready;
        }

        private async void SuggestPatternsButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isSuggesting) return;

            var patterns = _patterns.Select(p => p.Text).ToArray();
            var fileNames = FileRenamer.GetAffectedFiles(_selectedFiles, patterns, out _)
                .Select(Path.GetFileNameWithoutExtension)
                .Where(n => !string.IsNullOrEmpty(n))
                .Cast<string>()
                .Take(10)
                .ToArray();

            if (patterns.Length == 0 || fileNames.Length == 0)
            {
                AiStatusText.Text = "Se necesita cargar archivos afectados y al menos un patrón.";
                return;
            }

            _isSuggesting = true;
            SuggestPatternsButton.IsEnabled = false;
            Source.SetEnabled(false);
            PatternInput.IsEnabled = false;
            AddPatternButton.IsEnabled = false;
            AiProgressBar.Visibility = Visibility.Visible;
            AiStatusText.Text = "Enviando datos al servidor Topremix...";

            var provider = new GroqPatternSuggester();

            try
            {
                var suggestions = await provider.SuggestPatternsAsync(patterns, fileNames);

                _patternSuggestions.Clear();
                foreach (var s in suggestions)
                    _patternSuggestions.Add(s);

                ApproveAllCheckBox.IsChecked = false;
                PatternSuggestionsSection.Visibility = _patternSuggestions.Count > 0
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                UpdateApprovedCount();

                AiStatusText.Text = $"{_patternSuggestions.Count} patrón(es) sugerido(s). Marca los que quieras agregar.";
            }
            catch (Exception ex)
            {
                AiStatusText.Text = $"Error: {ex.Message}";
            }
            finally
            {
                _isSuggesting = false;
                AiProgressBar.Visibility = Visibility.Collapsed;
                Source.SetEnabled(true);
                PatternInput.IsEnabled = true;
                AddPatternButton.IsEnabled = true;
                UpdateAiStatus();
                UpdateUI();
            }
        }

        private void ApproveAllCheckBox_Click(object sender, RoutedEventArgs e)
        {
            bool approve = ApproveAllCheckBox.IsChecked == true;
            foreach (var s in _patternSuggestions)
                s.IsApproved = approve;
            UpdateApprovedCount();
        }

        private void ApplyApprovedButton_Click(object sender, RoutedEventArgs e)
        {
            foreach (var s in _patternSuggestions.Where(s => s.IsApproved).ToList())
                TryAddPattern(s.Text);

            ClearSuggestions();
            UpdateAiStatus();
            UpdatePreview();
        }

        private void ClearSuggestions()
        {
            _patternSuggestions.Clear();
            ApproveAllCheckBox.IsChecked = false;
            PatternSuggestionsSection.Visibility = Visibility.Collapsed;
            UpdateApprovedCount();
        }

        private void UpdateApprovedCount()
        {
            int approved = _patternSuggestions.Count(s => s.IsApproved);
            ApprovedCountText.Text = $"{approved} de {_patternSuggestions.Count} aprobados";
            ApplyApprovedButton.IsEnabled = approved > 0;
        }
    }
}
