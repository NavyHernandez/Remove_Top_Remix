using System.Collections.ObjectModel;

namespace Remove_Top.Features.DuplicateRemoval
{
    /// <summary>
    /// Encabezado de un grupo de repetidos en la vista agrupada de la página
    /// (ListView con IsSourceGrouped): muestra el tipo de coincidencia, el
    /// icono y el detalle ("N copias · tamaño total"); sus copias quedan
    /// anidadas debajo en <see cref="Items"/> con el check de conservar,
    /// el preview y la "x" de cada una. Implementa IEnumerable para que
    /// CollectionViewSource con IsSourceGrouped=true pueda leer sus miembros.
    /// </summary>
    public sealed class DuplicateListGroup : System.Collections.Generic.IEnumerable<DuplicateItem>
    {
        public DuplicateListGroup(string title, string detail, FluentIcons.Common.Icon matchIcon)
        {
            Title = title;
            Detail = detail;
            MatchIcon = matchIcon;
        }

        /// <summary>Tipo de coincidencia del grupo ("Exacto", "Posible", "Huella"...).</summary>
        public string Title { get; }

        /// <summary>Detalle del grupo: nº de copias y tamaño total ("3 copias · 18,2 MB").</summary>
        public string Detail { get; }

        /// <summary>Icono del tipo de coincidencia (mismo criterio que las filas).</summary>
        public FluentIcons.Common.Icon MatchIcon { get; }

        /// <summary>Copias del grupo (incluida la elegida), anidadas bajo el encabezado.</summary>
        public ObservableCollection<DuplicateItem> Items { get; } = [];

        public System.Collections.Generic.IEnumerator<DuplicateItem> GetEnumerator() => Items.GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
