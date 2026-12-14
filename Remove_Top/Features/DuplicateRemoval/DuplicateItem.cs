using FluentIcons.Common;
using Microsoft.UI.Xaml;
using Remove_Top.Features.AudioPreview;
using Remove_Top.Features.DocumentPreview;
using Remove_Top.Features.ImagePreview;
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;

namespace Remove_Top.Features.DuplicateRemoval
{
    /// <summary>
    /// Representa un miembro de un grupo de archivos repetidos: la copia
    /// elegida para conservarse (<see cref="IsKeeper"/>, check marcado de la
    /// fila) o el resto de copias que se eliminarán. Se muestra en la UI con
    /// el check de conservar, un badge "×N" con el total de copias del grupo
    /// y una etiqueta de tipo de coincidencia.
    /// </summary>
    public class DuplicateItem : INotifyPropertyChanged
    {
        private bool _isMarkedForDeletion;
        private bool _isKeeper;
        private bool _isPlaying;

        /// <summary>Ruta completa del archivo.</summary>
        public string FilePath { get; set; } = "";

        /// <summary>
        /// Id del grupo al que pertenece (asignado al aplanar los resultados en
        /// la página): permite localizar las copias hermanas para aplicar
        /// "Conservar este" a todo el grupo de una vez.
        /// </summary>
        public int GroupId { get; set; }

        /// <summary>Tamaño del archivo en bytes.</summary>
        public long Size { get; set; }

        /// <summary>Total de copias que existen del grupo (incluida la conservada).</summary>
        public int RepeatCount { get; set; }

        /// <summary>Tipo de coincidencia (exacto por hash, posible por nombre o por palabra).</summary>
        public DuplicateMatchKind MatchKind { get; set; }

        /// <summary>
        /// Indica si el archivo comparte su tamaño exacto con otro miembro del
        /// grupo. Los "posibles por nombre" con tamaño idéntico a otro miembro
        /// son casi seguros duplicados y se marcan por defecto; los de tamaño
        /// distinto quedan desmarcados salvo que la duración los confirme.
        /// Los "posibles por palabra" siempre quedan desmarcados.
        /// </summary>
        public bool SameSize { get; set; }

        /// <summary>
        /// Indica que la coincidencia por nombre es "casi idéntica": los nombres
        /// normalizados difieren en una sola letra (falta ortográfica). Se muestra
        /// en el detalle del ítem para explicar por qué quedó marcado.
        /// </summary>
        public bool NameNearMatch { get; set; }

        /// <summary>Duración del archivo en segundos, si es audio y se pudo leer; null en otro caso.</summary>
        public double? DurationSeconds { get; set; }

        /// <summary>Duración de referencia del grupo (para comparar la coincidencia).</summary>
        public double? ReferenceDurationSeconds { get; set; }

        /// <summary>Indica si la duración del archivo coincide (dentro de la tolerancia)
        /// con la de referencia del grupo: señal de que es la misma canción
        /// aunque tenga otro tamaño/codificación.
        /// </summary>
        public bool DurationMatches { get; set; }

        /// <summary>
        /// Similitud de huella acústica (0..1) entre este archivo y la copia
        /// conservada del grupo; solo en los ítems de tipo AcousticMatch.
        /// Se muestra como porcentaje en el detalle ("huella de audio · 97%
        /// similar"). Las huellas solo viven durante el escaneo: este valor es
        /// el único dato de la huella que persiste en el ítem.
        /// </summary>
        public double? AcousticSimilarity { get; set; }

        /// <summary>
        /// Indica si el archivo es de audio soportado por el previsualizador
        /// (botón "Previsualizar" en las pestañas Exactos/Posibles). Los
        /// archivos dañados quedan excluidos: su pestaña no ofrece preview.
        /// </summary>
        public bool IsAudio => AudioPreviewPlayer.IsSupportedAudio(FilePath);

        /// <summary>Indica si el archivo es una imagen soportada por el previsualizador.</summary>
        public bool IsImage => ImagePreviewSupport.IsImageFile(FilePath);

        /// <summary>Indica si el archivo es un documento previsualizable (texto, Office moderno o PDF).</summary>
        public bool IsDocument => DocumentPreviewSupport.IsDocumentFile(FilePath);

