using System;

namespace Remove_Top.Features.Organizer
{
    /// <summary>
    /// Paginación pura de la lista de canciones (10 por página, según
    /// <c>AppLimits.OrganizerPageSize</c>). Métodos estáticos sin estado para
    /// que la lógica sea verificable sin UI.
    /// </summary>
    public static class SongPager
    {
        /// <summary>Número total de páginas para una cantidad de ítems (0 si no hay ítems).</summary>
        public static int PageCount(int total, int pageSize)
        {
            if (total <= 0 || pageSize <= 0) return 0;
            return (total + pageSize - 1) / pageSize;
        }

        /// <summary>Recorta una página al rango válido para la cantidad de ítems.</summary>
        public static int ClampPage(int page, int total, int pageSize)
        {
            int count = PageCount(total, pageSize);
            if (count == 0) return 0;
            return Math.Clamp(page, 0, count - 1);
        }

        /// <summary>Índice absoluto (0-based) donde empieza la página.</summary>
        public static int PageStart(int page, int pageSize) =>
            Math.Max(0, page) * Math.Max(1, pageSize);

        /// <summary>Cantidad de ítems visibles en la página indicada.</summary>
        public static int VisibleCount(int total, int page, int pageSize)
        {
            int start = PageStart(page, pageSize);
            return Math.Max(0, Math.Min(Math.Max(1, pageSize), total - start));
        }
    }
}
