namespace Synapse.App;

internal sealed partial class MainForm
{
    private BeamOutput? beams;
    private string? beamPort;
    private BeamMode selectedShow = BeamMode.Classic;
    private static readonly Dictionary<BeamMode, string> ShowNames = new()
    {
        [BeamMode.Classic] = "Κλασικό",
        [BeamMode.Awakening] = "Η αφύπνιση του δέντρου",
        [BeamMode.Breathing] = "Η αναπνοή του δέντρου",
        [BeamMode.Wave] = "Η μετάδοση της σύναψης",
        [BeamMode.AwakeningBreath] = "Αφύπνιση και αναπνοή"
    };
    private readonly ToolStripStatusLabel beamStatus = new("● Φωτισμός εκτός σύνδεσης  ");
    private readonly AtmosphericComboBox beamPorts = new();
    private readonly AtmosphericButton connectBeam = new() { Text = "Σύνδεση", Enabled = false };
    private readonly AtmosphericButton previewButton = new() { Text = "Προεπισκόπηση" };
    private readonly CheckBox cpBreak = new() { Text = "Baudrate Break (CP2102)", AutoSize = true };
    private readonly Label beamInfo = new() { AutoEllipsis = true, ForeColor = SecondaryText };
    private readonly BeamMeter meter = new();
    private BeamShow? previewShow;
    private BeamScene? previewScene;
    private double[] previewGains = [];
    private readonly byte[] previewFrame = new byte[513];
    private bool beamFailed;

    private void BuildTechnicalPages()
    {
        var tabs = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 2, RowCount = 1 };
        tabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        tabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        var system = new AtmosphericButton { Text = "Ήχος και ESP32", Dock = DockStyle.Fill };
        var lighting = new AtmosphericButton { Text = "Φωτισμός DMX", Dock = DockStyle.Fill };
        tabs.Controls.Add(system, 0, 0);
        tabs.Controls.Add(lighting, 1, 0);
        technicalPanel.Controls.Add(tabs, 0, 0);

