using NAudio.Wave;

namespace Remove_Top.Features.Normalization
{
    /// <summary>
    /// Parámetros de la cadena de masterización.
    /// Todos los valores tienen ajustes por defecto; se pueden calibrar aquí
    /// sin tocar el resto del código.
    /// </summary>
    public sealed class MasteringSettings
    {
        // --- Filtro paso alto: limpia sub-graves inaudibles ---
        public double HighPassFreqHz = 30.0;
        public double HighPassQ = 0.707;

        // --- EQ paramétrico: graves con cuerpo ---
        public double BassFreqHz = 80.0;
        public double BassGainDb = 1.5;
        public double BassQ = 0.7;

        // --- EQ paramétrico: atenuación de medios-bajos "encajonados" ---
        public double MidFreqHz = 315.0;
        public double MidGainDb = -1.5;
        public double MidQ = 0.7;

        // --- EQ paramétrico: presencia/definición (3-7 kHz) ---
        // Banda que hace "hablar" a la voz y a los elementos principales.
        // Movimiento sutil (0.5-2 dB) para no fatigar ni enfatizar sibilancia.
        public double PresenceFreqHz = 4000.0;
        public double PresenceGainDb = 1.5;
        public double PresenceQ = 0.8;

        // --- Estante de agudos: brillo y presencia ---
        public double TrebleShelfFreqHz = 10000.0;
        public double TrebleShelfGainDb = 2.0;
        public double TrebleShelfSlope = 0.5;

        // --- Estante de aire: nitidez/sheen (10-16 kHz), segundo escalón ---
        // Sumado al estante de 10 kHz da una curva de brillo en dos pasos,
        // como en un master comercial, sin empujar sibilancia de golpe.
        public double AirShelfFreqHz = 14000.0;
        public double AirGainDb = 1.0;
        public double AirShelfSlope = 0.5;

        // --- Excitador armónico: definición/aire real en fuentes opacas ---
        // HPF: solo la banda alta genera armónicos (el bajo no "ensucia").
        // Drive con suficiente pre-ganancia para que la banda alta se doble
        // (tanh) y aparezcan armónicos; mezcla baja para no enfatizar
        // sibilancia. Todo calibrable aquí tras escuchar A/B.
        public double ExciterHighPassHz = 5000.0;
        public double ExciterDrive = 4.0;
        public double ExciterMix = 0.06;

        // --- Transient shaper: fuerza en los golpes ---
        // Los tiempos del detector son fijos aquí; los amounts (ataque/cola)
        // los calcula MasteringTuner por canción según sus dinámicas
        // (MasteringTuning), de modo que cada tema recibe su propio tratamiento.
        // Envolvente rápida: capta el onset del golpe (bombo/snare).
        public double TransientFastAttackMs = 1.0;
        public double TransientFastReleaseMs = 40.0;
        // Envolvente lenta: define la "cola" de referencia.
        public double TransientSlowAttackMs = 15.0;
        public double TransientSlowReleaseMs = 200.0;

        // --- Compresión paralela (New York): cuerpo/densidad ---
        // Copia fuertemente comprimida mezclada sobre el seco; el mix por
        // canción lo pone MasteringTuning.ParallelMix.
        public double ParallelThresholdDb = -28.0;
        public double ParallelRatio = 8.0;
        public double ParallelAttackMs = 2.0;
        public double ParallelReleaseMs = 120.0;
        public double ParallelMakeupDb = 6.0;
    }

    /// <summary>
    /// Parámetros de masterización calculados por canción (tuning dinámico).
    /// <see cref="MasteringTuner"/> los deriva de las métricas
    /// <see cref="SongDynamics"/> de cada tema (cresta, graves, densidad de
    /// golpes); los valores por defecto son un punto medio seguro.
    /// Se muestran en el mensaje de cada resultado ("golpe +X dB · cuerpo Y%").
    /// </summary>
    public sealed class MasteringTuning
    {
        /// <summary>Fuerza del ataque del transient shaper (0 = off; típico 0.15-0.55).</summary>
        public double TransientAttackAmount = 0.30;

