using System;

namespace Remove_Top.Features.Normalization
{
    /// <summary>
    /// Métricas de dinámica de una canción, medidas en la lectura de entrada
    /// (Paso 1 de <c>AudioNormalizer.NormalizeFile</c>) sin decode extra:
    /// la misma pasada que ya calculaba pico y LUFS acumula RMS, energía de
    /// graves y densidad de golpes.
    /// </summary>
    public sealed class SongDynamics
    {
        /// <summary>Factor de cresta en dB (pico dB − RMS dB). Típico 8-18 dB.</summary>
        public double CrestDb;

        /// <summary>Fracción de energía por debajo de ~200 Hz (0..1). Típico 0.10-0.50.</summary>
        public double LowBandRatio;

        /// <summary>Densidad de golpes 0..1 (~8 transientes/s ≈ 1.0; 1 = drum-heavy).</summary>
        public double FluxDensity;

        /// <summary>Duración del análisis en segundos.</summary>
        public double DurationSeconds;
    }

    /// <summary>
    /// Deriva los parámetros dinámicos de masterización (transient shaper +
    /// compresión paralela) a partir de las métricas de la canción, para que
    /// cada tema reciba su propio tratamiento. Heurística por tramos:
    /// - Material aplastado (cresta baja) → shaper fuerte (restaura los
    ///   golpes) y poco paralelo (ya es denso; más cuerpo lo aplastaría).
    /// - Material dinámico (cresta alta) → shaper contenido y más paralelo
    ///   (llena el cuerpo sin romper la dinámica natural).
    /// - Graves dominantes → cola del kick más apretada (sustain).
    /// Todo acotado a rangos seguros; los valores quedan visibles en el
    /// mensaje de cada resultado ("golpe +X dB · cuerpo Y%").
    /// </summary>
    public static class MasteringTuner
    {
        /// <summary>Ataque mínimo ≈ +1.2 dB máx en el onset.</summary>
        public const double MinAttack = 0.15;

        /// <summary>Ataque máximo ≈ +3.8 dB máx en el onset.</summary>
        public const double MaxAttack = 0.55;

        public const double MinSustain = 0.03;
        public const double MaxSustain = 0.22;

        public const double MinMix = 0.08;
        public const double MaxMix = 0.35;

        // Referencias de la heurística (ver doc de la clase):
        private const double CrestFlat = 9.0;   // muy comprimido (golpes planos)
        private const double CrestDynamic = 16.0; // dinámico/punchy
        private const double LowThin = 0.15;    // mezcla delgada en graves
        private const double LowFat = 0.45;     // graves dominantes
        private const double HitsPerSecondFull = 8.0; // densidad de golpes "llena"

        /// <summary>
        /// Calcula el tuning de la canción a partir de sus métricas.
        /// Entradas degeneradas (NaN/infinito/nulas) caen al punto medio seguro.
        /// </summary>
        public static MasteringTuning Create(SongDynamics dynamics)
        {
            var tuning = new MasteringTuning();
            if (dynamics == null || double.IsNaN(dynamics.CrestDb) || double.IsInfinity(dynamics.CrestDb))
                return tuning;

            double crest = Math.Clamp(dynamics.CrestDb, 4.0, 24.0);
            double low = Math.Clamp(dynamics.LowBandRatio, 0.0, 0.9);
            double flux = Math.Clamp(dynamics.FluxDensity, 0.0, 1.0);

            // --- Ataque (fuerza del golpe) según la cresta ---
            // Map lineal: crest 9 dB → 0.48 (aplastado: restaurar el golpe);
            // crest 16 dB → 0.18 (ya punchy: no exagerar).
            double attack = Lerp(0.48, 0.18, Clamp01((crest - CrestFlat) / (CrestDynamic - CrestFlat)));

            // Ajuste por densidad de golpes: pocos transientes → +0.05 (cada
            // golpe cuenta); drum-heavy → −0.05 (evita exceso y ruido).
            if (flux < 0.15) attack += 0.05;
            else if (flux > 0.70) attack -= 0.05;

            tuning.TransientAttackAmount = Math.Clamp(attack, MinAttack, MaxAttack);

            // --- Sustain (cola del kick) según la energía de graves ---
            // LowRatio 0.15 → 0.05 (delgada: poco recorte);
            // LowRatio 0.45 → 0.20 (graves gordos: apretar la cola).
            double sustain = Lerp(0.05, 0.20, Clamp01((low - LowThin) / (LowFat - LowThin)));
            tuning.TransientSustainAmount = Math.Clamp(sustain, MinSustain, MaxSustain);

            // --- Cuerpo (mezcla paralela) según la cresta ---
            // Dinámico (crest 16) → 0.30 (tiene espacio); aplastado (crest 9)
            // → 0.12 (ya denso). Mezcla delgada se beneficia de +0.04.
            double mix = Lerp(0.12, 0.30, Clamp01((crest - CrestFlat) / (CrestDynamic - CrestFlat)));
            if (low < LowThin) mix += 0.04;

            tuning.ParallelMix = Math.Clamp(mix, MinMix, MaxMix);
            return tuning;
        }

        /// <summary>
        /// Conversión a texto de las métricas + tuning, para el log de
        /// diagnóstico en crash.log (calibración de la heurística).
        /// </summary>
        public static string Describe(SongDynamics d, MasteringTuning t) =>
            d == null || t == null
                ? "sin métricas"
                : $"cresta {d.CrestDb:F1} dB · graves {d.LowBandRatio:F2} · golpes {d.FluxDensity:F2}" +
                  $" -> golpe {t.TransientAttackAmount:F2} · cola {t.TransientSustainAmount:F2}" +
                  $" · cuerpo {t.ParallelMix * 100.0:F0}%";

        /// <summary>Normaliza el nº de golpes por segundo a 0..1 (8/s = plena densidad).</summary>
        public static double NormalizeHitDensity(int hits, double durationSeconds)
        {
            if (durationSeconds <= 0.0) return 0.0;
            return Math.Clamp(hits / (durationSeconds * HitsPerSecondFull), 0.0, 1.0);
        }

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;

        private static double Clamp01(double v) => Math.Clamp(v, 0.0, 1.0);
    }
}
