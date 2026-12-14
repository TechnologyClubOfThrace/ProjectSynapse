using System.Text.Json;

namespace Synapse.App;

internal enum MotionMode { Static, Growth, Breath, Synapse, Embrace }
internal sealed record MotionSettings(MotionMode Mode, int Speed, int Range)
{
    public static readonly MotionSettings Off = new(MotionMode.Static, 0, 0);
}

// Η διαδρομή ακολουθεί δύο τμήματα: βάση → κέντρο → κορυφή.
// Δεν επιτρέπουμε αυθαίρετες κινήσεις μέσα στο ορθογώνιο των ορίων.
internal sealed class BeamPath
{
    private readonly record struct Point(byte Pan, byte Tilt);
    private readonly Point bottom, center, top;

    private BeamPath(Point bottom, Point center, Point top)
    {
        this.bottom = bottom;
        this.center = center;
        this.top = top;
    }

    public static BeamPath? Read(JsonElement unit, byte pan, byte tilt)
    {
        if (!unit.TryGetProperty("motion", out var motion) || motion.ValueKind != JsonValueKind.Object ||
            !motion.TryGetProperty("enabled", out var enabled) || enabled.ValueKind != JsonValueKind.True ||
            !motion.TryGetProperty("calibrated", out var calibrated) || calibrated.ValueKind != JsonValueKind.True)
            return null;
        try
        {
            var limits = motion.GetProperty("limits");
            byte minX = limits.GetProperty("panMin").GetByte(), maxX = limits.GetProperty("panMax").GetByte();
            byte minY = limits.GetProperty("tiltMin").GetByte(), maxY = limits.GetProperty("tiltMax").GetByte();
            Point ReadPoint(string key)
            {
                var point = motion.GetProperty(key);
                return new(point.GetProperty("pan").GetByte(), point.GetProperty("tilt").GetByte());
            }
            bool Within(Point p) => p.Pan >= minX && p.Pan <= maxX && p.Tilt >= minY && p.Tilt <= maxY;
            var a = ReadPoint("base");
            var b = ReadPoint("center");
            var c = ReadPoint("top");
            if (b != new Point(pan, tilt) || a == b || b == c || a == c ||
                !Within(a) || !Within(b) || !Within(c)) return null;
            return new BeamPath(a, b, c);
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    public void Apply(byte[] frame, int address, double position)
    {
        var end = position < 0 ? bottom : top;
        double t = Math.Min(1, Math.Abs(position));
        frame[address] = (byte)Math.Round(center.Pan + (end.Pan - center.Pan) * t);
        frame[address + 1] = (byte)Math.Round(center.Tilt + (end.Tilt - center.Tilt) * t);
    }
}

internal sealed class BeamMotion(int count)
{
    public double[] Positions { get; } = new double[count];
    private long? last;
    private double cycles;
    private MotionMode mode;

    public void Update(long now, bool full, bool valid, MotionSettings settings)
    {
        double seconds = Math.Clamp(now - (last ?? now), 0L, 150L) / 1000d;
        last = now;
        if (!valid) { cycles = 0; return; }
        if (mode != settings.Mode || !full) cycles = 0;
        mode = settings.Mode;
        double period = 16 - 10 * Math.Clamp(settings.Speed, 0, 100) / 100d;
        double amplitude = Math.Clamp(settings.Range, 0, 100) / 100d;
        if (full) cycles += seconds / period;
        for (int i = 0; i < count; i++)
        {
            double phase = Math.Tau * cycles;
            double target = !full ? 0 : amplitude * (mode switch
            {
                MotionMode.Growth => -Math.Cos(phase),
                MotionMode.Breath => Math.Sin(phase),
                MotionMode.Synapse => Math.Sin(phase - Math.Tau * i / count * Math.Max(0, 1 - cycles / 3)),
                MotionMode.Embrace => (i % 2 == 0 ? 1 : -1) * Math.Sin(phase),
                _ => 0
            });
            // Ομαλή αλλαγή σεναρίου ή επιστροφή στο κέντρο, ακόμη και μετά από καθυστέρηση.
            double step = seconds * Math.Tau / period;
            Positions[i] += Math.Clamp(target - Positions[i], -step, step);
        }
    }
}
