using System;

namespace Remove_Top.Features.Downloader
{
    /// <summary>
    /// Traduce los errores crudos de yt-dlp a mensajes simples y amigables,
    /// sin códigos ni tecnicismos. El detalle original se conserva en el
    /// crash.log para soporte; en la UI solo se muestra este texto.
    /// </summary>
    public static class DownloadErrorText
    {
        /// <summary>Devuelve el texto simple equivalente a un error crudo.</summary>
        public static string Friendly(string? raw)
        {
            var text = (raw ?? "").Trim();
            if (text.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
                text = text["ERROR:".Length..].Trim();

            // El verificador local de PO tokens (deno) tardó demasiado: NO es
            // un problema de conexión. Va primero porque el texto contiene
            // "timed out" y el genérico de red lo taparía (mensaje engañoso).
            if (Contains(text, "generate_once"))
                return "YouTube pidi\u00f3 una verificaci\u00f3n que tard\u00f3 demasiado en este equipo. Cierra otras aplicaciones e intenta de nuevo.";

            // Tope total por enlace agotado (ver RunFlowAsync): la descarga no
            // terminó en el tiempo razonable.
            if (Contains(text, "download-timeout"))
                return "La descarga tard\u00f3 demasiado. Revisa tu conexi\u00f3n e intenta de nuevo.";

            // Error interno de yt-dlp al leer el reproductor de YouTube
            // ("new_player_ytcfg"): no es culpa del enlace ni de la red.
            if (Contains(text, "new_player_ytcfg") || Contains(text, "UnboundLocalError") ||
                Contains(text, "cannot access local variable"))
                return "YouTube cambi\u00f3 la forma de entregar el audio y esta versi\u00f3n no pudo leerla. Actualiza la app a la \u00faltima versi\u00f3n e intenta de nuevo.";

            // El archivo de cookies no tiene el formato que yt-dlp espera (p. ej.
            // BOM UTF-8): la sesión no se pudo usar.
            if (Contains(text, "netscape format cookies") || Contains(text, "cookie file entry"))
                return "La sesi\u00f3n de YouTube no se pudo leer. Vuelve a conectar tu cuenta en la tarjeta de sesi\u00f3n e intenta de nuevo.";

            // YouTube no entregó el reproductor en este intento (transitorio).
            if (Contains(text, "page needs to be reloaded"))
                return "YouTube no entreg\u00f3 el audio en este intento. Espera un momento e intenta de nuevo.";

            // Causas definitivas primero (reintentar no ayuda): el orden importa
            // porque "login required" también aparece en videos con restricción.
            if (Contains(text, "private video") || Contains(text, "video unavailable") ||
                Contains(text, "this video is unavailable") || Contains(text, "members-only") ||
                Contains(text, "age-restricted") || Contains(text, "age restriction") ||
                Contains(text, "inappropriate for some users") || Contains(text, "removed by the uploader") ||
                Contains(text, "deleted video") || Contains(text, "copyright"))
                return "El video no est\u00e1 disponible (privado, eliminado, con derechos o con restricci\u00f3n de edad).";

            if (Contains(text, "not available in your country") || Contains(text, "blocked in your country") ||
                Contains(text, "not available in your region") || Contains(text, "country-blocked"))
                return "Este video no est\u00e1 disponible en tu pa\u00eds o regi\u00f3n.";

            if (Contains(text, "embedding") || Contains(text, "playback on other websites") ||
                Contains(text, "watch on youtube"))
                return "Este video no permite su descarga por aqu\u00ed. Prueba con otro enlace.";

            if (Contains(text, "drm") || Contains(text, "encrypted media"))
                return "Este video est\u00e1 protegido y no se puede descargar.";

            if (Contains(text, "not a bot") || Contains(text, "sign in to confirm") ||
                Contains(text, "login required") || Contains(text, "429") ||
                Contains(text, "too many requests"))
                return "YouTube pidi\u00f3 una verificaci\u00f3n de seguridad. Espera unos minutos e intenta de nuevo.";

            if (Contains(text, "timed out") || Contains(text, "unable to download") ||
                Contains(text, "connection") || Contains(text, "network") ||
                Contains(text, "temporary failure") || Contains(text, "getaddrinfo") ||
                Contains(text, "failed to resolve") || Contains(text, "reset by peer"))
                return "Hubo un problema de conexi\u00f3n a internet. Revisa tu red e intenta de nuevo.";

            if (Contains(text, "403") || Contains(text, "forbidden"))
                return "YouTube rechaz\u00f3 la descarga en este momento. Intenta de nuevo en unos minutos.";

            if (Contains(text, "requested format is not available") || Contains(text, "format is not available"))
                return "No se encontr\u00f3 una pista de audio v\u00e1lida para este enlace.";

            if (Contains(text, "no se pudo determinar el archivo de salida"))
                return "No se pudo completar la descarga. Intenta de nuevo.";

            if (Contains(text, "output-not-found"))
                return "El audio se descarg\u00f3 pero no se pudo localizar el archivo para normalizarlo. Revisa la carpeta de destino.";

            return "No se pudo descargar este enlace. Intenta de nuevo.";
        }

        private static bool Contains(string text, string value)
            => text.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
