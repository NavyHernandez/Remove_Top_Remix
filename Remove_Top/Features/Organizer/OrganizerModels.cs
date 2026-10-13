using Microsoft.UI.Xaml;
using System;
using System.ComponentModel;
using System.IO;

namespace Remove_Top.Features.Organizer
{
    /// <summary>
    /// Una canción de la lista paginada del Organizador. Nombre e índice
    /// son estables; <see cref="IsPlaying"/> cambia en vivo (icono Play/Pausa
    /// de la fila) sin que la página tenga que reemplazar el ItemsSource.
    /// </summary>
    public sealed class SongItem : INotifyPropertyChanged
    {
        private bool _isPlaying;

        /// <summary>Ruta completa del archivo en disco.</summary>
        public string FilePath { get; init; } = "";

        /// <summary>Nombre del archivo (con extensión) para la fila.</summary>
        public string FileName { get; init; } = "";

        /// <summary>Posición absoluta 1-based en la lista completa (para mostrar el número de fila).</summary>
        public int DisplayIndex { get; init; }

        /// <summary>True si esta fila es la pista sonando (icono de la fila: Pausa en vez de Play).</summary>
        public bool IsPlaying
        {
            get => _isPlaying;
            set
            {
                if (_isPlaying == value) return;
                _isPlaying = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsPlaying)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PlayIconVisibility)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PauseIconVisibility)));
            }
        }

        // Visibilidades de los dos iconos superpuestos del botón (sin convertidores):
        public Visibility PlayIconVisibility => _isPlaying ? Visibility.Collapsed : Visibility.Visible;
        public Visibility PauseIconVisibility => _isPlaying ? Visibility.Visible : Visibility.Collapsed;

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    /// <summary>
    /// Registro de un movimiento de una canción a una carpeta destino.
    /// Es la unidad de deshacer: <see cref="OriginPath"/> es el lugar al que
    /// vuelve el archivo, <see cref="CurrentPath"/> el que ocupa ahora.
    /// <see cref="OriginIndex"/> conserva la posición en la lista para
    /// reintegrarla en el mismo lugar al deshacer.
    /// </summary>
    public sealed record MoveRecord(
        string OriginPath,
        string CurrentPath,
        int OriginIndex,
        DateTime MovedAt);

    /// <summary>
    /// Slot de carpeta destino del riel derecho (máx.
    /// <c>AppLimits.OrganizerMaxFolderSlots</c>). Vacío = aún sin asignar.
    /// <see cref="IsDragOver"/> da feedback visual mientras el usuario arrastra
    /// una canción por encima (overlay rosa en el template).
    /// </summary>
    public sealed class FolderSlot : INotifyPropertyChanged
    {
        private string? _folderPath;
        private bool _isDragOver;

        /// <summary>Índice estable del slot (0..6).</summary>
        public int Index { get; init; }

        /// <summary>Ruta de la carpeta asignada (null = slot vacío).</summary>
        public string? FolderPath
        {
            get => _folderPath;
            set
            {
                if (_folderPath == value) return;
                _folderPath = value;
                OnPropertyChanged(nameof(FolderPath));
                OnPropertyChanged(nameof(IsEmpty));
                OnPropertyChanged(nameof(DisplayName));
                OnPropertyChanged(nameof(EmptyGlyphVisibility));
                OnPropertyChanged(nameof(FilledVisibility));
            }
        }

        /// <summary>True mientras el usuario arrastra una canción sobre este slot.</summary>
        public bool IsDragOver
        {
            get => _isDragOver;
            set
            {
                if (_isDragOver == value) return;
                _isDragOver = value;
                OnPropertyChanged(nameof(IsDragOver));
                OnPropertyChanged(nameof(DragHighlightVisibility));
            }
        }

        /// <summary>True si el slot todavía no tiene carpeta.</summary>
        public bool IsEmpty => string.IsNullOrEmpty(_folderPath);

        /// <summary>Nombre corto de la carpeta (último segmento de la ruta).</summary>
        public string DisplayName
        {
            get
            {
                if (string.IsNullOrEmpty(_folderPath)) return "";
                var trimmed = _folderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var name = Path.GetFileName(trimmed);
                return string.IsNullOrEmpty(name) ? trimmed : name;
            }
        }

        /// <summary>Ruta completa para mostrar en la ayuda emergente del slot.</summary>
        public string ToolTipText => _folderPath ?? "Clic para elegir una carpeta";

        // Visibilidades computadas para el template (sin convertidores):
        public Visibility EmptyGlyphVisibility => IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        public Visibility FilledVisibility => IsEmpty ? Visibility.Collapsed : Visibility.Visible;
        public Visibility DragHighlightVisibility => _isDragOver ? Visibility.Visible : Visibility.Collapsed;

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
