using System;
using System.Globalization;
using System.Linq;
using Eto.Forms;
using Numbat.UI;
using Rhino;

namespace Numbat.Commands.Modelling.NumbatPaper
{
    /// <summary>
    /// The popup before placing: sheet size, orientation, scale and label. Shows the sheet's size in the model as the
    /// inputs change. Returns the chosen settings, or null when cancelled.
    /// </summary>
    internal static class PaperDialog
    {
        public static readonly double[] Scales = { 1, 10, 20, 50, 100, 200, 250, 500, 1000, 2000, 2500, 5000 };

        private static readonly PaperSize[] Sizes = (PaperSize[])Enum.GetValues(typeof(PaperSize));

        public static PaperSettings Ask(Window owner, RhinoDoc doc, PaperSettings current)
        {
            Display.Load();
            PaperSettings s = current.Clone();
            var dialog = new KitDialog<PaperSettings>($"{PaperInfo.Name} – Sheet");

            var size = new KitSegmented(Sizes.Select(z => z == PaperSize.Custom ? "Custom" : z.ToString()), Array.IndexOf(Sizes, s.Size));
            var orientation = new KitSegmented(new[] { "Portrait", "Landscape" }, s.Landscape ? 1 : 0);
            var width = new TextBox { Width = 72, TextAlignment = TextAlignment.Right };
            var height = new TextBox { Width = 72, TextAlignment = TextAlignment.Right };
            var scale = new ComboBox { Width = 120, AutoComplete = false, ToolTip = "Pick a scale or type your own, as 1:N or N." };
            foreach (double n in Scales) scale.Items.Add(PaperSolver.FormatScale(n));
            scale.Text = PaperSolver.FormatScale(s.Scale);
            var label = new KitSwitch("Add a label", s.Label)
            {
                ToolTip = "Writes the sheet's size, orientation and scale in its lower right corner, " +
                          $"{PaperSolver.LabelHeightMm:0} mm high on paper, grouped with the outline.",
            };
            Label inModel = KitForm.Caption(string.Empty);
            Label error = KitForm.Error();
            var (ok, cancel) = dialog.StandardButtons("Place");

            // Read the inputs into s. Returns the problem, or null when everything is usable.
            string Read()
            {
                s.Size = Sizes[size.SelectedIndex];
                s.Landscape = orientation.SelectedIndex == 1;
                s.Label = label.Checked;
                if (s.Size == PaperSize.Custom)
                {
                    double? w = PaperSolver.ParseNumber(width.Text), h = PaperSolver.ParseNumber(height.Text);
                    if (!w.HasValue || !h.HasValue || !PaperSolver.IsValidPaperLength(w.Value) || !PaperSolver.IsValidPaperLength(h.Value))
                        return "Enter a custom size from 1 to 100,000 mm on each side.";
                    s.CustomWidth = w.Value;
                    s.CustomHeight = h.Value;
                }
                // A picked item can reach SelectedIndex before Text, depending on the platform.
                string scaleText = scale.SelectedIndex >= 0 ? scale.Items[scale.SelectedIndex].Text : scale.Text;
                double? n = PaperSolver.ParseScale(scaleText);
                if (!n.HasValue) return "Enter a scale as 1:N (for example 1:200) or N.";
                s.Scale = n.Value;
                return null;
            }

            // Custom boxes show the A size's dimensions (greyed) when a standard sheet is picked.
            void ShowSize()
            {
                bool custom = Sizes[size.SelectedIndex] == PaperSize.Custom;
                width.Enabled = height.Enabled = custom;
                (double a, double b) = custom ? (s.CustomWidth, s.CustomHeight) : PaperSolver.SeriesA(Sizes[size.SelectedIndex]);
                width.Text = a.ToString("0.#", CultureInfo.CurrentCulture);
                height.Text = b.ToString("0.#", CultureInfo.CurrentCulture);
            }

            void Update()
            {
                string problem = Read();
                error.Text = problem ?? " ";
                ok.Enabled = problem == null;
                if (problem != null) return;
                (double w, double h) = PaperSolver.ModelSize(s, doc);
                inModel.Text = $"{PaperSolver.FormatLength(w, doc)} × {PaperSolver.FormatLength(h, doc)}";
            }

            size.SelectedIndexChanged += (o, e) => { ShowSize(); Update(); };
            orientation.SelectedIndexChanged += (o, e) => Update();
            width.TextChanged += (o, e) => { if (width.Enabled) Update(); };
            height.TextChanged += (o, e) => { if (height.Enabled) Update(); };
            scale.TextChanged += (o, e) => Update();
            scale.SelectedIndexChanged += (o, e) => Update();
            label.CheckedChanged += (o, e) => Update();

            ok.Click += (o, e) =>
            {
                string problem = Read();
                if (problem == null) dialog.Close(s);
                else error.Text = problem;
            };
            cancel.Click += (o, e) => dialog.Close(null);

            ShowSize();
            Update();

            dialog.SetContent(
                KitForm.Rows(
                    KitForm.Row("Sheet", size),
                    KitForm.Row(null, KitForm.HStack(width, KitForm.Caption("×"), height, KitForm.Caption("mm on paper"))),
                    KitForm.Row("Orientation", orientation),
                    KitForm.Row("Scale", scale),
                    KitForm.Row(null, label),
                    KitForm.Row("In the model", inModel),
                    KitForm.Row(null, error)),
                new Control[] { cancel, ok });

            return dialog.ShowModal(owner);
        }
    }
}