        /// <summary>Recorte de la cola tras el golpe (0 = off; típico 0.03-0.22).</summary>
        public double TransientSustainAmount = 0.10;

        /// <summary>Mezcla del compresor paralelo sobre el seco (típico 0.08-0.35).</summary>
        public double ParallelMix = 0.20;
    }

    /// <summary>
    /// Niveles de intensidad de la masterización aplicada tras la normalización.
    /// </summary>
    public enum MasteringIntensity
    {
        /// <summary>Cadena original suave ("glue"): preserva la dinámica (normalización por pico).</summary>
        Ligera,

        /// <summary>Limitador duro tipo Adobe Audition: rellena la onda y sube la sonoridad (~ -10 LUFS) sin saturar.</summary>
        HardLimiter,

        /// <summary>Densidad de master comercial/EDM: ~ -8.5 LUFS con techo true-peak -1.0 dBTP.</summary>
        ComercialEdm
    }

    /// <summary>
    /// Construye la cadena de masterización como una pila de ISampleProvider.
    ///
    /// Cadena de todos los perfiles:
    ///   DC Blocker → HPF 30 Hz → EQ (graves/medios/presencia/agudos/aire)
    ///   → Excitador armónico (definición/nitidez)
    ///   → Transient Shaper (fuerza en los golpes, amounts por canción)
    ///   → Compresión paralela New York (cuerpo, mix por canción)
    /// Los perfiles Loudness (HardLimiter / ComercialEdm) continúan con:
    ///   Compresor estéreo-enlazado → Soft Clipper → TruePeakLimiter (-1.0 dBTP)
    /// y luego, fuera de esta clase, TPDF Dither al escribir.
    /// Ligera conserva el compresor suave + limitador de pico clásico.
    /// </summary>
    public static class MasteringChain
    {
        /// <summary>Techo true-peak de los perfiles Loudness (dBTP).</summary>
        public const double TruePeakCeilingDb = -1.0;

        /// <summary>Techo del limitador clásico del perfil Ligera (dBFS).</summary>
        public const double LigeraCeilingDb = -0.3;

        /// <summary>Lookahead del limitador true-peak por perfil (ms).</summary>
        public const double HardLimiterLookaheadMs = 6.0;
        public const double ComercialEdmLookaheadMs = 5.0;

        /// <summary>
        /// Sonoridad objetivo (LUFS Integrated) de los perfiles Loudness.
        /// Devuelve NaN para Ligera (que se normaliza por pico, no por loudness).
        /// </summary>
        public static double TargetLufs(MasteringIntensity intensity) => intensity switch
        {
            MasteringIntensity.HardLimiter => -10.0,
            MasteringIntensity.ComercialEdm => -8.5,
            _ => double.NaN
        };

        /// <summary>
        /// Nombre legible de cada perfil de intensidad (usado en la UI y en los mensajes).
        /// </summary>
        public static string DisplayName(MasteringIntensity intensity) => intensity switch
        {
            MasteringIntensity.HardLimiter => "Hard Limiter",
            MasteringIntensity.ComercialEdm => "Comercial EDM",
            _ => "Ligera"
        };

        /// <summary>
        /// Envuelve el origen con la cadena de masterización del perfil indicado,
        /// usando el tuning por defecto (punto medio). Sobrecarga de conveniencia.
        /// </summary>
        public static ISampleProvider Build(ISampleProvider source, WaveFormat format, MasteringIntensity intensity)
            => Build(source, format, intensity, new MasteringTuning());

