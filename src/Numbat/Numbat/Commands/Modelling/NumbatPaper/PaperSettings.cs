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

        /// <summary>Adds a text such as "A1 landscape · 1:200" in the sheet's lower right corner.</summary>
        public bool Label { get; set; }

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
            p.SetBool(Prefix + "label", Label);
        }
    }
}
