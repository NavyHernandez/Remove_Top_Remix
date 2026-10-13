using Remove_Top.Helpers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Remove_Top.Features.Organizer
{
    /// <summary>
    /// Persistencia de las carpetas asignadas en los slots inferiores del
    /// Organizador, en %LOCALAPPDATA%\Remove_Top\organizer_slots.json
    /// (mismo patrón que patterns.json de Renombrado Masivo). Solo se guarda
    /// la lista de rutas (hasta AppLimits.OrganizerMaxFolderSlots); el
    /// historial de movimientos es de sesión y NO se persiste. Toda la
    /// lectura/escritura es tolerante a fallos: nunca lanza.
    /// </summary>
    public static class FolderSlotsStore
    {
        /// <summary>Ruta completa del archivo de slots.</summary>
        public static readonly string SlotsFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppLimits.AppDataFolderName, "organizer_slots.json");

        /// <summary>
        /// Carga las carpetas guardadas. Devuelve una lista con
        /// <c>OrganizerMaxFolderSlots</c> posiciones (null = vacío) y nunca lanza.
        /// </summary>
        public static List<string?> Load()
        {
            var slots = new List<string?>(new string?[AppLimits.OrganizerMaxFolderSlots]);
            try
            {
                if (!File.Exists(SlotsFile)) return slots;
                var raw = JsonSerializer.Deserialize<List<string?>>(File.ReadAllText(SlotsFile));
                if (raw == null) return slots;

                for (int i = 0; i < slots.Count && i < raw.Count; i++)
                {
                    var path = raw[i];
                    if (string.IsNullOrWhiteSpace(path)) continue;
                    // Solo se conservan carpetas que sigan existiendo.
                    slots[i] = Directory.Exists(path) ? path : null;
                }
            }
            catch (Exception ex)
            {
                App.Log("Organizer.FolderSlotsStore.Load", ex.Message);
            }
            return slots;
        }

        /// <summary>Guarda las carpetas de los slots (solo al cambiar; nunca lanza).</summary>
        public static void Save(IReadOnlyList<string?> slots)
        {
            try
            {
                var data = new string?[AppLimits.OrganizerMaxFolderSlots];
                for (int i = 0; i < data.Length && i < slots.Count; i++)
                    data[i] = slots[i];

                var dir = Path.GetDirectoryName(SlotsFile);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(SlotsFile, JsonSerializer.Serialize(
                    data, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex)
            {
                App.Log("Organizer.FolderSlotsStore.Save", ex.Message);
            }
        }
    }
}
