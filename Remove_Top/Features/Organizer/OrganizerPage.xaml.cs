using FluentIcons.Common;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Remove_Top.Controls;
using Remove_Top.Helpers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;

namespace Remove_Top.Features.Organizer
{
    /// <summary>
    /// Página Organizar: Origen SIEMPRE arriba (FileSourceControl recursivo, tope
    /// AppLimits.OrganizerMaxFilesToScan; el hint de arrastre se oculta al cargar),
    /// reproductor AudioPlayerBar debajo
    /// (visible mientras haya canciones) y, a la derecha, el riel fijo de 300 px
    /// con 7 slots de carpetas destino en vertical (resaltado rosa al arrastrar
    /// encima). Canciones a la izquierda: paginadas de 10, clic en fila reproduce,
    /// ✕ envía a la Papelera, arrastre a un slot = mover con historial de sesión
    /// y deshacer. Solo se persisten las carpetas.
    /// </summary>
    public sealed partial class OrganizerPage : Page
    {
        private static readonly Windows.UI.Color Accent = Windows.UI.Color.FromArgb(0xFF, 0xE8, 0x43, 0x93);
        private static readonly Windows.UI.Color Destructive = Windows.UI.Color.FromArgb(0xFF, 0xE7, 0x4C, 0x3C);

        private readonly OrganizerService _service = new();
        private readonly MoveJournal _journal = new();
        private readonly List<FolderSlot> _slots = [];
        private readonly List<string> _songs = [];

        private CancellationTokenSource _cts = new();
        private int _page;
        private bool _isBusy;
        private string _playingPath = "";

        // Confirmación de borrado en Flyout (se cierra sola a los 2 s).
        private Flyout? _deleteFlyout;
        private DispatcherTimer? _deleteConfirmTimer;

        // Popup de estado (TeachingTip): se cierra solo a los 2 s.
        private readonly DispatcherTimer _statusTimer;

        private int PageSize => AppLimits.OrganizerPageSize;

        public OrganizerPage()
        {
            InitializeComponent();

            PageTitleText.Text = AppLimits.OrganizerPageTitle;
            PageSubtitleText.Text = AppLimits.OrganizerPageSubtitle;
            BrandText.Text = AppLimits.AppName;
            ClearSlotsButton.Content = UiHelpers.Content(Icon.Broom, "Limpiar todas", semibold: false, foreground: ClearSlotsButton.Foreground);

            PlayerBar.SetAccentColor(Accent);
            PlayerBar.TrackIndexChanged += PlayerBar_TrackIndexChanged;
            PlayerBar.PlaybackStateChanged += PlayerBar_PlaybackStateChanged;

            _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _statusTimer.Tick += StatusTimer_Tick;
            StatusTip.PreferredPlacement = TeachingTipPlacementMode.TopRight;

            Source.FileFilter = OrganizerService.IsSupportedFile;
            Source.PickerExtensions = OrganizerService.SupportedExtensions;
            Source.MaxFiles = AppLimits.OrganizerMaxFilesToScan;

            InitSlots();
            RebuildSongsFromSource();
        }

        // ================================================================
        // ESTADO DE LA PÁGINA (lista, paginación, contadores)
        // ================================================================

        /// <summary>Reconstruye la lista desde el origen y resetea la reproducción.</summary>
        private void RebuildSongsFromSource()
        {
            PlayerBar.StopAndClose();
            _playingPath = "";

            _songs.Clear();
            if (Source.HasFiles)
                _songs.AddRange(Source.Files.OrderBy(f => f, StringComparer.OrdinalIgnoreCase));

            PlayerBar.SyncPlaylist(_songs);
            _page = 0;
            RebuildPageItems();
            UpdateUi();
        }

