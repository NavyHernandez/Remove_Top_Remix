using System;
using System.Globalization;
using System.Text;

namespace Remove_Top.Features.BatchRename
{
    /// <summary>
    /// Pliegue de texto para comparar/borrar patrones sin distinguir
    /// mayúsculas ni acentos («CANCION» = «canción»). Pasa a minúsculas
    /// tras normalizar en forma FormD y descartar las marcas combinantes
    /// (mismo criterio que NameNormalizer de Duplicados), pero NO toca
    /// espacios ni guiones: un patrón «DJ - » debe seguir casando con
    /// esos caracteres tal cual.
    /// </summary>
    internal static class AccentFolder
    {
        /// <summary>
        /// Forma plegada (minúsculas sin acentos) para Contains/igualdad.
        /// </summary>
        public static string Fold(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";

            var sb = new StringBuilder(s.Length);
            foreach (var c in s.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                    continue;
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        /// <summary>
        /// Como <see cref="Fold"/> pero además mapea cada carácter plegado al
        /// índice del carácter ORIGINAL del que vino. FormD expande un char en
        /// varios («ó» → «o» + acento combinante), así que para borrar un
        /// tramo localizado en la forma plegada hay que traducirlo de vuelta
        /// al nombre real. El mapa es monotónico (no decreciente).
        /// </summary>
        public static string FoldWithMap(string s, out int[] map)
        {
            if (string.IsNullOrEmpty(s))
            {
                map = [];
                return "";
            }

            var sb = new StringBuilder(s.Length);
            var indices = new int[s.Length * 2];
            int count = 0;

            for (int i = 0; i < s.Length; i++)
            {
                var normalized = char.ToString(s[i]).Normalize(NormalizationForm.FormD);
                foreach (var c in normalized)
                {
                    if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                        continue;
                    if (count == indices.Length)
                        Array.Resize(ref indices, indices.Length * 2);
                    indices[count++] = i;
                    sb.Append(char.ToLowerInvariant(c));
                }
            }

            map = new int[count];
            Array.Copy(indices, map, count);
            return sb.ToString();
        }

        /// <summary>Los dos textos significan lo mismo (mayúsculas/accentos).</summary>
        public static bool AreEquivalent(string a, string b) =>
            string.Equals(Fold(a), Fold(b), StringComparison.Ordinal);
    }
}
