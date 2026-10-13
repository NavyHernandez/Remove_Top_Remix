using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Remove_Top.Helpers;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;

namespace Remove_Top.Features.Organizer
{
    // Parcial de slots: arrastre canción → carpeta destino, asignación de
    // carpetas (clic/picker), limpieza y menú de historial con deshacer.
    public sealed partial class OrganizerPage
    {
        // ================================================================
        // MOVER CANCIÓN → SLOT (ARRASTRE)
        // ================================================================

        private void Slot_DragOver(object sender, DragEventArgs e)
        {
            if (sender is not FrameworkElement { DataContext: FolderSlot slot }) return;
            if (slot.IsEmpty || _isBusy)
            {
                slot.IsDragOver = false;
                return;
            }
            if (!e.DataView.Contains(StandardDataFormats.Text))
            {
                slot.IsDragOver = false;
                return;
            }

            slot.IsDragOver = true;
            e.AcceptedOperation = DataPackageOperation.Move;
            e.DragUIOverride.Caption = $"Mover a {slot.DisplayName}";
            e.DragUIOverride.IsCaptionVisible = true;
        }

        private void Slot_DragLeave(object sender, DragEventArgs e)
        {
            if (sender is not FrameworkElement { DataContext: FolderSlot slot }) return;
            slot.IsDragOver = false;
        }

        private async void Slot_Drop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            if (sender is not FrameworkElement { DataContext: FolderSlot slot }) return;
            slot.IsDragOver = false;
            if (slot.IsEmpty || _isBusy) return;
            if (!e.DataView.Contains(StandardDataFormats.Text)) return;

            string path = await e.DataView.GetTextAsync();
            if (!string.IsNullOrWhiteSpace(path))
                await MoveToSlotAsync(slot, path);
        }

        /// <summary>Apaga el resaltado de todos los slots (al soltar, al empezar
        /// un arrastre nuevo o al salir de la página).</summary>
        private void ClearDragHighlights()
        {
            foreach (var slot in _slots) slot.IsDragOver = false;
        }

        /// <summary>Mueve la canción al slot, registra el deshacer y la quita de la lista.</summary>
        private async Task MoveToSlotAsync(FolderSlot slot, string droppedPath)
        {
            if (_isBusy || slot.IsEmpty) return;
            string dest = slot.FolderPath!;

            int idx = FindSongIndex(droppedPath);
            if (idx < 0)
            {
                ShowStatus(InfoBarSeverity.Warning, "Canción no disponible",
                    "Solo se mueven canciones de la lista actual.");
                return;
            }
            string path = _songs[idx];
            string originDir = Path.GetDirectoryName(path)?.TrimEnd('\\', '/') ?? "";
            if (string.Equals(originDir, dest.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
            {
                ShowStatus(InfoBarSeverity.Informational, "Ya está ahí", "La canción ya está en esa carpeta.");
                return;
            }

            var ct = GetToken();
            _isBusy = true;
            try
            {
                if (string.Equals(PlayerBar.CurrentPath, path, StringComparison.OrdinalIgnoreCase))
                {
                    PlayerBar.StopAndClose();
                    _playingPath = "";
                }

                var result = await _service.MoveAsync(path, dest, ct);
                if (!result.Success)
                {
                    ShowStatus(InfoBarSeverity.Error, "No se pudo mover", result.Error);
                    return;
                }

                _journal.Record(slot.Index, new MoveRecord(
                    OriginPath: path,
                    CurrentPath: Path.Combine(dest, Path.GetFileName(path)),
                    OriginIndex: idx,
                    MovedAt: DateTime.Now));

                _songs.RemoveAt(idx);
                PlayerBar.SyncPlaylist(_songs);
                _page = SongPager.ClampPage(_page, _songs.Count, PageSize);
                RebuildPageItems();
                ShowStatus(InfoBarSeverity.Success, "Canción movida",
                    "Se movió a la carpeta destino.", "\uE8DE");
            }
            catch (OperationCanceledException) { /* unload de la página */ }
            finally
            {
                _isBusy = false;
                UpdateUi();
            }
        }

        // ================================================================
        // SLOTS: ASIGNAR / QUITAR / LIMPIAR
        // ================================================================

        private void InitSlots()
        {
            var saved = FolderSlotsStore.Load();
            _slots.Clear();
            for (int i = 0; i < AppLimits.OrganizerMaxFolderSlots; i++)
                _slots.Add(new FolderSlot { Index = i, FolderPath = i < saved.Count ? saved[i] : null });
            SlotsItemsControl.ItemsSource = _slots;
        }

        private void SaveSlots() =>
            FolderSlotsStore.Save(_slots.Select(s => s.FolderPath).ToList());

        private async void Slot_Tapped(object sender, TappedRoutedEventArgs e)
        {
            if (_isBusy) return;
            if (sender is not FrameworkElement { DataContext: FolderSlot slot }) return;

            var folder = await PickFolderAsync();
            if (folder == null) return;

            slot.FolderPath = folder;
            SaveSlots();
            UpdateUi();
            e.Handled = true;
            ShowStatus(InfoBarSeverity.Success, "Carpeta asignada",
                string.IsNullOrEmpty(slot.DisplayName)
                    ? "El slot está listo."
                    : $"Destino: {slot.DisplayName}", "\uE8B7");
        }

        private static async Task<string?> PickFolderAsync()
        {
            var picker = new FolderPicker
            {
                ViewMode = PickerViewMode.List,
                SuggestedStartLocation = PickerLocationId.MusicLibrary
            };
            picker.FileTypeFilter.Add("*");

            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            var folder = await picker.PickSingleFolderAsync();
            return folder?.Path;
        }

        private void RemoveSlot_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement { DataContext: FolderSlot slot }) return;
            slot.FolderPath = null;
            _journal.ForgetSlot(slot.Index);
            SaveSlots();
            UpdateUi();
            ShowStatus(InfoBarSeverity.Informational, "Carpeta quitada", "Los archivos no se modificaron.");
        }