        /// <summary>Rellena la página actual del ListView y refresca contadores/estado vacío/selección.</summary>
        private void RebuildPageItems()
        {
            int total = _songs.Count;
            _page = SongPager.ClampPage(_page, total, PageSize);
            int start = SongPager.PageStart(_page, PageSize);
            int visible = SongPager.VisibleCount(total, _page, PageSize);

            var items = new List<SongItem>(visible);
            for (int i = 0; i < visible; i++)
            {
                string path = _songs[start + i];
                items.Add(new SongItem
                {
                    FilePath = path,
                    FileName = Path.GetFileName(path),
                    DisplayIndex = start + i + 1,
                    IsPlaying = PlayerBar.IsPlaying && _playingPath.Length > 0 &&
                        string.Equals(path, _playingPath, StringComparison.OrdinalIgnoreCase)
                });
            }
            SongListView.ItemsSource = items;

            bool empty = total == 0;
            EmptyStatePanel.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            SongListView.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;

            // El reproductor se muestra mientras haya canciones (no solo al dar play).
            PlayerBar.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;

            SongsCountText.Text = empty
                ? (Source.HasFiles ? "Sin canciones" : "")
                : Source.Truncated
                    ? $"Mostrando {total} de {Source.TotalFound} · máx. {AppLimits.OrganizerMaxFilesToScan:N0}"
                    : $"{total} {(total == 1 ? "canción" : "canciones")}";

            int pages = Math.Max(1, SongPager.PageCount(total, PageSize));
            PageLabel.Text = $"Página {_page + 1} de {pages}";

            // Resalta (selecciona) la pista que está sonando si cae en esta página.
            SongListView.SelectedItem = _playingPath.Length == 0
                ? null
                : items.FirstOrDefault(it => string.Equals(it.FilePath, _playingPath, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Habilitación de paginación y de "Limpiar todas".</summary>
        private void UpdateUi()
        {
            int pages = SongPager.PageCount(_songs.Count, PageSize);
            PrevPageButton.IsEnabled = _page > 0;
            NextPageButton.IsEnabled = _page < pages - 1;
            ClearSlotsButton.IsEnabled = _slots.Any(s => !s.IsEmpty);
        }

        private void ShowStatus(InfoBarSeverity severity, string title, string? message = null, string? glyph = null)
        {
            // TeachingTip en WinUI 3 no tiene Severity/Icon: el tipo se distingue
            // con FontIconSource (glifos Segoe Fluent verificados por la doc de
            // Microsoft) + color de fondo/borde (los Setters del style se pisan
            // con el valor local, verificado en generic.xaml del SDK).
            var (bg, border) = severity switch
            {
                InfoBarSeverity.Success => (0xFF1E3A24u, 0xFF70AD47u),
                InfoBarSeverity.Warning => (0xFF3A2E1Au, 0xFFE67E22u),
                InfoBarSeverity.Error => (0xFF3A1E1Eu, 0xFFE74C3Cu),
                _ => (0xFF1E2A3Au, 0xFF5B9BD5u)
            };
            glyph ??= severity switch
            {
                InfoBarSeverity.Success => "\uE73E", // ✓ CheckMark
                InfoBarSeverity.Warning => "\uE7BA", // ⚠ Warning
                InfoBarSeverity.Error => "\uE711",   // ✕ Cancel
                _ => "\uE946"                          // ⓘ Info
            };
            StatusTip.Background = new SolidColorBrush(ColorFromArgb(bg));
            StatusTip.BorderBrush = new SolidColorBrush(ColorFromArgb(border));
            StatusTip.BorderThickness = new Thickness(2);
            StatusTip.IconSource = new FontIconSource { Glyph = glyph, FontSize = 14 };
            StatusTip.Title = title;
            StatusTip.Subtitle = message ?? "";
            StatusTip.IsOpen = true;

            _statusTimer.Stop();
            _statusTimer.Start();
        }

        private static Windows.UI.Color ColorFromArgb(uint argb) =>
            Windows.UI.Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

        private void StatusTimer_Tick(object? sender, object e)
        {
            _statusTimer.Stop();
            StatusTip.IsOpen = false;
        }

        private int FindSongIndex(string path) =>
            _songs.FindIndex(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));

        /// <summary>Token vigente (se renueva si la página se recargó tras un unload).</summary>
        private CancellationToken GetToken()
        {
            if (_cts.IsCancellationRequested) _cts = new CancellationTokenSource();
            return _cts.Token;
        }

        // ================================================================
        // ORIGEN Y ARRASTRE EXTERNO
        // ================================================================

        private void DropTarget_FilesDropped(object? sender, DropFilesEventArgs e)
        {
            if (_isBusy) return;
            Source.LoadSource(e.Paths);
        }

        private void DropTarget_DropFailed(object? sender, DropFailedEventArgs e)
        {
            if (_isBusy) return;
            Source.SetStatus(e.Reason);
        }

        private void Source_StateChanged(object? sender, EventArgs e)
        {
            if (_isBusy) return;
            RebuildSongsFromSource();
        }

        // ================================================================
        // LISTA: REPRODUCIR, BORRAR, PAGINAR, DRAG INTERNO
        // ================================================================

        private async void PlaySong_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            if (sender is not FrameworkElement { DataContext: SongItem item }) return;
            await PlaySongAsync(item);
        }

        /// <summary>Clic en cualquier parte de la fila = reproducir (IsItemClickEnabled).
        /// Con selección múltiple (Ctrl/Shift) solo se marca; no se reproduce.</summary>
        private async void SongList_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (_isBusy) return;
            if (SongListView.SelectedItems.Count > 1) return;
            if (e.ClickedItem is SongItem item)
                await PlaySongAsync(item);
        }

        /// <summary>Quita la canción de la lista de trabajo (el disco no se
        /// toca: sin Papelera, sin confirmación). Si era la pista sonando,
        /// SyncPlaylist detiene y libera el archivo.</summary>
        private void DismissSong_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            if (sender is not FrameworkElement { DataContext: SongItem item }) return;
            int idx = FindSongIndex(item.FilePath);
            if (idx < 0) return;

