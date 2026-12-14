using FluentIcons.Common;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Remove_Top.Controls;
using Remove_Top.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Windows.UI;

namespace Remove_Top.Features.QuickRename
{
    /// <summary>
    /// Página de Edición Rápida: selecciona una carpeta o archivos .mp3/.wav
    /// (carpeta, botones o arrastre) y permite editar cada nombre en una caja
    /// de texto inline (con extensión). Aplica los cambios con File.Move
    /// directamente sobre los originales.
    /// </summary>
    public sealed partial class QuickRenamePage : Page
    {
        private readonly ObservableCollection<QuickRenameItem> _items = [];
        private readonly List<(QuickRenameItem Item, string Name)[]> _undoStack = [];
        private const int MaxUndoSteps = 100;
        private (QuickRenameItem Item, string Name)[]? _pendingManualState;
        private TextBox? _activeTextBox;
        private bool _manualPushed;
        private bool _suppressUndo;
        private CancellationTokenSource? _cts;
        private bool _isProcessing;

        public QuickRenamePage()
        {
            InitializeComponent();
            FilesListView.ItemsSource = _items;
            ResetButton.Content = UiHelpers.Content(Icon.ArrowUndo, "Restaurar", semibold: false, foreground: ResetButton.Foreground);
            UndoButton.Content = UiHelpers.Icon(Icon.ArrowUndo, foreground: UndoButton.Foreground);
            StartButton.Content = UiHelpers.Content(Icon.Checkmark, "Aplicar cambios", foreground: StartButton.Foreground);
            CaseButton.Content = UiHelpers.Icon(Icon.TextChangeCase, foreground: CaseButton.Foreground);
            RefreshButton.Content = UiHelpers.Icon(Icon.ArrowClockwise, foreground: RefreshButton.Foreground);
            AddPatternButton.Content = UiHelpers.Content(Icon.Add, "Patrón", semibold: false, foreground: AddPatternButton.Foreground);
            CleanButton.Content = UiHelpers.Content(Icon.Broom, "Limpiar", semibold: false, foreground: CleanButton.Foreground);
            PatternTextBox.MaxLength = AppLimits.QuickRenameMaxPatternLength;
            PatternCountText.Text = $"0/{AppLimits.QuickRenameMaxPatternLength}";
            FreeBadgeText.Text = AppLimits.FreeBadgeText;
            LimitInfoText.Text = AppLimits.QuickRenameLimitMessage;

            // Configuración del control de origen: solo .mp3/.wav, recursivo con subcarpetas.
            // El tope de archivos sale de AppLimits (única fuente de verdad) para
            // que el comportamiento real coincida siempre con el mensaje mostrado.
            Source.FileFilter = QuickRenamer.IsSupportedFile;
            Source.PickerExtensions = [".mp3", ".wav"];
            Source.MaxFiles = AppLimits.QuickRenameMaxFilesToScan;

            // Título y subtítulo del encabezado, centralizados en AppLimits.
            PageTitleText.Text = AppLimits.QuickRenamePageTitle;
            PageSubtitleText.Text = AppLimits.QuickRenamePageSubtitle;
            BrandText.Text = AppLimits.AppName;

            // Al salir de la página se cancela cualquier renombrado en curso.
            // Las páginas se cachean en MainWindow, así que sin esto el proceso
            // seguiría corriendo en background al navegar a otra página.
            Unloaded += QuickRenamePage_Unloaded;
        }

        /// <summary>
        /// Al navegar fuera de la página se cancela el renombrado en curso
        /// (si lo hubiera) para no dejar trabajo en background sobre una página
        /// cacheada. El finally de StartButton_Click se encarga de restablecer
        /// el estado de la UI.
        /// </summary>
        private void QuickRenamePage_Unloaded(object sender, RoutedEventArgs e)
        {
            if (_isProcessing)
                _cts?.Cancel();
        }

        // ================================================================
        // ARRASTRE / CARGA DE ORIGEN
        // ================================================================

        /// <summary>
        /// Al soltar contenido sobre la página (toda la página es destino de
        /// arrastre) se carga en el control de origen, que escanea carpetas o
        /// usa archivos sueltos. Si la app está procesando, se ignora.
        /// </summary>
        private void DropTarget_FilesDropped(object? sender, DropFilesEventArgs e)
        {
            if (_isProcessing) return;
            Source.LoadSource(e.Paths);
        }

