namespace Synapse.App;

internal sealed class BeamMeter : Control
{
    private int[] values = new int[4];
    private int[] positions = new int[4];

    public BeamMeter()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        AccessibleName = "Ένταση φωτισμού DMX";
    }

    public void Clear()
    {
        Array.Clear(values);
        Array.Clear(positions);
        Invalidate();
    }

    public void Display(int count, Func<int, int> read, Func<int, int> position)
    {
        bool changed = count != values.Length;
        if (changed)
        {
            values = new int[count];
            positions = new int[count];
        }
        for (int i = 0; i < count; i++)
        {
            int value = read(i);
            changed |= values[i] != value;
            values[i] = value;
            int offset = position(i);
            changed |= positions[i] != offset;
            positions[i] = offset;
        }
        if (changed) Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int width = Width / values.Length;
        int radius = Math.Min(width / 5, Height / 8);
        if (radius < 1) return;
        // Το CH7 είναι θέση τροχού χρωμάτων και όχι τιμή RGB.
        var amber = Color.FromArgb(255, 195, 91);
        using var ring = new Pen(Color.FromArgb(92, 117, 97));
        using var center = new SolidBrush(Color.FromArgb(26, 49, 39));
        for (int i = 0; i < values.Length; i++)
        {
            int x = i * width + width / 2, y = Height / 3 - positions[i] * Height / 700;
            g.DrawLine(ring, x, Height / 6, x, Height / 2);
            int level = values[i];
            using var halo = new SolidBrush(Color.FromArgb(level / 7, amber));
            using var light = new SolidBrush(Color.FromArgb(level, amber));
            int outer = radius * 3 / 2;
            g.FillEllipse(halo, x - outer, y - outer, outer * 2, outer * 2);
            var dot = new Rectangle(x - radius, y - radius, radius * 2, radius * 2);
            g.FillEllipse(center, dot);
            g.FillEllipse(light, dot);
            g.DrawEllipse(ring, dot);
            var label = new Rectangle(i * width, Height * 2 / 3, width, Height / 3);
            string text = $"Beam {i + 1}\n{Math.Round(level * 100d / 255)}%";
            TextRenderer.DrawText(g, text, Font, label, ForeColor, TextFormatFlags.HorizontalCenter);
        }
    }
}
