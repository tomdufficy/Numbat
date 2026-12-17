namespace Numbat.Commands.Modelling.NumbatPaper
{
    /// <summary>Sheet sizes offered: the ISO 216 A series and a custom size.</summary>
    internal enum PaperSize { A0, A1, A2, A3, A4, Custom }

    /// <summary>
    /// The popup's inputs. Sheet sizes are paper millimetres; the solver scales them to model units. Remembered
    /// between sessions in Numbat's plugin settings (prefix <c>paper.</c>).
    /// </summary>
    internal sealed class PaperSettings
    {
        private const string Prefix = "paper.";

        public PaperSize Size { get; set; } = PaperSize.A1;

        /// <summary>True: long side horizontal.</summary>
        public bool Landscape { get; set; } = true;

        /// <summary>The N of 1:N.</summary>
        public double Scale { get; set; } = 200;

        /// <summary>Custom sheet width and height on paper, in mm (as entered, before orientation).</summary>
        public double CustomWidth { get; set; } = 1000;
        public double CustomHeight { get; set; } = 700;

        /// <summary>Margin on paper, in mm, between the sheet's edge and the printable area. 0: no inner rectangle.</summary>
        public double Padding { get; set; } = 10;

        /// <summary>Plane the sheets are placed on: a key from <see cref="PaperPlanes"/>.</summary>
        public string Plane { get; set; } = PaperPlanes.Top;

        /// <summary>Makes a layout with a detail at the scale for each sheet.</summary>
        public bool Layouts { get; set; } = true;

        /// <summary>Start of each sheet's name, before its number. Empty: the sheet size, e.g. "A1-".</summary>
        public string NamePrefix { get; set; } = string.Empty;

        /// <summary>Writes the sheet's name next to it, above its top left corner.</summary>
        public bool Label { get; set; } = true;

        public PaperSettings Clone() => (PaperSettings)MemberwiseClone();

        public static PaperSettings Load()
        {
            var s = new PaperSettings();
            var p = NumbatPlugin.Instance.Settings;
            int size = p.GetInteger(Prefix + "size", (int)s.Size);
            if (size >= 0 && size <= (int)PaperSize.Custom) s.Size = (PaperSize)size;
            s.Landscape = p.GetBool(Prefix + "landscape", s.Landscape);
            double scale = p.GetDouble(Prefix + "scale", s.Scale);
            if (PaperSolver.IsValidScale(scale)) s.Scale = scale;
            double w = p.GetDouble(Prefix + "customWidth", s.CustomWidth);
            double h = p.GetDouble(Prefix + "customHeight", s.CustomHeight);
            if (PaperSolver.IsValidPaperLength(w)) s.CustomWidth = w;
            if (PaperSolver.IsValidPaperLength(h)) s.CustomHeight = h;
            double padding = p.GetDouble(Prefix + "padding", s.Padding);
            if (PaperSolver.IsValidPadding(s, padding)) s.Padding = padding;
            s.Plane = p.GetString(Prefix + "plane", s.Plane);
            s.Layouts = p.GetBool(Prefix + "layouts", s.Layouts);
            s.NamePrefix = p.GetString(Prefix + "namePrefix", s.NamePrefix);
            s.Label = p.GetBool(Prefix + "label", s.Label);
            return s;
        }

        public void Save()
        {
            var p = NumbatPlugin.Instance.Settings;
            p.SetInteger(Prefix + "size", (int)Size);
            p.SetBool(Prefix + "landscape", Landscape);
            p.SetDouble(Prefix + "scale", Scale);
            p.SetDouble(Prefix + "customWidth", CustomWidth);
            p.SetDouble(Prefix + "customHeight", CustomHeight);
            p.SetDouble(Prefix + "padding", Padding);
            p.SetString(Prefix + "plane", Plane ?? PaperPlanes.Top);
            p.SetBool(Prefix + "layouts", Layouts);
            p.SetString(Prefix + "namePrefix", NamePrefix ?? string.Empty);
            p.SetBool(Prefix + "label", Label);
        }
    }
}