        /// <summary>
        /// Si el arrastre no se pudo leer (fallo Win10), se muestra el motivo
        /// en la línea de estado del origen en vez de quedarse en silencio.
        /// </summary>
        private void DropTarget_DropFailed(object? sender, DropFailedEventArgs e)
        {
            if (_isProcessing) return;
            Source.SetStatus(e.Reason);
        }

        /// <summary>
        /// Al cambiar el estado del origen (carga/reset) se reconstruye la lista
        /// editable a partir de los archivos seleccionados.
        /// </summary>
        private void Source_StateChanged(object? sender, EventArgs e)
        {
            if (_isProcessing) return;

            ResultSection.Visibility = Visibility.Collapsed;
            CompleteBadge.Visibility = Visibility.Collapsed;
            ShowResultErrors([]);
            ShowResultSuccess([], 0);
            HidePatternPopup();

            if (Source.HasFiles)
                PopulateItems();
            else
                ClearItems();

            UpdateUI();
        }

        /// <summary>Reconstruye la lista editable a partir de los archivos cargados.</summary>
        private void PopulateItems()
        {
            foreach (var item in _items)
                item.PropertyChanged -= Item_PropertyChanged;

            _items.Clear();
            _undoStack.Clear();

            foreach (var file in Source.Files)
            {
                var name = Path.GetFileName(file);
                var item = new QuickRenameItem
                {
                    OriginalPath = file,
                    OriginalName = name,
                    LoadedName = name,
                    CurrentName = name
                };
                item.PropertyChanged += Item_PropertyChanged;
                _items.Add(item);
            }

            FileCountText.Text = Source.Truncated
                ? $"{Source.ScannedFiles} archivo(s) .mp3/.wav (mostrando los primeros {Source.ScannedFiles} de {Source.TotalFound})"
                : $"{_items.Count} archivo(s) .mp3/.wav encontrado(s)";
            FileCountText.Visibility = Visibility.Visible;
            ListSection.Visibility = _items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Limpia la lista editable (cuando el origen queda sin archivos).</summary>
        private void ClearItems()
        {
            foreach (var item in _items)
                item.PropertyChanged -= Item_PropertyChanged;
            _items.Clear();
            _undoStack.Clear();
            FileCountText.Visibility = Visibility.Collapsed;
            ListSection.Visibility = Visibility.Collapsed;
        }

        private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(QuickRenameItem.IsDirty))
                UpdateUI();
        }

        private void ResetButton_Click(object sender, RoutedEventArgs e)
        {
            var undoState = CaptureUndoState();
            bool changed = false;
            _suppressUndo = true;
            try
            {
                foreach (var item in _items)
                {
                    if (!string.Equals(item.CurrentName, item.OriginalName, StringComparison.Ordinal))
                        changed = true;
                    item.CurrentName = item.OriginalName;
                }
            }
            finally
            {
                _suppressUndo = false;
            }

            if (changed) PushUndoState(undoState);
            UpdateUI();
        }

        /// <summary>
        /// Guarda el estado actual de los nombres (por referencia de ítem) para
        /// poder deshacer el próximo cambio, ya sea de una herramienta o una
        /// edición manual de un nombre.
        /// </summary>
        private (QuickRenameItem Item, string Name)[] CaptureUndoState()
            => _items.Select(i => (i, i.CurrentName)).ToArray();

        /// <summary>
        /// Apila un estado capturado. Solo se llama cuando el cambio realmente
        /// modificó algún nombre (evita pasos de "deshacer" vacíos).
        /// </summary>
        private void PushUndoState((QuickRenameItem Item, string Name)[] state)
        {
            if (state.Length == 0) return;
            _undoStack.Add(state);
            if (_undoStack.Count > MaxUndoSteps)
                _undoStack.RemoveAt(0);
            UpdateUI();
        }

