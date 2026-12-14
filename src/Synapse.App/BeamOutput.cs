using System.IO.Ports;

namespace Synapse.App;

internal sealed class BeamOutput(string portName, bool baudBreak, BeamScene scene)
{
    private sealed record Sample(int Level, long At);
    private volatile Sample? sample;
    private volatile bool stopping;
    private readonly byte[] frame = new byte[513];
    public volatile string? Error;
    public volatile bool Online;
    public volatile bool Lit;
    public volatile BeamMode Mode;
    public volatile MotionSettings Motion = MotionSettings.Off;
    public int CalibratedCount => scene.CalibratedCount;
    private readonly BeamMotion movement = new(scene.Count);
    private readonly int[] positions = new int[scene.Count];
    public int Position(int i) => Volatile.Read(ref positions[i]);
    public int Count => scene.Count;
    private readonly int[] sent = new int[scene.Count];
    public int SentDimmer(int i) => Volatile.Read(ref sent[i]);
    public Task Worker { get; private set; } = Task.CompletedTask;

    public void Start() => Worker = Task.Run(Run);
    public void Observe(int level) => sample = new(level, Environment.TickCount64);
    public void Blackout() => sample = null;
    public void Stop() => stopping = true;

    private void Run()
    {
        try
        {
            using var port = new SerialPort(portName, 250000, Parity.None, 8, StopBits.Two)
            { WriteTimeout = 300 };
            port.Open();
            var show = new BeamShow(scene.Count);
            var gains = new double[scene.Count];
            while (!stopping)
            {
                var input = sample;
                long now = Environment.TickCount64;
                bool valid = input != null && now - input.At <= SerialHeartbeatPolicy.Timeout.TotalMilliseconds;
                show.Update(gains, now, input?.Level ?? 0, valid, Mode);
                movement.Update(now, input?.Level == 7, valid, Motion);
                Send(port, gains);
                Online = true;
            }
            // Κρατάμε τις θέσεις, κλείνουμε μόνο dimmer και shutter.
            Array.Clear(gains);
            for (int i = 0; i < 3; i++) Send(port, gains);
        }
        catch (Exception ex)
        {
            Error = ex.Message;
        }
        finally { Online = Lit = false; }
    }

    private void Send(SerialPort port, double[] gains)
    {
        scene.Render(frame, gains);
        scene.ApplyMotion(frame, movement.Positions);
        if (baudBreak)
        {
            port.BaudRate = 57600;
            port.Write(frame, 0, 1);
            port.BaseStream.Flush();
            Thread.Sleep(3);
            port.BaudRate = 250000;
        }
        else
        {
            port.BreakState = true;
            Thread.Sleep(1);
            port.BreakState = false;
            Thread.Sleep(1);
        }
        port.Write(frame, 0, frame.Length);
        port.BaseStream.Flush();
        bool lit = false;
        for (int i = 0; i < sent.Length; i++)
        {
            byte value = scene.Dimmer(frame, i);
            Volatile.Write(ref sent[i], value);
            int position = scene.CanMove(i) ? (int)Math.Round(100 * movement.Positions[i]) : 0;
            Volatile.Write(ref positions[i], position);
            lit |= value != 0;
        }
        Lit = lit;
        Thread.Sleep(35);
    }
}