            bool wasPlaying = string.Equals(PlayerBar.CurrentPath, item.FilePath, StringComparison.OrdinalIgnoreCase);
            _songs.RemoveAt(idx);
            PlayerBar.SyncPlaylist(_songs);
            if (wasPlaying) _playingPath = "";
            _page = SongPager.ClampPage(_page, _songs.Count, PageSize);
            RebuildPageItems();
            UpdateUi();
        }

        /// <summary>Traga el Tapped de los botones internos (▶/✕/x): evita que
        /// burbujee al ItemClick de la fila o al Tapped del slot (doble disparo
        /// y picker al pulsar la "x"). El Click del propio botón sigue funcionando.</summary>
        private void InnerButton_Tapped(object sender, TappedRoutedEventArgs e) =>
            e.Handled = true;

        /// <summary>Reproduce la canción sin mover la vista (el usuario sigue
        /// en la lista para organizar o borrar).</summary>
        private async Task PlaySongAsync(SongItem item)
        {
            int idx = FindSongIndex(item.FilePath);
            if (idx < 0) return;

            // Clic en la fila que YA está sonando = pausar/reanudar (toggle del
            // icono de la fila). Otra fila (o bar detenido) carga y reproduce.
            if (idx == PlayerBar.CurrentIndex && PlayerBar.TogglePlayPause())
                return;

            try
            {
                await PlayerBar.PlayAtAsync(idx);
            }
            catch (Exception ex)
            {
                App.Log("Organizer.Play", $"{item.FilePath} :: {ex.Message}");
                ShowStatus(InfoBarSeverity.Error, "No se pudo reproducir", "El archivo no se pudo leer.");
            }
        }

        private void PrevPage_Click(object sender, RoutedEventArgs e)
        {
            if (_page <= 0) return;
            _page--;
            RebuildPageItems();
            UpdateUi();
        }

        private void NextPage_Click(object sender, RoutedEventArgs e)
        {
            if (_page >= SongPager.PageCount(_songs.Count, PageSize) - 1) return;
            _page++;
            RebuildPageItems();
            UpdateUi();
        }

        /// <summary>Arrastre interno: comparte las rutas arrastradas como texto,
        /// una por línea. Con selección múltiple se arrastran todas y se mueven
        /// juntas en el slot.</summary>
        private void List_DragItemsStarting(object sender, DragItemsStartingEventArgs e)
        {
            ClearDragHighlights();
            var paths = e.Items.OfType<SongItem>()
                .Select(i => i.FilePath)
                .Where(p => !string.IsNullOrEmpty(p))
                .ToList();
            if (paths.Count == 0)
            {
                e.Cancel = true;
                return;
            }
            e.Data.SetText(string.Join("\n", paths));
            e.Data.RequestedOperation = DataPackageOperation.Move;
        }

        /// <summary>Cambia de pista el bar (manual o automático). Si la nueva
        /// pista cae en OTRA página repagina (ItemsSource nuevo); si está en la
        /// MISMA página solo se actualiza en vivo el icono/sin reemplazar
        /// ItemsSource — reemplazarlo hace que WinUI recree los contenedores de
        /// la lista y se vea un "salto"/parpadeo en cada avance de pista.</summary>
        private void PlayerBar_TrackIndexChanged(int index)
        {
            _playingPath = PlayerBar.CurrentPath;
            int page = SongPager.ClampPage(index / PageSize, _songs.Count, PageSize);
            if (page != _page)
            {
                _page = page;
                RebuildPageItems();
            }
            else
            {
                RefreshPlayingUi();
            }
            UpdateUi();
        }

        /// <summary>Pausa/reanuda el bar: solo cambia el icono de la fila
        /// (ItemsSource intacto, sin salto de lista).</summary>
        private void PlayerBar_PlaybackStateChanged() => RefreshPlayingUi();

        /// <summary>Marca/desmarca IsPlaying de la página visible (ícono Play o
        /// Pausa) y reselecciona la pista actual, SIN tocar el ItemsSource.</summary>
        private void RefreshPlayingUi()
        {
            if (SongListView.ItemsSource is not List<SongItem> items) return;

            bool playing = PlayerBar.IsPlaying;
            foreach (var it in items)
                it.IsPlaying = playing && _playingPath.Length > 0 &&
                    string.Equals(it.FilePath, _playingPath, StringComparison.OrdinalIgnoreCase);

            SongListView.SelectedItem = _playingPath.Length == 0
                ? null
                : items.FirstOrDefault(it => string.Equals(it.FilePath, _playingPath, StringComparison.OrdinalIgnoreCase));
        }

        // ================================================================
        // CICLO DE VIDA
        // ================================================================

        private void Page_Unloaded(object sender, RoutedEventArgs e)
        {
            _cts.Cancel();
            HideDeleteConfirmFlyout();
            PlayerBar.StopAndClose();
            ClearDragHighlights();
            _statusTimer.Stop();
            StatusTip.IsOpen = false;
        }
    }
}