        /// <summary>
        /// Deshace el último cambio, ya sea de una herramienta de la
        /// funcionalidad (mayúsculas/minúsculas, quitar prefijo, enumerar,
        /// agregar patrón o restaurar) o una edición manual de un nombre,
        /// restaurando los nombres tal como estaban.
        /// </summary>
        private void UndoButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isProcessing || _undoStack.Count == 0) return;

            var state = _undoStack[^1];
            _undoStack.RemoveAt(_undoStack.Count - 1);
            _suppressUndo = true;
            try
            {
                foreach (var (item, name) in state)
                {
                    if (_items.Contains(item))
                        item.CurrentName = name;
                }
            }
            finally
            {
                _suppressUndo = false;
            }
            UpdateUI();
        }

        /// <summary>
        /// Al enfocar una caja de nombre se captura el estado previo a la
        /// edición manual. El snapshot se apila recién con el primer cambio
        /// real (ver <see cref="NameTextBox_TextChanged"/>), así "Deshacer"
        /// también revierte lo que el usuario escribe a mano.
        /// </summary>
        private void NameTextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            if (_suppressUndo || _isProcessing) return;
            _activeTextBox = sender as TextBox;
            _pendingManualState = CaptureUndoState();
            _manualPushed = false;
        }

        /// <summary>
        /// Primer cambio de texto de una edición manual: apila el estado
        /// previo (capturado al enfocar) una sola vez por sesión de edición.
        /// Los cambios programáticos (herramientas, deshacer, restaurar) se
        /// ignoran con <see cref="_suppressUndo"/>.
        /// </summary>
        private void NameTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressUndo || _isProcessing) return;
            if (!ReferenceEquals(sender, _activeTextBox)) return;
            if (_pendingManualState == null || _manualPushed) return;

            PushUndoState(_pendingManualState);
            _manualPushed = true;
            _pendingManualState = null;
        }

        /// <summary>Cierra la sesión de edición manual al salir de la caja.</summary>
        private void NameTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (!ReferenceEquals(sender, _activeTextBox)) return;
            _activeTextBox = null;
            _pendingManualState = null;
            _manualPushed = false;
        }

        /// <summary>
        /// Quita una canción de la lista editable (botón "x" de la fila) sin
        /// tocar el disco. Si era la última, se oculta la sección de la lista.
        /// </summary>
        private void DismissItem_Click(object sender, RoutedEventArgs e)
        {
            if (_isProcessing) return;
            if (sender is not FrameworkElement { DataContext: QuickRenameItem item }) return;

            item.PropertyChanged -= Item_PropertyChanged;
            _items.Remove(item);

            if (_items.Count == 0)
            {
                ListSection.Visibility = Visibility.Collapsed;
                FileCountText.Visibility = Visibility.Collapsed;
            }
            else
            {
                FileCountText.Text = $"{_items.Count} archivo(s) .mp3/.wav en la lista";
                FileCountText.Visibility = Visibility.Visible;
            }

            UpdateUI();
        }

        // ================================================================
        // AGREGAR PATRÓN
        // ================================================================

        /// <summary>
        /// Abre el popup de "Agregar patrón": pide un texto (máx. 15) y la
        /// posición (inicio/centro/final). Al aceptar pre-llena los nombres en
        /// la lista; lo definitivo es "Aplicar cambios" (flujo existente).
        /// </summary>
        private void AddPatternButton_Click(object sender, RoutedEventArgs e)
        {
            if (_items.Count == 0 || _isProcessing) return;

            PatternTextBox.Text = "";
            PatternErrorText.Visibility = Visibility.Collapsed;
            PatternStartRadio.IsChecked = true;
            UpdatePatternPreview();
            PatternPopupOverlay.Visibility = Visibility.Visible;
            PatternPopupShowStoryboard.Begin();
        }

        /// <summary>Tocar el velo (fuera de la tarjeta) cierra el popup.</summary>
        private void PatternPopupOverlay_Tapped(object sender, TappedRoutedEventArgs e)
        {
            if (ReferenceEquals(e.OriginalSource, PatternPopupOverlay))
                HidePatternPopup();
        }

        private void PatternCancelButton_Click(object sender, RoutedEventArgs e)
        {
            HidePatternPopup();
        }

        private void HidePatternPopup()
        {
            PatternPopupOverlay.Visibility = Visibility.Collapsed;
        }

        private void PatternTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            PatternCountText.Text = $"{PatternTextBox.Text.Length}/{AppLimits.QuickRenameMaxPatternLength}";
            PatternErrorText.Visibility = Visibility.Collapsed;
            UpdatePatternPreview();
        }

        private void PatternPosition_Checked(object sender, RoutedEventArgs e)
        {
            UpdatePatternPreview();
        }

        private PatternPosition SelectedPatternPosition()
        {
            if (PatternMiddleRadio.IsChecked == true) return PatternPosition.Middle;
            if (PatternEndRadio.IsChecked == true) return PatternPosition.End;
            return PatternPosition.Start;
        }

        /// <summary>
        /// Vista previa en vivo con la primera canción de la lista: muestra cómo
        /// quedaría su nombre con el patrón y la posición elegidos.
        /// </summary>
        private void UpdatePatternPreview()
        {
            if (_items.Count == 0) return;

            var guide = _items[0];
            var pattern = PatternTextBox.Text.Trim();
            PatternPreviewText.Text = string.IsNullOrEmpty(pattern)
                ? $"Ej: {guide.CurrentName}"
                : PatternInserter.InsertFileName(guide.CurrentName, pattern, SelectedPatternPosition());
        }

        /// <summary>
        /// Acepta el patrón: pre-llena el CurrentName de TODOS los ítems (solo
        /// donde cambie) y devuelve el control a la página. No toca disco.
        /// </summary>
        private void PatternAcceptButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isProcessing) return;

            var pattern = PatternTextBox.Text.Trim();
            if (string.IsNullOrEmpty(pattern))
            {
                PatternErrorText.Text = $"Escribe el texto del patrón (máx. {AppLimits.QuickRenameMaxPatternLength} caracteres).";
                PatternErrorText.Visibility = Visibility.Visible;
                return;
            }

            if (pattern.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                PatternErrorText.Text = "El patrón contiene caracteres no válidos para un nombre de archivo.";
                PatternErrorText.Visibility = Visibility.Visible;
                return;
            }

            var position = SelectedPatternPosition();
            var undoState = CaptureUndoState();
            bool changed = false;
            _suppressUndo = true;
            try
            {
                foreach (var item in _items)
                {
                    var updated = PatternInserter.InsertFileName(item.CurrentName, pattern, position);
                    if (!string.Equals(updated, item.CurrentName, StringComparison.Ordinal))
                    {
                        item.CurrentName = updated;
                        changed = true;
                    }
                }
            }
            finally
            {
                _suppressUndo = false;
            }

            if (changed) PushUndoState(undoState);
            HidePatternPopup();
            UpdateUI();
        }

        /// <summary>
        /// Cambia el caso de la base (sin extensión) de TODOS los nombres
        /// cargados según la opción del menú (upper/lower/title), o aplica las
        /// utilidades de numeración: quitar el prefijo numérico inicial
        /// (1-100, p. ej. «15-» o «05-») o enumerar las canciones (01, 02…).
        /// Es solo pre-llenado en vivo: cada TextBox se actualiza al instante
        /// vía CurrentName y "Restaurar originales" lo revierte; el renombrado
        /// real sigue por "Aplicar cambios".
        /// </summary>
        private void CaseItem_Click(object sender, RoutedEventArgs e)
        {
            if (_items.Count == 0 || _isProcessing) return;
            if (sender is not MenuFlyoutItem { Tag: string mode }) return;

            var undoState = CaptureUndoState();
            bool changed = false;
            _suppressUndo = true;
            try
            {
                // Enumerar depende de la POSICIÓN de cada canción en la lista, no
                // de una transformación individual del nombre.
                if (mode == "enumerate")
                {
                    for (int i = 0; i < _items.Count; i++)
                    {
                        var enumerated = EnumerateBase(_items[i].CurrentName, i + 1);
                        if (!string.Equals(enumerated, _items[i].CurrentName, StringComparison.Ordinal))
                        {
                            _items[i].CurrentName = enumerated;
                            changed = true;
                        }
                    }
                }
                else
                {
                    foreach (var item in _items)
                    {
                        var converted = mode switch
                        {
                            "lower" => LowercaseBase(item.CurrentName),
                            "title" => TitleCaseBase(item.CurrentName),
                            "stripnum" => StripNumericPrefix(item.CurrentName),
                            _ => UppercaseBase(item.CurrentName),
                        };
                        if (!string.Equals(converted, item.CurrentName, StringComparison.Ordinal))
                        {
                            item.CurrentName = converted;
                            changed = true;
                        }
                    }
                }
            }
            finally
            {
                _suppressUndo = false;
            }

            if (changed) PushUndoState(undoState);
            UpdateUI();
        }

        /// <summary>
        /// Prefijo numérico inicial: 1 a 100 (con o sin cero a la izquierda)
        /// seguido de guion o guion bajo, con espacios opcionales alrededor.
        /// P. ej. «15-113 Maria…» → quita «15-»; «05-107 Betty…» → quita «05-».
        /// Los números fuera de 1-100 no se tocan (p. ej. «113 Maria…»).
        /// </summary>
        private static readonly Regex NumericPrefixRegex =
            new(@"^\s*(\d{1,3})\s*[-_]\s*", RegexOptions.Compiled);

        /// <summary>
        /// Quita el prefijo numérico inicial de la base del nombre (extensión
        /// intacta). Solo actúa si el número está entre 1 y 100.
        /// </summary>
        private static string StripNumericPrefix(string fileName)
        {
            var ext = Path.GetExtension(fileName);
            var baseName = Path.GetFileNameWithoutExtension(fileName);
            return RemoveNumericPrefix(baseName) + ext;
        }

        /// <summary>
        /// Núcleo del borrado del prefijo numérico sobre la base ya sin
        /// extensión. Devuelve la base intacta si no hay prefijo 1-100.
        /// </summary>
        private static string RemoveNumericPrefix(string baseName)
        {
            var match = NumericPrefixRegex.Match(baseName);
            if (!match.Success) return baseName;
            if (!int.TryParse(match.Groups[1].Value, out int number) || number < 1 || number > 100)
                return baseName;
            return baseName.Substring(match.Length).TrimStart();
        }

        /// <summary>
        /// Enumeración: antepone «01 - », «02 - »… según la posición (1-based)
        /// de la canción. Antes quita cualquier prefijo numérico previo para
        /// que re-enumerar no apile números (idempotente). Extensión intacta.
        /// </summary>
        private static string EnumerateBase(string fileName, int number)
        {
            var ext = Path.GetExtension(fileName);
            var baseName = Path.GetFileNameWithoutExtension(fileName);
            var stripped = RemoveNumericPrefix(baseName);
            var prefix = number.ToString("D2") + " - ";
            return prefix + stripped + ext;
        }

        /// <summary>
        /// Mayúsculas solo a la base del nombre, conservando la extensión tal
        /// cual (.mp3 no se toca). ToUpperInvariant respeta ñ/tildes.
        /// </summary>
        private static string UppercaseBase(string fileName)
        {
            var ext = Path.GetExtension(fileName);
            var baseName = Path.GetFileNameWithoutExtension(fileName);
            return baseName.ToUpperInvariant() + ext;
        }

        /// <summary>Minúsculas solo a la base, extensión intacta.</summary>
        private static string LowercaseBase(string fileName)
        {
            var ext = Path.GetExtension(fileName);
            var baseName = Path.GetFileNameWithoutExtension(fileName);
            return baseName.ToLowerInvariant() + ext;
        }

        /// <summary>
        /// Primera letra de cada palabra en mayúscula (cultura es, respeta
        /// ñ/tildes), extensión intacta. Además capitaliza la letra tras
        /// cada '-' y '_', porque TextInfo.ToTitleCase solo corta por
        /// espacios (p. ej. DANI-FLOW → Dani-Flow, no Dani-flow).
        /// </summary>
        private static string TitleCaseBase(string fileName)
        {
            var ext = Path.GetExtension(fileName);
            var baseName = Path.GetFileNameWithoutExtension(fileName);
            var culture = new System.Globalization.CultureInfo("es");
            var titled = culture.TextInfo.ToTitleCase(baseName.ToLower(culture));

            var chars = titled.ToCharArray();
            for (int i = 1; i < chars.Length; i++)
            {
                if ((chars[i - 1] == '-' || chars[i - 1] == '_') && char.IsLower(chars[i]))
                    chars[i] = char.ToUpper(chars[i], culture);
            }

            return new string(chars) + ext;
        }

        private void UpdateUI()
        {
            int dirty = _items.Count(i => i.IsDirty);
            DirtyCountText.Text = dirty > 0 ? $"{dirty} modificado(s)" : "Sin cambios";
            ResetButton.IsEnabled = dirty > 0;
            RefreshButton.IsEnabled = _items.Count > 0 && !_isProcessing;
            AddPatternButton.IsEnabled = _items.Count > 0 && !_isProcessing;

            // Limpiar (encima de Aplicar) vive mientras haya lista cargada,
            // haya o no resultados — igual que el CleanButton de Duplicados.
            // Se deshabilita durante el proceso: la cancelación ya la cubre
            // el botón principal ("Cancelar").
            CleanButton.Visibility = _items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            CleanButton.IsEnabled = !_isProcessing;
            StartButton.IsEnabled = _items.Count > 0 && dirty > 0 && !_isProcessing;
            StartButton.Content = UiHelpers.Content(Icon.Checkmark,
                dirty > 0 ? $"Aplicar cambios ({dirty})" : "Aplicar cambios",
                foreground: StartButton.Foreground);

            CaseButton.IsEnabled = _items.Count > 0 && !_isProcessing;
            UndoButton.IsEnabled = _items.Count > 0 && _undoStack.Count > 0 && !_isProcessing;
        }

        private async void StartButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isProcessing)
            {
                _cts?.Cancel();
                return;
            }

            if (_items.Count == 0) return;

            _isProcessing = true;
            StartButton.Content = UiHelpers.Content(Icon.Dismiss, "Cancelar", foreground: StartButton.Foreground);
            Source.SetEnabled(false);
            ResetButton.IsEnabled = false;
            RefreshButton.IsEnabled = false;
            AddPatternButton.IsEnabled = false;
            CaseButton.IsEnabled = false;
            UndoButton.IsEnabled = false;

            _cts = new CancellationTokenSource();
            var renamer = new QuickRenamer();
            var pending = _items.Count(i => i.IsDirty);

            try
            {
                var results = await renamer.ApplyRenamesAsync(_items, _cts.Token);

                // Actualiza en el lugar los ítems renombrados: la lista muestra
                // los NOMBRES NUEVOS (ya no depende del snapshot original del
                // origen). Los fallos conservan su nombre para que el usuario
                // pueda corregirlos y reintentar.
                foreach (var result in results)
                {
                    if (!result.Success) continue;

                    result.Item.OriginalPath = result.NewPath;
                    result.Item.OriginalName = result.NewName;
                    result.Item.CurrentName = result.NewName;
                }

                var changed = results.Count(r => r.Success);
                var failed = results.Where(r => !r.Success).ToArray();

                CompleteText.Text = "\u2713 Cambios aplicados";
                CompleteBadge.Background = new SolidColorBrush(Color.FromArgb(255, 0x70, 0xAD, 0x47)); // verde
                CompleteBadge.Visibility = Visibility.Visible;

                ResultSummaryText.Text = failed.Length > 0
                    ? $"Se cambiaron {changed} de {pending} archivo(s). {failed.Length} no se pudieron renombrar."
                    : $"Se cambiaron {changed} de {pending} archivo(s).";
                ShowResultErrors(failed);
                ShowResultSuccess(results.Where(r => r.Success).ToArray(), changed);

                ResultSection.Visibility = Visibility.Visible;
                // La lista se re-renderiza al actualizar los ítems y devuelve
                // el scroll arriba: se aterriza en Limpiar (encima de Aplicar)
                // encolado en baja prioridad, cuando el layout ya se asentó.
                DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low,
                    () => ResultSection.StartBringIntoView());
            }
            catch (OperationCanceledException)
            {
                CompleteText.Text = "\u2715 Cancelado";
                CompleteBadge.Background = new SolidColorBrush(Color.FromArgb(255, 0xE6, 0x7E, 0x22)); // ámbar
                CompleteBadge.Visibility = Visibility.Visible;
                ResultSummaryText.Text = "Proceso cancelado por el usuario.";
                ShowResultErrors([]);
                ShowResultSuccess([], 0);
                ResultSection.Visibility = Visibility.Visible;
                DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low,
                    () => ResultSection.StartBringIntoView());
            }
            finally
            {
                // SetEnabled(true) se llama ANTES de bajar _isProcessing: su
                // StateChanged llega al guard de "procesando" y NO colapsa la
                // tarjeta de resultados (bug: el "✓ Cambios aplicados"
                // desaparecía en el mismo frame al re-habilitar el origen).
                Source.SetEnabled(true);
                _isProcessing = false;
                _undoStack.Clear();
                _cts?.Dispose();
                _cts = null;
                UpdateUI();
            }
        }

        /// <summary>
        /// Rellena y muestra/oculta la lista de archivos que no se pudieron
        /// renombrar (resultados fallidos). Con una lista vacía se oculta todo.
        /// </summary>
        private void ShowResultErrors(QuickRenameResult[] failed)
        {
            ResultErrorsList.ItemsSource = failed;
            bool hasErrors = failed.Length > 0;
            ResultErrorsTitle.Visibility = hasErrors ? Visibility.Visible : Visibility.Collapsed;
            ResultErrorsList.Visibility = hasErrors ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>
        /// Rellena y muestra/oculta la lista de archivos renombrados con éxito
        /// (origen → nuevo). Muestra hasta 20 y resume el resto en una línea,
        /// para que un apply limpio también deje constancia visible.
        /// </summary>
        private void ShowResultSuccess(QuickRenameResult[] succeeded, int totalChanged)
        {
            const int MaxShown = 20;
            var shown = succeeded.Take(MaxShown).ToArray();
            ResultSuccessList.ItemsSource = shown;
            bool has = shown.Length > 0;
            ResultSuccessTitle.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            ResultSuccessList.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            int hidden = totalChanged - shown.Length;
            ResultSuccessMore.Text = hidden > 0 ? $"…y {hidden} más." : "";
            ResultSuccessMore.Visibility = hidden > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>
        /// "Limpiar": vuelve la página a su estado inicial tras el renombrado.
        /// Limpia el origen, la lista editable y el resultado.
        /// </summary>
        private void CleanButton_Click(object sender, RoutedEventArgs e)
        {
            ResetAll();
        }

        private void ResetAll()
        {
            if (_isProcessing) return;

            Source.Reset();
            ClearItems();
            ShowResultErrors([]);
            ShowResultSuccess([], 0);

            ResultSection.Visibility = Visibility.Collapsed;
            CompleteBadge.Visibility = Visibility.Collapsed;

            UpdateUI();
        }

        /// <summary>
        /// "Recargar": vuelve a leer del disco los archivos cargados, sin
        /// perder la carpeta de origen. Conserva las ediciones pendientes cuyo
        /// archivo no cambió por fuera y suelta las filas cuyo archivo ya no
        /// existe (renombrado/borrado externo). No toca la sección de resultados.
        /// </summary>
        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isProcessing || _items.Count == 0) return;

            var snapshot = _items.Select(i => new
            {
                i.OriginalPath,
                i.CurrentName,
                i.OriginalName,
                i.LoadedName
            }).ToArray();

            foreach (var item in _items)
                item.PropertyChanged -= Item_PropertyChanged;
            _items.Clear();
            _undoStack.Clear();

            int missing = 0;
            foreach (var s in snapshot)
            {
                if (!File.Exists(s.OriginalPath)) { missing++; continue; }

                var diskName = Path.GetFileName(s.OriginalPath);
                var item = new QuickRenameItem
                {
                    OriginalPath = s.OriginalPath,
                    LoadedName = s.LoadedName,
                    OriginalName = diskName,
                    CurrentName = diskName
                };

                // Conserva la edición pendiente solo si el disco no cambió por fuera.
                if (!string.Equals(s.CurrentName, s.OriginalName, StringComparison.Ordinal) &&
                    string.Equals(s.OriginalName, diskName, StringComparison.Ordinal))
                    item.CurrentName = s.CurrentName;

                item.PropertyChanged += Item_PropertyChanged;
                _items.Add(item);
            }

            FileCountText.Text = missing > 0
                ? $"{_items.Count} archivo(s) .mp3/.wav ({missing} ya no existen en disco)"
                : $"{_items.Count} archivo(s) .mp3/.wav encontrado(s)";
            FileCountText.Visibility = Visibility.Visible;
            ListSection.Visibility = _items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateUI();
        }
    }
}