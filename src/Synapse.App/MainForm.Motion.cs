namespace Synapse.App;

internal sealed partial class MainForm
{
    private readonly AtmosphericComboBox motionMode = new();
    private readonly TrackBar motionSpeed = MotionSlider(60);
    private readonly TrackBar motionRange = MotionSlider(30);
    private readonly CheckBox motionEnabled = new() { AutoSize = true, Text = "Ενεργοποίηση κίνησης" };
    private readonly Label motionHint = new() { ForeColor = SecondaryText, AutoEllipsis = true };
    private BeamMotion? previewMotion;

    private static TrackBar MotionSlider(int value) => new()
    {
        Minimum = 0,
        Maximum = 100,
        Value = value,
        TickStyle = TickStyle.None,
        AutoSize = false,
        BackColor = CardBackground,
        SmallChange = 5,
        LargeChange = 10
    };

    private Panel BuildMotionControls()
    {
        var panel = new Panel { BackColor = CardBackground, Visible = false };
        motionMode.Items.AddRange(["Στατική θέση", "Η ανάπτυξη του δέντρου", "Η αναπνοή του δέντρου",
            "Η νευρωνική σύναψη", "Η αγκαλιά του δέντρου"]);
        motionMode.SelectedIndex = 0;
        var title = new Label { Text = "Σενάριο κίνησης", ForeColor = SecondaryText };
        var speed = new Label();
        var range = new Label();
        motionSpeed.AccessibleName = "Ταχύτητα κίνησης";
        motionRange.AccessibleName = "Εύρος κίνησης";
        panel.Controls.AddRange([title, motionMode, speed, motionSpeed, range, motionRange, motionEnabled, motionHint]);
        panel.Resize += (_, _) =>
        {
            int Px(int n) => panel.LogicalToDeviceUnits(n);
            int w = panel.ClientSize.Width;
            title.SetBounds(0, 0, w, Px(18));
            motionMode.SetBounds(0, Px(18), w, Px(26));
            speed.SetBounds(0, Px(48), w, Px(18));
            motionSpeed.SetBounds(0, Px(66), w, Px(26));
            range.SetBounds(0, Px(93), w, Px(18));
            motionRange.SetBounds(0, Px(111), w, Px(26));
            motionEnabled.Location = new Point(0, Px(139));
            motionHint.SetBounds(0, Px(162), w, Px(36));
        };

        void RefreshMotion()
        {
            speed.Text = $"Ταχύτητα κίνησης   •   Αργή  →  Γρήγορη   {motionSpeed.Value}%";
            range.Text = $"Εύρος κίνησης   •   Μικρό  →  Μεγάλο   {motionRange.Value}%";
            bool moving = motionMode.SelectedIndex > 0;
            motionRange.Enabled = motionSpeed.Enabled = moving;
            if (!moving) motionEnabled.Checked = false;
            if (beams != null) beams.Motion = CurrentMotion();
        }
        motionMode.SelectedIndexChanged += (_, _) => RefreshMotion();
        motionRange.ValueChanged += (_, _) => RefreshMotion();
        motionSpeed.ValueChanged += (_, _) => RefreshMotion();
        motionEnabled.CheckedChanged += (_, _) =>
        {
            if (motionEnabled.Checked && beams != null &&
                MessageBox.Show(this,
                    $"Κίνηση σε {beams.CalibratedCount} από {beams.Count} προβολείς στο επίπεδο 7.\n" +
                    "Έχει ελεγχθεί επιτόπου ολόκληρη η διαδρομή κάθε δέσμης;",
                    "Ενεργοποίηση κίνησης DMX", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                motionEnabled.Checked = false;
            RefreshMotion();
        };
        RefreshMotion();
        return panel;
    }

    private MotionSettings CurrentMotion() => motionEnabled.Checked && motionMode.SelectedIndex > 0
        ? new((MotionMode)motionMode.SelectedIndex, motionSpeed.Value, motionRange.Value)
        : MotionSettings.Off;

    private void UpdateMotionControls()
    {
        bool preview = previewMotion != null;
        bool calibrated = beams is { CalibratedCount: > 0 };
        motionEnabled.Enabled = motionMode.SelectedIndex > 0 && (preview || calibrated);
        motionHint.Text = preview ? "Προσομοίωση διαδρομής • χωρίς αποστολή DMX" :
            beams == null ? "Ξεκίνα προεπισκόπηση ή σύνδεσε το DMX." :
            !calibrated ? "Χωρίς έγκυρη βαθμονόμηση στο JSON • στατική θέση" :
            $"Βαθμονομημένοι προβολείς: {beams.CalibratedCount}/{beams.Count} • Επίπεδο 7";
    }
}
