using FluentIcons.Common;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Remove_Top.Helpers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Remove_Top.Features.AudioPreview
{
    /// <summary>
    /// Barra de reproductor reutilizable construida sobre
    /// <see cref="AudioPreviewPlayer"/>:
    ///
    ///   - Transporte Anterior / Reproducir-Pausar / Detener / Siguiente.
    ///   - Avanzo automático al terminar una pista (siguiente de la playlist).
    ///   - Barra de tiempo deslizable + reloj + volumen (0..1).
    ///   - Sin forma de onda: reproduce en cuanto carga el archivo
    ///     (sin decodificar picos previos, que ralentizaba el arranque).
    ///
    /// La playlist la inyecta el consumidor con <see cref="SyncPlaylist"/>
    /// (una lista de rutas en el MISMO orden que su lista principal); al
    /// cambiar de pista se avisa con <see cref="TrackIndexChanged"/> y al
    /// llegar al final de la playlist con <see cref="PlaylistFinished"/>.
    /// Un solo control = una sola instancia de audio en toda la app.
    /// </summary>
    public sealed partial class AudioPlayerBar : UserControl
    {
        private readonly AudioPreviewPlayer _player = new();
        private readonly DispatcherTimer _timer;

        /// <summary>Serializa las cargas para que dos PlayAtAsync no pisen el lector.</summary>
        private readonly SemaphoreSlim _loadGate = new(1, 1);

        private List<string> _playlist = [];
        private int _index = -1;
        private bool _updatingUi;
        private bool _isScrubbing;

        /// <summary>Se dispara cuando la pista en reproducción cambia de índice (para resaltarla en la lista).</summary>
        public event Action<int>? TrackIndexChanged;

        /// <summary>Se dispara cuando termina la última pista de la playlist.</summary>
        public event Action? PlaylistFinished;

        /// <summary>Se dispara cuando cambia el estado reproducir/pausa (para el icono de la fila en la lista).</summary>
        public event Action? PlaybackStateChanged;

        /// <summary>Último estado "sonando" publicado (para disparar PlaybackStateChanged solo al cambiar).</summary>
        private bool _lastPlaying;

        /// <summary>Ruta de la pista actual (vacío si no hay ninguna).</summary>
        public string CurrentPath =>
            _index >= 0 && _index < _playlist.Count ? _playlist[_index] : "";

        /// <summary>Índice actual dentro de la playlist (-1 si no hay).</summary>
        public int CurrentIndex => _index;

        /// <summary>True si hay playlist cargada.</summary>
        public bool HasPlaylist => _playlist.Count > 0;

        /// <summary>True si la pista actual está sonando.</summary>
        public bool IsPlaying => _player.State == AudioPreviewState.Playing;

        /// <summary>Volumen de salida 0.0..1.0.</summary>
        public double Volume
        {
            get => VolumeSlider.Value;
            set
            {
                _updatingUi = true;
                VolumeSlider.Value = Math.Clamp(value, 0, 1);
                _updatingUi = false;
                _player.Volume = VolumeSlider.Value;
            }
        }

        public AudioPlayerBar()
        {
            InitializeComponent();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _timer.Tick += Timer_Tick;
            _player.PlaybackEnded += Player_PlaybackEnded;

            // Arrastre del seek: mientras se arrastra solo se mueve el reloj;
            // el seek real se hace UNA vez al soltar (ver FinishScrub).
            SeekSlider.PointerPressed += SeekSlider_PointerPressed;
            SeekSlider.PointerReleased += SeekSlider_PointerReleased;
            SeekSlider.PointerCaptureLost += SeekSlider_PointerCaptureLost;

            PrevButton.Content = UiHelpers.Icon(Icon.ArrowPrevious, foreground: PrevButton.Foreground);
            StopButton.Content = UiHelpers.Icon(Icon.Stop, foreground: StopButton.Foreground);
            NextButton.Content = UiHelpers.Icon(Icon.ArrowNext, foreground: NextButton.Foreground);
            UpdateUi();
        }

        /// <summary>Acento de la feature (ya no pinta iconos; se mantiene por compatibilidad).</summary>
        public void SetAccentColor(Windows.UI.Color color)
        {
        }

        /// <summary>
        /// Sincroniza la playlist interna con la lista principal del
        /// consumidor. Si la pista actual sigue en la lista se conserva (y
        /// sigue sonando); si fue eliminada/movida, se detiene y libera el
        /// archivo. Si la lista queda vacía, cierra el reproductor.
        /// </summary>
        public void SyncPlaylist(IReadOnlyList<string> paths)
        {
            string current = CurrentPath;
            _playlist = new List<string>(paths);

            if (_playlist.Count == 0)
            {
                StopAndClose();
                _index = -1;
            }
            else if (current.Length == 0)
            {
                _index = Math.Clamp(_index, 0, _playlist.Count - 1);
            }
            else
            {
                int idx = FindIndex(current);
                if (idx >= 0)
                {
                    _index = idx;
                }
                else
                {
                    // La pista actual ya no existe en la lista: libera el archivo.
                    StopAndClose();
                    _index = Math.Clamp(_index, 0, _playlist.Count - 1);
                }
            }

            UpdateUi();
        }

        /// <summary>Carga y reproduce la pista de la playlist en el índice dado.
        /// Reproduce en cuanto el archivo se carga: sin decodificar picos de onda.</summary>
        public async Task<bool> PlayAtAsync(int index)
        {
            if (index < 0 || index >= _playlist.Count) return false;

            _index = index;
            string path = _playlist[index];
            TrackNameText.Text = Path.GetFileName(path);
            TrackHintText.Text = "Cargando…";
            TimeText.Text = "0:00 / 0:00";
            UpdateUi();

            await _loadGate.WaitAsync();
            try
            {
                // Si mientras esperaba se cambió de pista, esta carga quedó vieja.
                if (index != _index || !string.Equals(path, CurrentPath, StringComparison.OrdinalIgnoreCase))
                    return false;

                bool loaded = await _player.LoadAsync(path);
                if (!loaded)
                {
                    TrackHintText.Text = "No se pudo leer el archivo.";
                    UpdateUi();
                    return false;
                }

                UpdateSeekRange();
                TrackHintText.Text = "";
                _player.Play();
                _timer.Start();
                UpdateUi();
                TrackIndexChanged?.Invoke(_index);
                return true;
            }
            finally
            {
                _loadGate.Release();
            }
        }

        /// <summary>Pista anterior; si se lleva más de 3 s reproduciendo, reinicia la actual.</summary>
        public async Task PrevAsync()
        {
            if (_playlist.Count == 0) return;
            if (_player.IsLoaded && _player.Position > TimeSpan.FromSeconds(3))
            {
                SeekTo(TimeSpan.Zero);
                return;
            }
            if (_index > 0) await PlayAtAsync(_index - 1);
        }

        /// <summary>Siguiente pista de la playlist (si la hay).</summary>
        public async Task NextAsync()
        {
            if (_index >= 0 && _index < _playlist.Count - 1)
                await PlayAtAsync(_index + 1);
        }

        /// <summary>Detiene, cierra y libera el archivo (para poder borrarlo/moverlo).</summary>
        public void StopAndClose()
        {
            _timer.Stop();
            _player.Stop();
            _player.Close();
            TrackNameText.Text = "";
            TrackHintText.Text = "";
            TimeText.Text = "0:00 / 0:00";
            _updatingUi = true;
            SeekSlider.Maximum = 1;
            SeekSlider.Value = 0;
            _updatingUi = false;
            UpdateUi();
        }

        // ================================================================
        // TRANSPORTE
        // ================================================================

        private void PlayPause_Click(object sender, RoutedEventArgs e) => TogglePlayPause();

        /// <summary>
        /// Alterna reproducir/pausa de la pista cargada. Devuelve false si no
        /// hay archivo cargado (el consumidor puede cargarlo entonces con PlayAtAsync).
        /// </summary>
        public bool TogglePlayPause()
        {
            if (!_player.IsLoaded) return false;
            if (_player.State == AudioPreviewState.Playing)
            {
                _player.Pause();
                _timer.Stop();
            }
            else
            {
                _player.Play();
                _timer.Start();
            }
            UpdateUi();
            return true;
        }

        private void Stop_Click(object sender, RoutedEventArgs e)
        {
            if (!_player.IsLoaded) return;
            _player.Stop();
            _timer.Stop();
            SeekTo(TimeSpan.Zero);
            UpdateUi(); // refresca icono Play/Pausa de la barra y de la fila
        }

        private async void Prev_Click(object sender, RoutedEventArgs e) => await PrevAsync();

        private async void Next_Click(object sender, RoutedEventArgs e) => await NextAsync();

        // ================================================================
        // SEEK / VOLUMEN
        // ================================================================

        private void SeekSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
        {
            if (_updatingUi) return;

            // Arrastre del pulgar: solo se previsualiza el reloj (barato). El
            // seek real se hace UNA vez al soltar → el arrastre se siente
            // instantáneo y no se martillan seeks de Media Foundation decenas
            // de veces por segundo en el hilo UI.
            if (_isScrubbing)
            {
                TimeText.Text = $"{FormatTs(TimeSpan.FromSeconds(SeekSlider.Value))} / {FormatTs(_player.Duration)}";
                return;
            }

            if (!_player.IsLoaded) return;
            SeekTo(TimeSpan.FromSeconds(SeekSlider.Value));
        }

        private void SeekSlider_PointerPressed(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e) =>
            _isScrubbing = true;

        private void SeekSlider_PointerReleased(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e) =>
            FinishScrub();

        private void SeekSlider_PointerCaptureLost(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e) =>
            FinishScrub();

        /// <summary>Al soltar el pulgar (o perder el puntero): UN seek real a
        /// la posición elegida. Clic en la barra = pressed+released = 1 seek.</summary>
        private void FinishScrub()
        {
            if (!_isScrubbing) return;
            _isScrubbing = false;
            if (!_player.IsLoaded) return;
            SeekTo(TimeSpan.FromSeconds(SeekSlider.Value));
        }

        private void VolumeSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
        {
            if (_updatingUi) return;
            _player.Volume = VolumeSlider.Value;
        }

        /// <summary>Mueve la posición y refresca barra/reloj.</summary>
        private void SeekTo(TimeSpan position)
        {
            _player.Seek(position);
            RefreshClock();
        }

        /// <summary>Actualiza barra deslizable y reloj desde el estado real del player.</summary>
        private void RefreshClock()
        {
            _updatingUi = true;
            double duration = Math.Max(1, _player.Duration.TotalSeconds);
            if (Math.Abs(SeekSlider.Maximum - duration) > 0.01) SeekSlider.Maximum = duration;
            SeekSlider.Value = Math.Min(_player.Position.TotalSeconds, duration);
            _updatingUi = false;
            TimeText.Text = $"{FormatTs(_player.Position)} / {FormatTs(_player.Duration)}";
        }

        private void UpdateSeekRange()
        {
            _updatingUi = true;
            SeekSlider.Maximum = Math.Max(1, _player.Duration.TotalSeconds);
            SeekSlider.Value = 0;
            _updatingUi = false;
            TimeText.Text = $"0:00 / {FormatTs(_player.Duration)}";
        }

        private void Timer_Tick(object? sender, object e)
        {
            if (!_player.IsLoaded) return;
            RefreshClock();
        }

        /// <summary>
        /// Fin de la pista (evento desde hilo de audio → se encola en la UI):
        /// avanza a la siguiente o, si era la última, vuelve al inicio y
        /// avisa con PlaylistFinished.
        /// </summary>
        private void Player_PlaybackEnded()
        {
            DispatcherQueue.TryEnqueue(async () =>
            {
                try
                {
                    if (_index >= 0 && _index < _playlist.Count - 1)
                    {
                        await PlayAtAsync(_index + 1);
                    }
                    else
                    {
                        _timer.Stop();
                        _player.Seek(TimeSpan.Zero);
                        UpdateSeekRange();
                        UpdateUi();
                        PlaylistFinished?.Invoke();
                    }
                }
                catch (Exception ex)
                {
                    App.Log("AudioPlayerBar.PlaybackEnded", ex.Message);
                }
            });
        }

        // ================================================================
        // ESTADO
        // ================================================================

        /// <summary>Actualiza habilitación de botones e icono de play/pausa.</summary>
        private void UpdateUi()
        {
            bool loaded = _player.IsLoaded;
            bool playing = _player.State == AudioPreviewState.Playing;

            PlayPauseButton.IsEnabled = loaded;
            StopButton.IsEnabled = loaded;
            SeekSlider.IsEnabled = loaded;
            PrevButton.IsEnabled = _playlist.Count > 0;
            NextButton.IsEnabled = _playlist.Count > 0 && _index < _playlist.Count - 1;

            PlayPauseIcon.Icon = playing ? Icon.Pause : Icon.Play;

            // Avisa solo cuando el estado real reproducir/pausa CAMBIA (barato:
            // UpdateUi no se llama en cada tick del timer, que solo refresca reloj).
            if (playing != _lastPlaying)
            {
                _lastPlaying = playing;
                PlaybackStateChanged?.Invoke();
            }
        }

        private int FindIndex(string path) =>
            _playlist.FindIndex(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));

        private static string FormatTs(TimeSpan value) =>
            value.TotalHours >= 1
                ? value.ToString(@"h\:mm\:ss")
                : value.ToString(@"m\:ss");
    }
}
