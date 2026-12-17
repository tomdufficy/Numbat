using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Eto.Forms;
using Numbat.UI;
using Rhino;

namespace Numbat.Commands.Modelling.NumbatPaper
{
    /// <summary>
    /// The popup before placing: sheet size, orientation, scale, padding, plane, layouts, name and label. Shows the
    /// sheet's size in the model and the next sheet's name as the inputs change. Returns the chosen settings, or null
    /// when cancelled.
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

            var size = new DropDown { Width = 120 };
            foreach (PaperSize z in Sizes) size.Items.Add(z == PaperSize.Custom ? "Custom" : z.ToString());
            size.SelectedIndex = Array.IndexOf(Sizes, s.Size);
            var orientation = new KitSegmented(new[] { "Portrait", "Landscape" }, s.Landscape ? 1 : 0);
            var width = new TextBox { Width = 72, TextAlignment = TextAlignment.Right };
            var height = new TextBox { Width = 72, TextAlignment = TextAlignment.Right };
            var scale = new ComboBox { Width = 120, AutoComplete = false, ToolTip = "Pick a scale or type your own, as 1:N or N." };
            foreach (double n in Scales) scale.Items.Add(PaperSolver.FormatScale(n));
            scale.Text = PaperSolver.FormatScale(s.Scale);
            var padding = new TextBox
            {
                Width = 72,
                TextAlignment = TextAlignment.Right,
                Text = s.Padding.ToString("0.#", CultureInfo.CurrentCulture),
                ToolTip = "Margin between the sheet's edge and the printable area, for the printer. " +
                          "The layout's detail fills the printable area. 0: no inner rectangle.",
            };

            List<(string key, string text)> planes = PaperPlanes.Choices(doc);
            var plane = new DropDown
            {
                ToolTip = "The plane the sheets are placed on. Each layout looks straight down onto it, " +
                          "with the sheet's top edge at the top of the page.",
            };
            foreach (var p in planes) plane.Items.Add(p.text);
            plane.SelectedIndex = Math.Max(0, planes.FindIndex(p => p.key == s.Plane));

            var layouts = new KitSwitch("Make a layout for each sheet", s.Layouts)
            {
                ToolTip = "A layout the size of the paper, with one locked detail at the scale that fills the printable area.",
            };
            var prefix = new TextBox
            {
                Width = 120,
                Text = s.NamePrefix ?? string.Empty,
                PlaceholderText = PaperSolver.NamePrefix(new PaperSettings { Size = s.Size, NamePrefix = string.Empty }),
                ToolTip = "Start of each sheet's name. Sheets are numbered on from the highest number already used with it.",
            };
            Label nextName = KitForm.Caption(string.Empty);
            var label = new KitSwitch("Write the name next to each sheet", s.Label)
            {
                ToolTip = $"Above the sheet's top left corner, {PaperSolver.LabelHeightMm:0} mm high on paper, " +
                          "outside the sheet so it never prints. Grouped with the sheet.",
            };
            Label inModel = KitForm.Caption(string.Empty);
            Label error = KitForm.Error();
            var (ok, cancel) = dialog.StandardButtons("Place");

            // Read the inputs into s. Returns the problem, or null when everything is usable.
            string Read()
            {
                s.Size = Sizes[size.SelectedIndex];
                s.Landscape = orientation.SelectedIndex == 1;
                s.Layouts = layouts.Checked;
                s.Label = label.Checked;
                s.NamePrefix = prefix.Text ?? string.Empty;
                s.Plane = planes[Math.Max(0, plane.SelectedIndex)].key;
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

                double? pad = PaperSolver.ParseNumber(padding.Text);
                if (!pad.HasValue || !PaperSolver.IsValidPadding(s, pad.Value))
                {
                    (double pw, double ph) = PaperSolver.PaperMm(s);
                    double most = Math.Max(0, Math.Floor((Math.Min(pw, ph) - 1) / 2 - 0.05));
                    return $"Enter a padding from 0 to {most:0} mm for this sheet.";
                }
                s.Padding = pad.Value;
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
                prefix.PlaceholderText = PaperSolver.NamePrefix(new PaperSettings { Size = Sizes[size.SelectedIndex], NamePrefix = string.Empty });
            }

            void Update()
            {
                string problem = Read();
                error.Text = problem ?? " ";
                ok.Enabled = problem == null;
                if (problem != null) return;
                (double w, double h) = PaperSolver.ModelSize(s, doc);
                inModel.Text = $"{PaperSolver.FormatLength(w, doc)} × {PaperSolver.FormatLength(h, doc)}";
                if (s.Padding > 0)
                {
                    (double pw, double ph) = PaperSolver.PrintableModelSize(s, doc);
                    inModel.Text += $", printable {PaperSolver.FormatLength(pw, doc)} × {PaperSolver.FormatLength(ph, doc)}";
                }
                string first = PaperSolver.NamePrefix(s);
                nextName.Text = "Next: " + PaperSolver.SheetName(first, PaperLayout.NextNumber(doc, first), s.Scale);
            }

            size.SelectedIndexChanged += (o, e) => { ShowSize(); Update(); };
            orientation.SelectedIndexChanged += (o, e) => Update();
            width.TextChanged += (o, e) => { if (width.Enabled) Update(); };
            height.TextChanged += (o, e) => { if (height.Enabled) Update(); };
            scale.TextChanged += (o, e) => Update();
            scale.SelectedIndexChanged += (o, e) => Update();
            padding.TextChanged += (o, e) => Update();
            plane.SelectedIndexChanged += (o, e) => Update();
            layouts.CheckedChanged += (o, e) => Update();
            prefix.TextChanged += (o, e) => Update();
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
                    KitForm.Row("Padding", KitForm.HStack(padding, KitForm.Caption("mm on paper"))),
                    KitForm.Row("Plane", plane),
                    KitForm.Row(null, layouts),
                    KitForm.Row("Name", KitForm.HStack(prefix, nextName)),
                    KitForm.Row(null, label),
                    KitForm.Row("In the model", inModel),
                    KitForm.Row(null, error)),
                new Control[] { cancel, ok });

            return dialog.ShowModal(owner);
        }
    }
}
