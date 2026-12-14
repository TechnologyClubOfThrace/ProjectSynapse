using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Synapse.Audio;

internal static class MixerCycle
{
    // Μόνο πριν από Play με σταματημένη έξοδο, ποτέ κατά το Resume.
    public static void Prepare(MixingSampleProvider mixer, IReadOnlyList<WaveFileReader> readers,
        IReadOnlyList<SmoothGainSampleProvider> gains)
    {
        if (readers.Count != 5 || gains.Count != readers.Count)
            throw new InvalidOperationException("Expected five synchronized WAV layers.");

        // Το NAudio αφαιρεί τις εισόδους που τελείωσαν. Σε πρόωρο Stop
        // μπορεί να υπάρχουν ακόμη είσοδοι, οπότε τις αφαιρούμε πριν την επανασύνδεση.
        mixer.RemoveAllMixerInputs();
        for (int i = 0; i < readers.Count; i++)
        {
            readers[i].Position = 0;
            gains[i].Reset(0);
            mixer.AddMixerInput(gains[i]);
        }
        if (mixer.MixerInputs.Count() != readers.Count)
            throw new InvalidOperationException("Audio mixer initialization failed.");
    }
}
