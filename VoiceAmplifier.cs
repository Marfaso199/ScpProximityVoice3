using System;
using VoiceChat;
using VoiceChat.Codec;
using VoiceChat.Codec.Enums;

namespace ScpProximityVoice
{
    /// <summary>
    /// Amplifica de verdad la voz: decodifica el paquete Opus del SCP a PCM,
    /// le aplica ganancia con un limitador (para no saturar) y lo vuelve a
    /// codificar antes de enviarlo por el SpeakerToy.
    ///
    /// Es necesario hacerlo en el servidor porque el volumen del SpeakerToy
    /// termina en el AudioSource del cliente, que en Unity no supera 1.0.
    /// Cada SCP que habla tiene su propia instancia, porque Opus guarda estado
    /// entre paquetes.
    /// </summary>
    internal sealed class VoiceAmplifier : IDisposable
    {
        private const int FrameSize = VoiceChatSettings.PacketSizePerChannel;

        // Igual que LabAPI (AudioTransmitter): el cliente reproduce los
        // SpeakerToy unos 3 dB más bajo de lo esperado, así que se compensa.
        private const float ClientCompensation = 1.41421356f;

        // Pico máximo de salida (aprox. -0,4 dBFS).
        private const float Ceiling = 0.95f;

        // Por encima de este nivel empieza la saturación suave.
        private const float SoftClipKnee = 0.85f;

        // Cuánto recupera la ganancia en cada paquete de 10 ms tras una
        // reducción (equivale a un release de unos 150 ms).
        private const float ReleaseCoefficient = 0.065f;

        private readonly float[] pcm = new float[FrameSize];
        private readonly byte[] encoded = new byte[VoiceChatSettings.MaxEncodedSize];

        private OpusDecoder decoder = new OpusDecoder();
        private OpusEncoder encoder = new OpusEncoder(OpusApplicationType.Audio);

        private float currentGain = -1f;

        /// <summary>
        /// Procesa un paquete. Devuelve false si no se pudo procesar; en ese
        /// caso conviene reenviar el paquete original.
        /// </summary>
        public bool TryProcess(byte[] data, int length, float gain, bool limiter, out byte[] output, out int outputLength)
        {
            output = null;
            outputLength = 0;

            if (decoder == null || encoder == null || data == null || length <= 0)
                return false;

            int samples = decoder.Decode(data, length, pcm);

            // El cliente de SL siempre manda paquetes de 480 muestras.
            if (samples != FrameSize)
                return false;

            ApplyGain(gain * ClientCompensation, limiter);

            outputLength = encoder.Encode(pcm, encoded, FrameSize);
            if (outputLength <= 2)
                return false;

            output = encoded;
            return true;
        }

        private void ApplyGain(float targetGain, bool limiter)
        {
            float peak = 0f;
            for (int i = 0; i < FrameSize; i++)
            {
                float abs = Math.Abs(pcm[i]);
                if (abs > peak)
                    peak = abs;
            }

            // Ganancia máxima que mantiene este paquete por debajo del techo.
            float frameLimit = limiter && peak > 1e-6f ? Ceiling / peak : float.MaxValue;
            float wanted = Math.Min(targetGain, frameLimit);

            if (currentGain < 0f)
                currentGain = wanted;

            float startGain = currentGain;
            float endGain = wanted < currentGain
                ? wanted                                                  // ataque inmediato
                : currentGain + ((wanted - currentGain) * ReleaseCoefficient); // recuperación suave

            // Rampa muestra a muestra para evitar chasquidos entre paquetes.
            for (int i = 0; i < FrameSize; i++)
            {
                float g = startGain + ((endGain - startGain) * (i + 1) / FrameSize);
                if (g > frameLimit)
                    g = frameLimit;

                float sample = pcm[i] * g;
                pcm[i] = limiter ? SoftClip(sample) : Clamp(sample);
            }

            currentGain = endGain;
        }

        private static float SoftClip(float x)
        {
            float abs = Math.Abs(x);
            if (abs <= SoftClipKnee)
                return x;

            float range = 1f - SoftClipKnee;
            float shaped = SoftClipKnee + (range * (float)Math.Tanh((abs - SoftClipKnee) / range));
            return x < 0f ? -shaped : shaped;
        }

        private static float Clamp(float x) => x > 1f ? 1f : (x < -1f ? -1f : x);

        public void Dispose()
        {
            ((object)decoder as IDisposable)?.Dispose();
            ((object)encoder as IDisposable)?.Dispose();
            decoder = null;
            encoder = null;
        }
    }
}