        /// <summary>
        /// Envuelve el origen con la cadena de masterización del perfil indicado.
        /// Los filtros cuya frecuencia supere Nyquist se omiten para no generar
        /// coeficientes inválidos. El tuning (shaper/paralelo) llega por canción
        /// desde <see cref="MasteringTuner"/>.
        /// </summary>
        public static ISampleProvider Build(ISampleProvider source, WaveFormat format, MasteringIntensity intensity, MasteringTuning tuning)
        {
            int channels = format.Channels;
            int sampleRate = format.SampleRate;

            // Front-end común: DC blocker + HPF 30 Hz + EQ.
            ISampleProvider chain = BuildInputConditioning(source, format);
            chain = BuildEq(chain, format);

            var settings = new MasteringSettings();
            tuning ??= new MasteringTuning();

            // Excitador armónico: aporta definición/nitidez a los 3 perfiles.
            // Va antes del compresor/clipper/limitador para que sus picos los
            // domen esos bloques; la 2.ª pasada de LUFS re-mide su aporte.
            if (settings.ExciterMix > 0.0 && settings.ExciterHighPassHz < sampleRate / 2.0)
                chain = new ExciterSampleProvider(chain, channels, sampleRate,
                    settings.ExciterHighPassHz, settings.ExciterDrive, settings.ExciterMix);

            // Transient shaper: fuerza en los golpes (amounts por canción).
            // Va antes del compresor serie (su attack 15-22 ms deja pasar el
            // onset realzado) y antes del clipper/limitador, que doman picos.
            if (tuning.TransientAttackAmount > 0.0 || tuning.TransientSustainAmount > 0.0)
                chain = new TransientShaperSampleProvider(chain, channels, sampleRate,
                    tuning.TransientAttackAmount, tuning.TransientSustainAmount,
                    settings.TransientFastAttackMs, settings.TransientFastReleaseMs,
                    settings.TransientSlowAttackMs, settings.TransientSlowReleaseMs);

            // Compresión paralela (New York): cuerpo/densidad por canción.
            // El seco va al 100 % (dry + mix·wet), así el ataque no se pierde.
            if (tuning.ParallelMix > 0.0)
                chain = new ParallelCompressorSampleProvider(chain, channels, sampleRate,
                    settings.ParallelThresholdDb, settings.ParallelRatio,
                    settings.ParallelAttackMs, settings.ParallelReleaseMs,
                    settings.ParallelMakeupDb, tuning.ParallelMix);

            return intensity switch
            {
                MasteringIntensity.HardLimiter => BuildLoudnessProfile(
                    chain, channels, sampleRate,
                    compThresholdDb: -16.0, compRatio: 2.5, compAttackMs: 15.0, compReleaseMs: 90.0,
                    clipThresholdDb: -1.0, clipCeilingDb: 1.0,
                    lookaheadMs: HardLimiterLookaheadMs, limiterReleaseMs: 60.0),

                MasteringIntensity.ComercialEdm => BuildLoudnessProfile(
                    chain, channels, sampleRate,
                    compThresholdDb: -22.0, compRatio: 3.5, compAttackMs: 22.0, compReleaseMs: 60.0,
                    clipThresholdDb: -2.0, clipCeilingDb: 0.0,
                    lookaheadMs: ComercialEdmLookaheadMs, limiterReleaseMs: 50.0),

                _ => BuildLigera(chain, channels, sampleRate)
            };
        }

        /// <summary>
        /// Front-end común: elimina DC offset y filtra sub-graves (HPF 30 Hz)
        /// antes de cualquier otra etapa, para no perder headroom ni asimetrar
        /// el clipper.
        /// </summary>
        private static ISampleProvider BuildInputConditioning(ISampleProvider source, WaveFormat format)
        {
            int channels = format.Channels;
            int sampleRate = format.SampleRate;

            ISampleProvider chain = new DcBlockerSampleProvider(source, channels, sampleRate, 10.0);

            var settings = new MasteringSettings();
            if (settings.HighPassFreqHz < sampleRate / 2.0)
                chain = new BiQuadSampleProvider(chain, channels, sampleRate, BiQuadType.HighPass,
                    settings.HighPassFreqHz, 0.0, settings.HighPassQ, 0.0);

            return chain;
        }

        /// <summary>
        /// Perfil "Ligera": compresor suave + limitador de pico clásico.
        /// </summary>
        private static ISampleProvider BuildLigera(ISampleProvider source, int channels, int sampleRate)
        {
            ISampleProvider chain = source;

            chain = new CompressorSampleProvider(chain, channels, sampleRate,
                -15.0, 2.0, 35.0, 100.0, 2.0);

            chain = new PeakLimiterSampleProvider(chain, channels, sampleRate,
                LigeraCeilingDb, 2.0);

            return chain;
        }

