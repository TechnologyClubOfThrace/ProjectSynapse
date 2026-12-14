using System.Text.Json;

namespace Synapse.App;

internal sealed class BeamScene
{
    private readonly byte[] preset = new byte[513];
    private readonly List<int> dimmers = new();
    private readonly Dictionary<int, BeamPath> paths = new();
    public int CalibratedCount => paths.Count;
    public bool CanMove(int index) => paths.ContainsKey(dimmers[index] - 4);

    public void ApplyMotion(byte[] frame, double[] positions)
    {
        for (int i = 0; i < dimmers.Count; i++)
        {
            int address = dimmers[i] - 4;
            if (paths.TryGetValue(address, out var path))
                path.Apply(frame, address, positions[i]);
        }
    }
    public string Name { get; }
    public int Count => dimmers.Count;

    // Μετράμε την τιμή του dimmer στο frame, όχι την απόκριση του προβολέα.
    public byte Dimmer(byte[] frame, int index) => frame[dimmers[index]];

    public BeamScene(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Name = root.GetProperty("last_profile").GetString() ?? throw new InvalidDataException();
        var units = root.GetProperty("profiles").GetProperty(Name).GetProperty("units");
        var occupied = new bool[513];
        foreach (var unit in units.EnumerateObject())
        {
            if (!int.TryParse(unit.Name, out int address) || address is < 1 or > 491)
                throw new InvalidDataException("Μη έγκυρη διεύθυνση DMX.");
            var channels = unit.Value.GetProperty("channels");
            for (int ch = 1; ch <= 22; ch++)
            {
                int slot = address + ch - 1;
                if (occupied[slot]) throw new InvalidDataException("Επικάλυψη καναλιών DMX.");
                occupied[slot] = true;
                var value = channels.GetProperty(ch.ToString()).GetByte();
                // Ποτέ εντολές Reset ή Lamp από αποθηκευμένο προφίλ.
                preset[slot] = ch is 17 or 18 ? (byte)0 : value;
            }
            dimmers.Add(address + 4);
            var path = BeamPath.Read(unit.Value, preset[address], preset[address + 1]);
            if (path != null) paths.Add(address, path);
        }
        if (Count == 0) throw new InvalidDataException("Κενό προφίλ DMX.");
        dimmers.Sort();
    }

    public void Render(byte[] frame, ReadOnlySpan<double> gains)
    {
        preset.CopyTo(frame, 0);
        for (int i = 0; i < dimmers.Count; i++)
        {
            int dim = dimmers[i];
            frame[dim] = (byte)Math.Round(preset[dim] * gains[i]);
            // Το shutter δεν περνά από ενδιάμεσες τιμές strobe.
            if (frame[dim] == 0) frame[dim + 1] = 0;
        }
    }
}

internal sealed class BeamFade
{
    private long last, holdUntil;
    private double gain;
    private bool full;

    public double Update(long now, int level, bool valid, int releaseMs = 2000)
    {
        if (!valid)
        {
            full = false;
            last = holdUntil = now;
            return gain = 0;
        }

        // Πρώτα υπολογίζουμε την προηγούμενη κλίση μέχρι τη στιγμή της αλλαγής.
        if (full)
            gain = Math.Min(1, gain + (now - last) / 1000d);
        else
            gain = Math.Max(0, gain - Math.Max(0, now - Math.Max(last, holdUntil)) / (double)releaseMs);
        if (full && level != 7) holdUntil = now + 500;
        full = level == 7;
        last = now;
        return gain;
    }
}

internal enum BeamMode { Classic, Awakening, Breathing, Wave, AwakeningBreath }

internal sealed class BeamShow(int count)
{
    private readonly BeamFade fade = new();
    private readonly double[] shape = new double[count];
    private readonly double[] previous = new double[count];
    private BeamMode mode;
    private long last, elapsed;
    private bool advancing, visible;
    private double blend = 1;

    public void Update(Span<double> gains, long now, int level, bool valid, BeamMode requested)
    {
        bool sequential = mode is BeamMode.Awakening or BeamMode.AwakeningBreath;
        double master = fade.Update(now, level, valid, sequential ? 4000 : 2000);
        long step = advancing ? now - last : 0;
        last = now;
        advancing = valid && level == 7;
        if (master == 0)
        {
            elapsed = 0;
            mode = requested;
            blend = 1;
            visible = false;
            gains.Clear();
            return;
        }

        // Στο σύντομο χάσιμο επαφής παγώνει το μοτίβο, όχι το σβήσιμο.
        elapsed += step;
        if (requested != mode && advancing)
        {
            shape.CopyTo(previous, 0);
            blend = visible ? 0 : 1;
            mode = requested;
        }
        else blend = Math.Min(1, blend + step / 1000d);
        for (int i = 0; i < count; i++)
        {
            double target = Intensity(i);
            shape[i] = previous[i] * (1 - blend) + target * blend;
            gains[i] = master * shape[i];
        }
        visible = true;
    }

    private double Intensity(int i)
    {
        double position = i / (double)Math.Max(1, count - 1);
        double rise = Math.Clamp((elapsed - 1500 * position) / 1500, 0, 1);
        double opening = rise * rise * (3 - 2 * rise);
        return mode switch
        {
            BeamMode.Awakening => opening,
            BeamMode.Breathing => Breath(elapsed - 1000),
            BeamMode.AwakeningBreath => opening * Breath(elapsed - 3000),
            BeamMode.Wave => opening * Wave(i),
            _ => 1
        };
    }

    private static double Breath(long ms) =>
        .85 + .15 * Math.Cos(Math.Tau * Math.Max(0, ms) / 6000);

    private double Wave(int i)
    {
        // Δύο κύκλοι και σταδιακή σύγκλιση σε κοινή αναπνοή.
        double phase = elapsed / 4000d - i / (double)count;
        double traveling = .65 + .35 * Math.Cos(Math.Tau * phase);
        double sync = Math.Clamp((elapsed - 6000) / 2000d, 0, 1);
        return traveling * (1 - sync) + sync * Breath(elapsed - 8000);
    }
}
