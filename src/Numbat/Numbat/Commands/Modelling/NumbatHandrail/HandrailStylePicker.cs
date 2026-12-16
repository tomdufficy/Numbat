using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Eto.Drawing;
using Eto.Forms;
using Numbat.UI;

namespace Numbat.Commands.Modelling.NumbatHandrail
{
    /// <summary>
    /// The style picker: tiles with a small axonometric drawing of each style and its name. It starts large (two
    /// columns, three rows) while the user is choosing; after a click it slides into a compact strip (three columns, two
    /// rows) to make room for the options. Click (or Tab to a tile and press Space) to choose; Enter is left to the
    /// window, so it bakes. The drawings are PNGs rendered by previews/thumbs.mjs, one set per theme, chosen at paint time.
    /// </summary>
    internal sealed class HandrailStylePicker : KitCanvas
    {
        private const float Gap = 8;
        private const float TilePad = 6;
        private const float NameH = 18;
        private const float ImageAspect = 336f / 204f;
        private const double AnimationSeconds = 0.22;

        private static readonly Dictionary<string, Bitmap> Images = new Dictionary<string, Bitmap>();

        private readonly float _width;
        private HandrailStyle _selected;
        private bool _compact;
        private float _t; // 0 = large, 1 = compact; in between while sliding
        private UITimer _timer;
        private DateTime _start;

        /// <summary>The chosen style changed.</summary>
        public event EventHandler SelectedChanged;

        /// <summary>A tile was clicked, even the one already chosen: the user has made their choice.</summary>
        public event EventHandler Picked;

        /// <summary>The slide between the large and the compact layout finished.</summary>
        public event EventHandler LayoutChanged;

        /// <param name="width">Width in design px.</param>
        public HandrailStylePicker(float width, HandrailStyle selected, bool compact)
        {
            _width = width;
            _selected = selected;
            _compact = compact;
            _t = compact ? 1 : 0;
            UpdateSize();
        }

        protected override bool EnterClicks => false;

        protected override bool DrawnTips => true;

        public HandrailStyle Selected
        {
            get => _selected;
            set
            {
                if (value == _selected) return;
                _selected = value;
                Invalidate();
                SelectedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>True for the compact strip; setting it slides the tiles there.</summary>
        public bool Compact
        {
            get => _compact;
            set
            {
                if (value == _compact) return;
                _compact = value;
                if (_timer == null)
                {
                    _timer = new UITimer { Interval = 1.0 / 60 };
                    _timer.Elapsed += (s, e) => Step();
                }
                _start = DateTime.Now;
                _timer.Start();
            }
        }

        private void Step()
        {
            double f = Math.Min(1, (DateTime.Now - _start).TotalSeconds / AnimationSeconds);
            double eased = 1 - Math.Pow(1 - f, 3);
            _t = (float)(_compact ? eased : 1 - eased);
            UpdateSize();
            if (f >= 1)
            {
                _timer.Stop();
                LayoutChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Re-reads the interface size.</summary>
        public void UpdateSize()
        {
            Size = new Size((int)Math.Ceiling(_width * S), (int)Math.Ceiling(HeightAt(_t) * S));
            Invalidate();
        }

        // ---- layout ---------------------------------------------------------------------------------

        private static int Columns(bool compact) => compact ? 3 : 2;

        private float TileW(bool compact) => (_width - Gap * (Columns(compact) - 1)) / Columns(compact);

        private float ImageH(bool compact) => (TileW(compact) - 2 * TilePad) / ImageAspect;

        private float TileH(bool compact) => TilePad + ImageH(compact) + 4 + NameH + TilePad - 4;

        private RectangleF Tile(int i, bool compact)
        {
            int cols = Columns(compact), row = i / cols, col = i % cols;
            return new RectangleF(col * (TileW(compact) + Gap), row * (TileH(compact) + Gap), TileW(compact), TileH(compact));
        }

        private float LayoutHeight(bool compact)
        {
            int cols = Columns(compact);
            int rows = (HandrailStyles.All.Count + cols - 1) / cols;
            return rows * TileH(compact) + (rows - 1) * Gap + 4; // room for the focus ring below the last row
        }

        private float HeightAt(float t) => Lerp(LayoutHeight(false), LayoutHeight(true), t);

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static RectangleF Lerp(RectangleF a, RectangleF b, float t) =>
            new RectangleF(Lerp(a.X, b.X, t), Lerp(a.Y, b.Y, t), Lerp(a.Width, b.Width, t), Lerp(a.Height, b.Height, t));

        // ---- painting -------------------------------------------------------------------------------

        protected override void PaintContent(Graphics g)
        {
            KitPalette c = Kit.Colours;
            for (int i = 0; i < HandrailStyles.All.Count; i++)
            {
                HandrailStyles.Info info = HandrailStyles.All[i];
                RectangleF r = Lerp(Tile(i, false), Tile(i, true), _t);
                string id = "style-" + info.Id;
                PartState st = StateOf(id);
                bool on = info.Style == _selected;

                Color fill = on ? c.AccentWeak : st.Hover ? c.Surface : c.Surface2;
                KitPaint.Fill(g, r, Kit.RadiusCard, fill);
                KitPaint.Stroke(g, r, Kit.RadiusCard, on ? c.Accent : st.Hover ? c.Outline : c.Border, on ? 2 : 1);

                float imageH = (r.Width - 2 * TilePad) / ImageAspect;
                var img = new RectangleF(r.X + TilePad, r.Y + TilePad, r.Width - 2 * TilePad, imageH);
                Bitmap bmp = Image(info.Id, c.IsDark);
                if (bmp != null) g.DrawImage(bmp, img);

                Font font = on ? KitFonts.Label : KitFonts.Body;
                string name = KitPaint.Fit(font, info.Name, r.Width - 2 * TilePad);
                float nameW = KitPaint.Measure(font, name).Width;
                KitPaint.TextMiddle(g, font, on ? c.Accent : c.Text, r.X + (r.Width - nameW) / 2, img.Bottom + 2, NameH, name);

                if (st.Focused) KitPaint.FocusRing(g, r, Kit.RadiusCard);
                HandrailStyle style = info.Style;
                AddTarget(id, r, () =>
                {
                    Selected = style;
                    Picked?.Invoke(this, EventArgs.Empty);
                }, null, $"{info.Name}: {info.Description}");
            }
        }

        /// <summary>A style's drawing for the theme, loaded once from the plugin's resources.</summary>
        private static Bitmap Image(string id, bool dark)
        {
            string name = $"hr-{id}-{(dark ? "dark" : "light")}.png";
            if (Images.TryGetValue(name, out Bitmap bmp)) return bmp;
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Numbat.Handrail." + name))
                    bmp = s == null ? null : new Bitmap(s);
            }
            catch (Exception)
            {
                bmp = null; // a missing drawing leaves the tile with its name only
            }
            Images[name] = bmp;
            return bmp;
        }
    }
}
