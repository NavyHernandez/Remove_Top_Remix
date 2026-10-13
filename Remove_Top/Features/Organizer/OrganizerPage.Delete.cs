using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.IO;
using System.Threading.Tasks;

namespace Remove_Top.Features.Organizer
{
    // Parcial de borrado de canciones: confirmación ligera en Flyout anclado
    // al ✕ de la fila («¿Borrar?» + Borrar/Cancelar) con cierre automático a
    // los 2 s (cancela por defecto, sin borrados accidentales), y el borrado
    // real en segundo plano (OrganizerService → Papelera de Windows).
    public sealed partial class OrganizerPage
    {
        private async void DeleteSong_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            if (sender is not FrameworkElement { DataContext: SongItem item }) return;
            ShowDeleteConfirmFlyout(sender as FrameworkElement, item);
        }

        /// <summary>
        /// Confirmación ligera en un Flyout anclado al ✕ de la fila: «¿Borrar?»
        /// con Borrar/Cancelar y cierre AUTOMÁTICO a los 2 s (cancela por
        /// defecto, sin borrados accidentales). Mucho más rápido que un diálogo
        /// modal y no bloquea la lista.
        /// </summary>
        private void ShowDeleteConfirmFlyout(FrameworkElement? target, SongItem item)
        {
            if (target == null) return;
            HideDeleteConfirmFlyout();

            var title = new TextBlock
            {
                Text = $"¿Borrar «{item.FileName}»?",
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 240
            };
            var hint = new TextBlock
            {
                Text = "Se envía a la Papelera de Windows.",
                FontSize = 11,
                Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            };

            var yesBtn = new Button
            {
                Content = "Borrar",
                Background = new SolidColorBrush(Destructive),
                Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
                Padding = new Thickness(12, 4, 12, 4),
                CornerRadius = new CornerRadius(4),
                FontSize = 12
            };
            yesBtn.Click += async (_, _) =>
            {
                HideDeleteConfirmFlyout();
                await DeleteSongAsync(item);
            };

            var noBtn = new Button
            {
                Content = "Cancelar",
                Padding = new Thickness(12, 4, 12, 4),
                CornerRadius = new CornerRadius(4),
                FontSize = 12
            };
            noBtn.Click += (_, _) => HideDeleteConfirmFlyout();

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            buttons.Children.Add(yesBtn);
            buttons.Children.Add(noBtn);

            var panel = new StackPanel { Spacing = 6 };
            panel.Children.Add(title);
            panel.Children.Add(hint);
            panel.Children.Add(buttons);

            var flyout = new Flyout
            {
                Content = new Border { Padding = new Thickness(4), Child = panel }
            };
            _deleteFlyout = flyout;

            _deleteConfirmTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _deleteConfirmTimer.Tick += DeleteConfirmTimer_Tick;
            _deleteConfirmTimer.Start();

            flyout.ShowAt(target);
        }

        /// <summary>Cierre automático a los 2 s = cancelar el borrado.</summary>
        private void DeleteConfirmTimer_Tick(object? sender, object e) =>
            HideDeleteConfirmFlyout();

        private void HideDeleteConfirmFlyout()
        {
            _deleteConfirmTimer?.Stop();
            _deleteConfirmTimer = null;
            _deleteFlyout?.Hide();
            _deleteFlyout = null;
        }

        /// <summary>Borrado real (hilo de fondo vía OrganizerService → Papelera).</summary>
        private async Task DeleteSongAsync(SongItem item)
        {
            if (_isBusy) return;
            int idx = FindSongIndex(item.FilePath);
            if (idx < 0) return;
            string path = _songs[idx];
            var ct = GetToken();

            // Libera el archivo si estaba sonando para poder enviarlo a la Papelera.
            if (string.Equals(PlayerBar.CurrentPath, path, StringComparison.OrdinalIgnoreCase))
            {
                PlayerBar.StopAndClose();
                _playingPath = "";
            }

            _isBusy = true;
            try
            {
                var result = await _service.DeleteAsync(path, ct);
                if (!result.Success)
                {
                    ShowStatus(InfoBarSeverity.Error, "No se pudo borrar", result.Error);
                    return;
                }
                _songs.RemoveAt(idx);
                PlayerBar.SyncPlaylist(_songs);
                _page = SongPager.ClampPage(_page, _songs.Count, PageSize);
                RebuildPageItems();
                ShowStatus(InfoBarSeverity.Success, "Canción a la Papelera",
                    "Se envió a la Papelera de Windows.", "\uE74D");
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