        /// <summary>
        /// Perfiles Loudness: compresor estéreo-enlazado + Soft Clipper +
        /// limitador true-peak con lookahead. La sonoridad la fija la
        /// normalización por LUFS externa (2 pasadas), por eso el compresor no
        /// lleva makeup.
        /// </summary>
        private static ISampleProvider BuildLoudnessProfile(
            ISampleProvider source,
            int channels,
            int sampleRate,
            double compThresholdDb,
            double compRatio,
            double compAttackMs,
            double compReleaseMs,
            double clipThresholdDb,
            double clipCeilingDb,
            double lookaheadMs,
            double limiterReleaseMs)
        {
            ISampleProvider chain = source;

            chain = new CompressorSampleProvider(chain, channels, sampleRate,
                compThresholdDb, compRatio, compAttackMs, compReleaseMs, 0.0);

            chain = new SoftClipperSampleProvider(chain, clipThresholdDb, clipCeilingDb);

            chain = new TruePeakLimiterSampleProvider(chain, channels, sampleRate,
                TruePeakCeilingDb, lookaheadMs, limiterReleaseMs);

            return chain;
        }

        /// <summary>
        /// EQ común (sin el paso alto, que ya se aplica en el front-end):
        /// graves con cuerpo, medios-bajos atenuados, presencia/definición,
        /// estante de brillo y estante de aire (nitidez).
        /// </summary>
        private static ISampleProvider BuildEq(ISampleProvider source, WaveFormat format)
        {
            int channels = format.Channels;
            int sampleRate = format.SampleRate;
            var settings = new MasteringSettings();

            ISampleProvider chain = source;

            // EQ paramétrico: realce suave de graves (+1.5 dB @ 80 Hz).
            if (settings.BassFreqHz < sampleRate / 2.0)
                chain = new BiQuadSampleProvider(chain, channels, sampleRate, BiQuadType.Peaking,
                    settings.BassFreqHz, settings.BassGainDb, settings.BassQ, 0.0);

            // EQ paramétrico: atenuación de barro (-1.5 dB @ 315 Hz).
            if (settings.MidFreqHz < sampleRate / 2.0)
                chain = new BiQuadSampleProvider(chain, channels, sampleRate, BiQuadType.Peaking,
                    settings.MidFreqHz, settings.MidGainDb, settings.MidQ, 0.0);

            // EQ paramétrico: presencia/definición (+1.5 dB @ 4 kHz, Q amplio).
            // Es la banda que hace "hablar" a la voz y a los elementos
            // principales; Q bajo para que el movimiento sea amplio y sutil.
            if (settings.PresenceFreqHz < sampleRate / 2.0)
                chain = new BiQuadSampleProvider(chain, channels, sampleRate, BiQuadType.Peaking,
                    settings.PresenceFreqHz, settings.PresenceGainDb, settings.PresenceQ, 0.0);

            // Estante de agudos: brillo y presencia (+2.0 dB @ 10 kHz).
            if (settings.TrebleShelfFreqHz < sampleRate / 2.0)
                chain = new BiQuadSampleProvider(chain, channels, sampleRate, BiQuadType.HighShelf,
                    settings.TrebleShelfFreqHz, settings.TrebleShelfGainDb, 0.0, settings.TrebleShelfSlope);

            // Estante de aire: nitidez/sheen (+1.0 dB @ 14 kHz). Segundo
            // escalón del brillo: complementa al de 10 kHz con apertura
            // "de disco terminado" sin un solo salto grande en los agudos.
            if (settings.AirShelfFreqHz < sampleRate / 2.0)
                chain = new BiQuadSampleProvider(chain, channels, sampleRate, BiQuadType.HighShelf,
                    settings.AirShelfFreqHz, settings.AirGainDb, 0.0, settings.AirShelfSlope);

            return chain;
        }
    }
}
