using System;
using System.Collections.Generic;
using System.Linq;

namespace Remove_Top.Features.Organizer
{
    /// <summary>
    /// Historial de movimientos por carpeta (solo sesión: no se persiste).
    /// Lógica pura sin I/O ni UI, para que el "deshacer" sea verificable
    /// aisladamente. Cada slot tiene su propia pila, del más reciente al más
    /// antiguo, y la página consulta/retira entradas para devolver el archivo
    /// a su lugar con <c>OrganizerService.UndoMoveAsync</c>.
    /// </summary>
    public sealed class MoveJournal
    {
        private readonly Dictionary<int, List<MoveRecord>> _entries = new();

        /// <summary>Registra un movimiento nuevo al frente de la pila del slot.</summary>
        public void Record(int slotIndex, MoveRecord record)
        {
            if (!_entries.TryGetValue(slotIndex, out var list))
            {
                list = [];
                _entries[slotIndex] = list;
            }
            list.Insert(0, record);
        }

        /// <summary>Movimientos del slot, del más reciente al más antiguo.</summary>
        public IReadOnlyList<MoveRecord> Entries(int slotIndex) =>
            _entries.TryGetValue(slotIndex, out var list) ? list : [];

        /// <summary>Último movimiento del slot sin retirarlo (null si no hay).</summary>
        public MoveRecord? PeekLast(int slotIndex) =>
            Entries(slotIndex) is [var first, ..] ? first : null;

        /// <summary>Retira un movimiento concreto del historial (tras deshacerlo o si quedó obsoleto).</summary>
        public bool Remove(int slotIndex, MoveRecord record) =>
            _entries.TryGetValue(slotIndex, out var list) && list.Remove(record);

        /// <summary>
        /// Actualiza <see cref="MoveRecord.CurrentPath"/> en TODOS los historiales
        /// cuando una canción movida se renombra en la carpeta destino, para que
        /// el "deshacer" siga encontrando el archivo. Devuelve cuántos registros
        /// se actualizaron.
        /// </summary>
        public int RenameFile(string oldPath, string newPath)
        {
            int updated = 0;
            foreach (var list in _entries.Values)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (!string.Equals(list[i].CurrentPath, oldPath, StringComparison.OrdinalIgnoreCase))
                        continue;
                    list[i] = list[i] with { CurrentPath = newPath };
                    updated++;
                }
            }
            return updated;
        }

        /// <summary>Descarta el historial de un slot (p. ej. al quitar la carpeta).</summary>
        public void ForgetSlot(int slotIndex) => _entries.Remove(slotIndex);

        /// <summary>Descarta todo el historial (al vaciar todos los slots).</summary>
        public void Clear() => _entries.Clear();

        /// <summary>Total de movimientos registrados (para pruebas/debug).</summary>
        public int Count => _entries.Values.Sum(v => v.Count);
    }
}