        /// <summary>
        /// Indica si el archivo tiene previsualización (audio, imagen o
        /// documento). Solo las pestañas Exactos/Posibles ofrecen preview
        /// (no los dañados).
        /// </summary>
        public bool IsPreviewable => IsAudio || IsImage || IsDocument;

        /// <summary>
        /// True mientras esta fila es el archivo de audio que está sonando en
        /// el previsualizador (icono del botón: Pausa en vez de Play). Se
        /// sincroniza con el motor vía <c>RefreshPlayingUi()</c> de la página,
        /// del mismo modo que <c>SongItem.IsPlaying</c> en Organizar; el
        /// ItemsSource nunca se reemplaza, solo cambia este flag (INPC).
        /// </summary>
        public bool IsPlaying
        {
            get => _isPlaying;
            set
            {
                if (_isPlaying == value) return;
                _isPlaying = value;
                OnPropertyChanged();
                // El icono y la ayuda del botón de la fila se re-evalúan en
                // vivo: mientras suena muestran Pausa/"Pausar"; al parar,
                // vuelven al icono de tipo (Play/Imagen/Documento).
                OnPropertyChanged(nameof(PreviewIcon));
                OnPropertyChanged(nameof(PreviewToolTip));
            }
        }

        /// <summary>
        /// Icono del botón de previsualizar de la fila: para audio en
        /// reproducción muestra Pausa (el clic de la fila pausa); si no,
        /// play para audio, imagen para imágenes, documento para documentos
        /// y "sin vista previa" (EyeOff) para los tipos no visualizables
        /// (video, etc.), que muestran el botón deshabilitado en lugar de
        /// dejar el hueco vacío.
        /// </summary>
        public Icon PreviewIcon => IsPlaying && IsAudio
            ? Icon.Pause
            : IsAudio ? Icon.Play
            : IsImage ? Icon.Image
            : IsDocument ? Icon.Document
            : Icon.EyeOff;

        /// <summary>Texto de ayuda del botón de previsualizar (cambia a "Pausar" mientras suena).</summary>
        public string PreviewToolTip => IsPlaying && IsAudio
            ? "Pausar"
            : IsPreviewable ? "Previsualizar"
            : "Sin previsualización";

        /// <summary>Nombre del archivo (sin ruta).</summary>
        public string FileName => Path.GetFileName(FilePath);

        /// <summary>Carpeta donde se encuentra el archivo.</summary>
        public string FolderPath => Path.GetDirectoryName(FilePath) ?? "";

        /// <summary>Tamaño formateado para mostrar (KB/MB/GB).</summary>
        public string SizeDisplay => FormatSize(Size);

        /// <summary>Duración formateada (m:ss o h:mm:ss), o vacío si no está disponible.</summary>
        public string DurationDisplay => DurationSeconds is double d ? FormatDuration(d) : "";

        /// <summary>Badge "×N" con el total de copias del grupo.</summary>
        public string RepeatDisplay => $"×{RepeatCount}";

        /// <summary>Etiqueta de tipo de coincidencia.</summary>
        public string MatchDisplay => MatchKind switch
        {
            DuplicateMatchKind.Exact => "Exacto",
            DuplicateMatchKind.SameName => "Exacto",
            DuplicateMatchKind.SubsetMatch => "Exacto",
            DuplicateMatchKind.AcousticMatch => "Huella",
            DuplicateMatchKind.ProbableByName or DuplicateMatchKind.ProbableByKeyword => "Posible",
            _ => "Dañado"
        };

        /// <summary>
        /// Detalle adicional del tipo de coincidencia: nombre (y duración cuando
        /// está disponible) para los "misma canción por nombre", contenido para
        /// los "nombre contenido", similitud de huella para los "huella de
        /// audio", tamaño para los "posibles por nombre" y palabra clave +
        /// duración para los "posibles por palabra".
        /// </summary>
        public string MatchDetailDisplay => MatchKind switch
        {
            DuplicateMatchKind.SameName => BuildSameNameDetail(),
            DuplicateMatchKind.SubsetMatch => BuildSubsetDetail(),
            DuplicateMatchKind.AcousticMatch => BuildAcousticDetail(),
            DuplicateMatchKind.ProbableByName => BuildNameDetail(),
            DuplicateMatchKind.ProbableByKeyword => BuildKeywordDetail(),
            _ => ""
        };