        var body = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        var inputs = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        inputs.RowStyles.Add(new RowStyle(SizeType.Absolute, 190));
        inputs.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        inputs.Controls.Add(CreateSystemCard(), 0, 0);
        inputs.Controls.Add(CreateSimulatorCard(), 0, 1);
        var dmx = CreateBeamCard();
        body.Controls.Add(inputs);
        body.Controls.Add(dmx);
        technicalPanel.Controls.Add(body, 0, 1);
        void SelectPage(bool showDmx)
        {
            inputs.Visible = !showDmx;
            dmx.Visible = showDmx;
            system.Text = showDmx ? "Ήχος και ESP32" : "●  Ήχος και ESP32";
            lighting.Text = showDmx ? "●  Φωτισμός DMX" : "Φωτισμός DMX";
        }
        system.Click += (_, _) => SelectPage(false);
        lighting.Click += (_, _) => SelectPage(true);
        dmx.VisibleChanged += (_, _) => { if (!dmx.Visible) StopPreview(); };
        SelectPage(false);
    }

    private Control CreateBeamCard()
    {
        var card = CreateCard();
        var title = CreateHeading("Φωτισμός DMX");
        title.ForeColor = Accent;
        var scenario = new AtmosphericComboBox();
        var caption = new Label { Text = "Φωτιστικό σενάριο", ForeColor = SecondaryText };
        var description = new Label { ForeColor = PrimaryText, AutoEllipsis = true };
        var portLabel = new Label { Text = "Θύρα", AutoSize = true, ForeColor = SecondaryText };
        card.Controls.AddRange([title, beamInfo, portLabel, beamPorts, connectBeam, cpBreak,
            caption, scenario, description, meter, previewButton]);
        var motion = BuildMotionControls();
        var switchPage = new AtmosphericButton { Text = "Κίνηση  ›" };
        card.Controls.AddRange([motion, switchPage]);
        motion.BringToFront();
        bool showMotion = false;
        switchPage.Click += (_, _) =>
        {
            showMotion = !showMotion;
            foreach (Control control in new Control[] { beamInfo, portLabel, beamPorts, connectBeam,
                cpBreak, caption, scenario, description }) control.Visible = !showMotion;
            motion.Visible = showMotion;
            switchPage.Text = showMotion ? "‹  Φωτισμός" : "Κίνηση  ›";
            UpdateBeamStatus();
        };
        void LayoutCard()
        {
            int Px(int n) => card.LogicalToDeviceUnits(n);
            int x = Px(18), w = Math.Max(1, card.ClientSize.Width - 2 * x);
            title.Location = new Point(x, Px(12));
            switchPage.SetBounds(x + w - Px(110), Px(6), Px(110), Px(29));
            motion.SetBounds(x, Px(40), w, Px(199));
            beamInfo.SetBounds(x, Px(40), w, Px(22));
            portLabel.Location = new Point(x, Px(71));
            beamPorts.SetBounds(x + Px(48), Px(66), Math.Max(1, w - Px(169)), Px(28));
            connectBeam.SetBounds(x + w - Px(112), Px(64), Px(112), Px(30));
            cpBreak.Location = new Point(x, Px(101));
            caption.SetBounds(x, Px(134), w, Px(19));
            scenario.SetBounds(x, Px(155), w, Px(28));
            description.SetBounds(x, Px(190), w, Px(48));
            meter.SetBounds(x, Px(240), w, Px(100));
            previewButton.SetBounds(x, Px(352), w, Px(33));
        }
        card.Resize += (_, _) => LayoutCard();
        LayoutCard();
        foreach (var name in ShowNames.Values) scenario.Items.Add(name);
        scenario.SelectedIndexChanged += (_, _) =>
        {
            selectedShow = ShowNames.Single(pair => pair.Value == scenario.SelectedItem as string).Key;
            description.Text = selectedShow switch
            {
                BeamMode.Awakening => "Οι δέσμες ανάβουν διαδοχικά μέσα σε τρία δευτερόλεπτα.",
                BeamMode.Breathing => "Το φως αναπνέει από 70% έως 100% σε κύκλους έξι δευτερολέπτων.",
                BeamMode.Wave => "Ένα κύμα φωτός περνά από δέσμη σε δέσμη και καταλήγει σε κοινή αναπνοή.",
                BeamMode.AwakeningBreath => "Οι δέσμες ανάβουν μία μία και μετά αναπνέουν μαζί.",
                _ => "Στο επίπεδο 7 οι δέσμες φωτίζουν μαζί και σβήνουν ομαλά όταν πέσει το επίπεδο."
            };
            if (beams != null) beams.Mode = selectedShow;
            if (previewShow != null) StartPreview();
        };
        scenario.SelectedIndex = 0;
        beamPorts.DropDown += (_, _) => RefreshBeamPorts();
        beamPorts.SelectedIndexChanged += (_, _) => UpdateBeamStatus();
        connectBeam.Click += (_, _) =>
        {
            if (beams != null) beams.Stop();
            else if (beamPorts.SelectedItem is string port && serialConnectionExpected && !calibrationActive)
                ConnectBeams(port);
            UpdateBeamStatus();
        };
        previewButton.Click += (_, _) =>
        {
            if (previewShow == null) StartPreview();
            else StopPreview();
            UpdateBeamStatus();
        };
        UpdateBeamStatus();
        return card;
    }

    private void RefreshBeamPorts()
    {
        if (beams != null) return;
        try
        {
            var selected = beamPorts.SelectedItem;
            beamPorts.Items.Clear();
            foreach (var port in System.IO.Ports.SerialPort.GetPortNames())
                if (!string.Equals(port, portCombo.Text, StringComparison.OrdinalIgnoreCase))
                    beamPorts.Items.Add(port);
            if (selected != null && beamPorts.Items.Contains(selected)) beamPorts.SelectedItem = selected;
        }
        catch (Exception ex) { AddLog("DMX: " + ex.Message); }
    }

    private static BeamScene ReadScene() =>
        new(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "beam350_profiles.json")));

    private void StartPreview()
    {
        if (beams != null) return;
        try
        {
            previewScene = ReadScene();
            previewMotion = new BeamMotion(previewScene.Count);
            previewShow = new BeamShow(previewScene.Count);
            previewGains = new double[previewScene.Count];
            previewShow.Update(previewGains, Environment.TickCount64, 7, true, selectedShow);
        }
        catch (Exception ex)
        {
            StopPreview();
            MessageBox.Show(this, ex.Message, "Προεπισκόπηση DMX");
        }
    }

    private void StopPreview()
    {
        if (previewMotion == null) return;
        motionEnabled.Checked = false;
        previewMotion = null;
        previewScene = null;
        previewShow = null;
        meter.Clear();
    }

    private void ConnectBeams(string port)
    {
        try
        {
            var scene = ReadScene();
            if (MessageBox.Show(this,
                $"DMX: {port} • {scene.Name} • {scene.Count} μονάδες\n" +
                "Με τη σύνδεση οι κεφαλές μπορεί να κινηθούν στις θέσεις του προφίλ.\n" +
                "Έχεις ελέγξει τη θύρα και τις θέσεις; Ενεργοποίηση στο επίπεδο 7;",
                "Synapse V2_DMX", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            if (!serialConnectionExpected || calibrationActive || isClosing ||
                string.Equals(port, portCombo.Text, StringComparison.OrdinalIgnoreCase) ||
                beams is { Worker.IsCompleted: false }) return;
            StopPreview();
            beamFailed = false;
            beamPort = port;
            beams = new BeamOutput(port, cpBreak.Checked, scene) { Mode = selectedShow };
            beams.Start();
            AddLog($"DMX: {port} • {scene.Name} • {scene.Count} μονάδες");
        }
        catch (Exception ex)
        {
            AddLog("DMX: " + ex.Message);
            MessageBox.Show(this, ex.Message, "DMX • Αδυναμία σύνδεσης");
        }
    }

    private void UpdateBeamStatus()
    {
        if (beams is { Worker.IsCompleted: true })
        {
            var error = beams.Error;
            beamFailed = error != null;
            AddLog(error == null ? "DMX: OFF" : "DMX: " + error);
            beams = null;
            motionEnabled.Checked = false;
            meter.Clear();
        }
        bool active = beams != null;
        UpdateMotionControls();
        bool preview = previewShow != null;
        bool ready = serialConnectionExpected && !calibrationActive;
        beamPorts.Enabled = ready && !active && !preview;
        cpBreak.Enabled = !active && !preview;
        connectBeam.Text = active ? "Αποσύνδεση" : "Σύνδεση";
        connectBeam.Enabled = active || (beamPorts.Enabled && beamPorts.SelectedItem is string port &&
            !string.Equals(port, portCombo.Text, StringComparison.OrdinalIgnoreCase));
        previewButton.Enabled = !active;
        previewButton.Text = preview ? "Διακοπή προεπισκόπησης" : "Προεπισκόπηση • μόνο στην οθόνη";
        var status = beams switch
        {
            null when beamFailed => ("Σφάλμα DMX", Error),
            null => ("Φωτισμός εκτός σύνδεσης", SecondaryText),
            { Online: false } => ("Σύνδεση DMX…", SecondaryText),
            { Lit: true } => ("Φωτισμός ενεργός", Accent),
            _ => ("Φωτισμός σε αναμονή", Success)
        };
        beamStatus.Text = $"● {status.Item1}  ";
        beamStatus.ForeColor = status.Item2;
        beamInfo.ForeColor = preview ? Accent : status.Item2;
        if (previewShow != null && previewScene != null && previewMotion != null)
        {
            beamInfo.Text = $"Προεπισκόπηση • χωρίς αποστολή • {previewScene.Count} Beam";
            previewShow.Update(previewGains, Environment.TickCount64, 7, true, selectedShow);
            previewScene.Render(previewFrame, previewGains);
            previewMotion.Update(Environment.TickCount64, true, true, CurrentMotion());
            meter.Display(previewScene.Count, i => previewScene.Dimmer(previewFrame, i),
                i => (int)Math.Round(previewMotion.Positions[i] * 100));
        }
        else if (beams != null)
        {
            beamInfo.Text = $"{status.Item1} • {beamPort} • {beams.Count} Beam";
            meter.Display(beams.Count, beams.SentDimmer, beams.Position);
        }
        else beamInfo.Text = beamFailed ? "Σφάλμα DMX • Δες την καταγραφή" :
            ready ? "Επίλεξε τη θύρα του DMX" : "Για σύνδεση χρειάζεται ενεργό ESP32 εκτός βαθμονόμησης.";
    }
}