        private void ClearSlots_Click(object sender, RoutedEventArgs e)
        {
            foreach (var slot in _slots) slot.FolderPath = null;
            _journal.Clear();
            SaveSlots();
            UpdateUi();
            ShowStatus(InfoBarSeverity.Informational, "Carpetas limpiadas",
                "Solo se olvidaron las rutas; ningún archivo se movió.");
        }

        // ================================================================
        // HISTORIAL POR SLOT (CLIC DERECHO) + DESHACER
        // ================================================================

        private void Slot_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            if (sender is not FrameworkElement { DataContext: FolderSlot slot }) return;
            if (slot.IsEmpty) return;
            e.Handled = true;

            var flyout = new MenuFlyout();
            var entries = _journal.Entries(slot.Index);

            if (entries.Count == 0)
            {
                flyout.Items.Add(new MenuFlyoutItem { Text = "Sin movimientos en esta sesión", IsEnabled = false });
            }
            else
            {
                int shown = Math.Min(entries.Count, AppLimits.OrganizerHistoryVisibleEntries);
                for (int i = 0; i < shown; i++)
                {
                    var rec = entries[i];
                    var item = new MenuFlyoutItem { Text = $"↩ {Path.GetFileName(rec.OriginPath)}" };
                    item.Click += async (_, _) => await UndoRecordAsync(slot, rec);
                    flyout.Items.Add(item);
                }
                if (entries.Count > shown)
                    flyout.Items.Add(new MenuFlyoutItem { Text = $"…y {entries.Count - shown} más", IsEnabled = false });

                flyout.Items.Add(new MenuFlyoutSeparator());
                var last = new MenuFlyoutItem { Text = "Deshacer último movimiento" };
                var lastRec = entries[0];
                last.Click += async (_, _) => await UndoRecordAsync(slot, lastRec);
                flyout.Items.Add(last);
            }

            flyout.ShowAt(sender as FrameworkElement);
        }

        /// <summary>Devuelve la canción a su ubicación original y la reintegra a la lista.</summary>
        private async Task UndoRecordAsync(FolderSlot slot, MoveRecord record)
        {
            if (_isBusy) return;
            var ct = GetToken();

            if (!File.Exists(record.CurrentPath))
            {
                _journal.Remove(slot.Index, record);
                ShowStatus(InfoBarSeverity.Warning, "Movimiento obsoleto",
                    "La canción movida ya no está en la carpeta destino.");
                return;
            }

            _isBusy = true;
            try
            {
                var result = await _service.UndoMoveAsync(record, ct);
                if (!result.Success)
                {
                    ShowStatus(InfoBarSeverity.Error, "No se pudo deshacer", result.Error);
                    return;
                }

                _journal.Remove(slot.Index, record);

                int insertAt = Math.Clamp(record.OriginIndex, 0, _songs.Count);
                if (FindSongIndex(record.OriginPath) < 0)
                    _songs.Insert(insertAt, record.OriginPath);

                PlayerBar.SyncPlaylist(_songs);
                _page = SongPager.ClampPage(insertAt / PageSize, _songs.Count, PageSize);
                RebuildPageItems();
                ShowStatus(InfoBarSeverity.Success, "Movimiento deshecho",
                    "La canción volvió a su ubicación original.", "\uE7A7");
            }
            catch (OperationCanceledException) { /* unload de la página */ }
            finally
            {
                _isBusy = false;
                UpdateUi();
            }
        }

    }
}