        private string BuildSameNameDetail()
        {
            if (NameNearMatch) return "mismo nombre · 1 letra distinta";
            if (SameSize) return "mismo nombre · mismo tamaño";
            if (DurationMatches) return $"mismo nombre · dura similar ({DurationDisplay})";
            if (DurationSeconds is double d)
                return $"mismo nombre · duración muy distinta ({FormatDuration(d)})";
            return "mismo nombre";
        }

        private string BuildSubsetDetail()
        {
            if (DurationMatches) return $"nombre contenido · misma duración ({DurationDisplay})";
            if (SameSize) return "nombre contenido · mismo tamaño";
            if (DurationSeconds is double d)
                return $"nombre contenido · duración muy distinta ({FormatDuration(d)})";
            return "nombre contenido";
        }

        /// <summary>
        /// Detalle de la coincidencia por huella acústica: porcentaje de
        /// similitud de la huella contra la copia conservada y, si se conoce,
        /// la duración del archivo.
        /// </summary>
        private string BuildAcousticDetail()
        {
            string similarity = AcousticSimilarity is double s ? $" · {s:P0} similar" : "";
            return DurationSeconds is double d
                ? $"huella de audio{similarity} ({FormatDuration(d)})"
                : $"huella de audio{similarity}";
        }

        private string BuildNameDetail()
        {
            if (SameSize) return "mismo tamaño";
            if (DurationMatches) return $"tamaño distinto · dura similar ({DurationDisplay})";
            return "tamaño distinto";
        }

        private string BuildKeywordDetail()
        {
            if (DurationSeconds is double d) return $"palabras clave · {FormatDuration(d)}";
            return "palabras clave";
        }

        /// <summary>Icono visual del tipo de coincidencia.</summary>
        public Icon MatchIcon => MatchKind switch
        {
            DuplicateMatchKind.Exact or DuplicateMatchKind.SameName or DuplicateMatchKind.SubsetMatch => Icon.CheckmarkCircle,
            // Huella acústica: nota musical, distingue el nuevo tipo de la
            // misma pestaña de Exactos sin depender solo del texto.
            DuplicateMatchKind.AcousticMatch => Icon.MusicNote2,
            DuplicateMatchKind.ProbableByName or DuplicateMatchKind.ProbableByKeyword => Icon.Warning,
            _ => Icon.ErrorCircle
        };

        /// <summary>Indica si el usuario confirmó la eliminación con el check.</summary>
        public bool IsMarkedForDeletion
        {
            get => _isMarkedForDeletion;
            set
            {
                if (_isMarkedForDeletion != value)
                {
                    _isMarkedForDeletion = value;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>
        /// Indica que esta copia es la elegida del grupo (check marcado en la
        /// fila): se queda al eliminar y el resto de hermanos se marcan para
        /// borrar. Comportamiento de radio: solo una copia por grupo puede
        /// tenerlo activo; cambia en vivo cuando el usuario marca otra fila.
        /// </summary>
        public bool IsKeeper
        {
            get => _isKeeper;
            set
            {
                if (_isKeeper != value)
                {
                    _isKeeper = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(DismissVisibility));
                }
            }
        }

        /// <summary>Botón "x" (quitar de la lista): oculto en la fila de la copia elegida.</summary>
        public Visibility DismissVisibility => IsKeeper ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>Formatea un tamaño en bytes a una cadena legible.</summary>
        public static string FormatSize(long bytes)
        {
            if (bytes >= 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
            if (bytes >= 1024L * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
            if (bytes >= 1024L) return $"{bytes / 1024.0:F0} KB";
            return $"{bytes} B";
        }

        /// <summary>Formatea una duración en segundos a m:ss (u h:mm:ss).</summary>
        public static string FormatDuration(double seconds)
        {
            if (seconds < 0) return "";
            var ts = TimeSpan.FromSeconds(seconds);
            return ts.TotalHours >= 1
                ? $"{(int)ts.TotalHours}:{ts.Minutes:D2}:{ts.Seconds:D2}"
                : $"{(int)ts.TotalMinutes}:{ts.Seconds:D2}";
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
