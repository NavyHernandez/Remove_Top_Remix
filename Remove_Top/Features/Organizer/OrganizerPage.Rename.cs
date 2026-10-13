using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System;
using System.IO;

namespace Remove_Top.Features.Organizer
{
    // Parcial de renombrado: clic derecho en una canción → "Renombrar" →
    // popup (velo + tarjeta con rebote, mismo patrón que Descargas/Cuenta)
    // donde se edita el nombre y se guarda directo en disco (File.Move con
    // fix solo-de-case para exFAT/FAT). El historial de movimientos se
    // actualiza para que el "deshacer" siga encontrando el archivo.
    public sealed partial class OrganizerPage
    {
        // Canción que se está renombrando (null con el popup cerrado).
        private SongItem? _renameTarget;

        // ================================================================
        // MENÚ DE CLIC DERECHO + POPUP DE RENOMBRADO
        // ================================================================

        /// <summary>Clic derecho en una fila: menú nativo con "Renombrar".</summary>
        private void SongList_ItemRightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            if (_isBusy) return;
            if (e.OriginalSource is not DependencyObject dep) return;

            // El RightTapped llega del TextBlock/Button interno de la fila:
            // sube por la visual tree hasta encontrar el DataContext SongItem.
            var item = FindSongItem(dep);
            if (item == null) return;
            e.Handled = true;

            var flyout = new MenuFlyout();
            var rename = new MenuFlyoutItem { Text = "Renombrar" };
            rename.Click += (_, _) => ShowRenamePopup(item);
            flyout.Items.Add(rename);
            flyout.ShowAt(dep as FrameworkElement ?? sender as FrameworkElement);
        }

        /// <summary>Busca el SongItem más cercano subiendo por la visual tree.</summary>
        private static SongItem? FindSongItem(DependencyObject? node)
        {
            for (int depth = 0; node != null && depth < 12; depth++, node = VisualTreeHelper.GetParent(node))
            {
                if (node is FrameworkElement fe && fe.DataContext is SongItem item)
                    return item;
            }
            return null;
        }

        /// <summary>Abre el popup de renombrado con el nombre actual (sin extensión).</summary>
        private void ShowRenamePopup(SongItem item)
        {
            if (_isBusy) return;

            _renameTarget = item;
            RenameNameBox.Text = Path.GetFileNameWithoutExtension(item.FileName);
            RenameExtText.Text = Path.GetExtension(item.FileName);
            RenameErrorText.Text = "";

            RenamePopupOverlay.Visibility = Visibility.Visible;
            RenamePopupShowStoryboard.Begin();
            RenameNameBox.Focus(FocusState.Programmatic);
            RenameNameBox.SelectAll();
        }

        /// <summary>Cierra el popup (velo, Cancelar o Escape).</summary>
        private void HideRenamePopup()
        {
            RenamePopupOverlay.Visibility = Visibility.Collapsed;
            _renameTarget = null;
        }

        private void RenamePopupOverlay_Tapped(object sender, TappedRoutedEventArgs e) =>
            HideRenamePopup();

        /// <summary>Traga el Tapped del interior de la tarjeta: solo el velo cierra.</summary>
        private void RenamePopupCard_Tapped(object sender, TappedRoutedEventArgs e) =>
            e.Handled = true;

        private void RenameCancelButton_Click(object sender, RoutedEventArgs e) =>
            HideRenamePopup();

        /// <summary>Enter en la caja = guardar; Escape = cancelar.</summary>
        private void RenameNameBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                e.Handled = true;
                RenameSaveButton_Click(RenameSaveButton, new RoutedEventArgs());
            }
            else if (e.Key == Windows.System.VirtualKey.Escape)
            {
                e.Handled = true;
                HideRenamePopup();
            }
        }

        /// <summary>Guarda el nuevo nombre directamente en disco (solo si cambió).</summary>
        private async void RenameSaveButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy || _renameTarget == null) return;
            var item = _renameTarget;

            string newName = RenameNameBox.Text?.Trim() ?? "";
            string ext = RenameExtText.Text;
            if (newName.Length == 0)
            {
                RenameErrorText.Text = "El nombre no puede quedar vacío.";
                return;
            }
            if (newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                RenameErrorText.Text = "El nombre contiene caracteres no permitidos en Windows.";
                return;
            }

            int idx = FindSongIndex(item.FilePath);
            if (idx < 0)
            {
                HideRenamePopup();
                ShowStatus(InfoBarSeverity.Warning, "Canción no disponible",
                    "La canción ya no está en la lista.");
                return;
            }

            string oldPath = _songs[idx];
            string fullName = newName + ext;

            // Sin cambio de nombre (ni de case): solo cierra el popup.
            if (string.Equals(Path.GetFileName(oldPath), fullName, StringComparison.Ordinal))
            {
                HideRenamePopup();
                return;
            }

            var ct = GetToken();
            _isBusy = true;
            RenameSaveButton.IsEnabled = false;
            try
            {
                // Libera el archivo si estaba sonando (evita IOException por bloqueo).
                if (string.Equals(PlayerBar.CurrentPath, oldPath, StringComparison.OrdinalIgnoreCase))
                {
                    PlayerBar.StopAndClose();
                    _playingPath = "";
                }

                var result = await _service.RenameAsync(oldPath, fullName, ct);
                if (!result.Success)
                {
                    RenameErrorText.Text = result.Error ?? "No se pudo renombrar.";
                    return;
                }

                string newPath = result.NewPath!;
                _songs[idx] = newPath;
                _journal.RenameFile(oldPath, newPath);
                PlayerBar.SyncPlaylist(_songs);
                RebuildPageItems();

                HideRenamePopup();
                ShowStatus(InfoBarSeverity.Success, "Canción renombrada",
                    "El nuevo nombre ya está en el archivo.", "\uE8AC");
            }
            catch (OperationCanceledException) { HideRenamePopup(); }
            finally
            {
                _isBusy = false;
                RenameSaveButton.IsEnabled = true;
                UpdateUi();
            }
        }
    }
}
