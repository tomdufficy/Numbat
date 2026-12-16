using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Rhino;

namespace Numbat.Commands.Modelling.NumbatHandrail
{
    /// <summary>
    /// Everything that shapes a handrail. Lengths are in millimetres and converted to model units when the handrail is
    /// built, so the same settings (and presets) work in mm and metre models. Each style keeps its own settings, starting
    /// from <see cref="Defaults"/>; the window remembers them per user.
    /// <para>All fields are listed once in <see cref="Fields"/>, which drives saving, presets and the copy stored on a
    /// baked handrail, so a new field needs one line there.</para>
    /// </summary>
    internal sealed class HandrailSettings
    {
        /// <summary>Clear space under glass panes, inside the base channel, in mm.</summary>
        public const double GlassSeat = 20;

        public HandrailStyle Style;

        // ---- every style
        /// <summary>Top of the top rail (or of the posts, without a top rail) above the floor.</summary>
        public double Height;
        /// <summary>Largest distance between posts (glass: largest pane width), centre to centre.</summary>
        public double Spacing;
        /// <summary>Lowest infill (bars, cables, rails, panel) or the underside of the bottom rail, above the floor.</summary>
        public double FloorGap;
        /// <summary>How the two ends of an open run meet the building.</summary>
        public EndStyle Ends;
        /// <summary>Wall tabs: distance from the wall to the end post's centre, and the tabs' square section.</summary>
        public double TabLength, TabSize;

        /// <summary>Where the posts start, and for raised posts whether feet carry them; for embedded posts how deep.</summary>
        public PostBase PostBase;
        public bool SupportFeet;
        public double EmbedDepth;

        // ---- posts
        public PostShape PostShape;
        /// <summary>Square: side; round: diameter.</summary>
        public double PostSize;

        // ---- top rail (glass: the cap)
        public RailShape TopRail;
        public double TopRailWidth, TopRailHeight, TopRailDiameter;

        // ---- bottom rail
        public bool BottomRail;
        public double BottomRailWidth, BottomRailHeight;

        // ---- bars
        public double BarSize, BarGap;

        // ---- tube
        public int MidRails;
        public double MidRailDiameter;

        // ---- cable
        public double CableDiameter, CableGap;

        // ---- panel
        public double FrameWidth, FrameDepth, SheetThickness, PanelSideGap, PanelTopGap;
        public bool MitredFrame;

        // ---- glass
        public double GlassThickness, PaneGap, ChannelWidth, ChannelHeight;

        // ---- zig-zag
        public double RodDiameter, RodPitch;

        /// <summary>Dimensions (bay lengths, run lengths, height) drawn with the viewport preview. Not part of presets.</summary>
        public bool ShowDimensions = true;

        public HandrailSettings Clone() => (HandrailSettings)MemberwiseClone();

        /// <summary>The starting point for a style: a sensible, buildable handrail you can bake straight away.</summary>
        public static HandrailSettings Defaults(HandrailStyle style)
        {
            var s = new HandrailSettings
            {
                Style = style,
                Height = 1100,
                Spacing = 1200,
                FloorGap = 100,
                PostShape = PostShape.Square,
                PostSize = 40,
                Ends = EndStyle.Post,
                TabLength = 150,
                TabSize = 30,
                PostBase = PostBase.Floor,
                SupportFeet = true,
                EmbedDepth = 150,
                TopRail = RailShape.Box,
                TopRailWidth = 50,
                TopRailHeight = 40,
                TopRailDiameter = 42,
                BottomRail = false,
                BottomRailWidth = 40,
                BottomRailHeight = 20,
                BarSize = 12,
                BarGap = 100,
                MidRails = 2,
                MidRailDiameter = 26,
                CableDiameter = 4,
                CableGap = 80,
                FrameWidth = 30,
                FrameDepth = 30,
                SheetThickness = 4,
                PanelSideGap = 20,
                PanelTopGap = 50,
                MitredFrame = true,
                GlassThickness = 18,
                PaneGap = 10,
                ChannelWidth = 60,
                ChannelHeight = 100,
                RodDiameter = 12,
                RodPitch = 100,
            };
            switch (style)
            {
                case HandrailStyle.Bars:
                    s.BottomRail = true;
                    break;
                case HandrailStyle.Glass:
                    s.TopRailWidth = 30;
                    s.TopRailHeight = 30;
                    break;
                case HandrailStyle.Tube:
                    s.PostShape = PostShape.Round;
                    s.PostSize = 42;
                    s.Spacing = 1500;
                    s.TopRail = RailShape.Round;
                    break;
                case HandrailStyle.Cable:
                    s.TopRailWidth = 60;
                    s.TopRailHeight = 30;
                    break;
                case HandrailStyle.Panel:
                    s.TopRailWidth = 40;
                    s.TopRailHeight = 40;
                    break;
                case HandrailStyle.ZigZag:
                    s.TopRailHeight = 30;
                    s.BottomRail = true;
                    break;
            }
            return s;
        }

        // ---- the field table ----------------------------------------------------------------------

        private sealed class Field
        {
            public string Key;
            public Func<HandrailSettings, string> Get;
            public Action<HandrailSettings, string> Set;
        }

        private static Field D(string key, Func<HandrailSettings, double> get, Action<HandrailSettings, double> set) => new Field
        {
            Key = key,
            Get = s => get(s).ToString("R", CultureInfo.InvariantCulture),
            Set = (s, v) =>
            {
                if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && !double.IsNaN(d) && !double.IsInfinity(d))
                    set(s, d);
            },
        };

        private static Field I(string key, Func<HandrailSettings, int> get, Action<HandrailSettings, int> set) => new Field
        {
            Key = key,
            Get = s => get(s).ToString(CultureInfo.InvariantCulture),
            Set = (s, v) => { if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i)) set(s, i); },
        };

        private static Field B(string key, Func<HandrailSettings, bool> get, Action<HandrailSettings, bool> set) => new Field
        {
            Key = key,
            Get = s => get(s) ? "true" : "false",
            Set = (s, v) => { if (bool.TryParse(v, out bool b)) set(s, b); },
        };

        private static Field E<T>(string key, Func<HandrailSettings, T> get, Action<HandrailSettings, T> set) where T : struct => new Field
        {
            Key = key,
            Get = s => get(s).ToString(),
            Set = (s, v) => { if (Enum.TryParse(v, true, out T e) && Enum.IsDefined(typeof(T), e)) set(s, e); },
        };

        // Keys are part of the preset file format and of baked handrails: never rename one.
        private static readonly Field[] Fields =
        {
            D("height", s => s.Height, (s, v) => s.Height = v),
            D("spacing", s => s.Spacing, (s, v) => s.Spacing = v),
            D("floorGap", s => s.FloorGap, (s, v) => s.FloorGap = v),
            // "wallEnds" is what earlier builds stored (a switch); "ends", read after it, replaces it.
            B("wallEnds", s => s.Ends == EndStyle.Wall, (s, v) => { if (v) s.Ends = EndStyle.Wall; }),
            E("ends", s => s.Ends, (s, v) => s.Ends = v),
            D("tabLength", s => s.TabLength, (s, v) => s.TabLength = v),
            D("tabSize", s => s.TabSize, (s, v) => s.TabSize = v),
            E("postBase", s => s.PostBase, (s, v) => s.PostBase = v),
            B("supportFeet", s => s.SupportFeet, (s, v) => s.SupportFeet = v),
            D("embedDepth", s => s.EmbedDepth, (s, v) => s.EmbedDepth = v),
            E("postShape", s => s.PostShape, (s, v) => s.PostShape = v),
            D("postSize", s => s.PostSize, (s, v) => s.PostSize = v),
            E("topRail", s => s.TopRail, (s, v) => s.TopRail = v),
            D("topRailWidth", s => s.TopRailWidth, (s, v) => s.TopRailWidth = v),
            D("topRailHeight", s => s.TopRailHeight, (s, v) => s.TopRailHeight = v),
            D("topRailDiameter", s => s.TopRailDiameter, (s, v) => s.TopRailDiameter = v),
            B("bottomRail", s => s.BottomRail, (s, v) => s.BottomRail = v),
            D("bottomRailWidth", s => s.BottomRailWidth, (s, v) => s.BottomRailWidth = v),
            D("bottomRailHeight", s => s.BottomRailHeight, (s, v) => s.BottomRailHeight = v),
            D("barSize", s => s.BarSize, (s, v) => s.BarSize = v),
            D("barGap", s => s.BarGap, (s, v) => s.BarGap = v),
            I("midRails", s => s.MidRails, (s, v) => s.MidRails = v),
            D("midRailDiameter", s => s.MidRailDiameter, (s, v) => s.MidRailDiameter = v),
            D("cableDiameter", s => s.CableDiameter, (s, v) => s.CableDiameter = v),
            D("cableGap", s => s.CableGap, (s, v) => s.CableGap = v),
            D("frameWidth", s => s.FrameWidth, (s, v) => s.FrameWidth = v),
            D("frameDepth", s => s.FrameDepth, (s, v) => s.FrameDepth = v),
            D("sheetThickness", s => s.SheetThickness, (s, v) => s.SheetThickness = v),
            D("panelSideGap", s => s.PanelSideGap, (s, v) => s.PanelSideGap = v),
            D("panelTopGap", s => s.PanelTopGap, (s, v) => s.PanelTopGap = v),
            B("mitredFrame", s => s.MitredFrame, (s, v) => s.MitredFrame = v),
            D("glassThickness", s => s.GlassThickness, (s, v) => s.GlassThickness = v),
            D("paneGap", s => s.PaneGap, (s, v) => s.PaneGap = v),
            D("channelWidth", s => s.ChannelWidth, (s, v) => s.ChannelWidth = v),
            D("channelHeight", s => s.ChannelHeight, (s, v) => s.ChannelHeight = v),
            D("rodDiameter", s => s.RodDiameter, (s, v) => s.RodDiameter = v),
            D("rodPitch", s => s.RodPitch, (s, v) => s.RodPitch = v),
        };

        /// <summary>The style's id and every field as text (invariant culture), for presets and baked handrails.</summary>
        public List<KeyValuePair<string, string>> ToValues()
        {
            var values = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("style", HandrailStyles.Of(Style).Id) };
            values.AddRange(Fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Get(this))));
            return values;
        }

        /// <summary>
        /// Settings from stored values: the style's defaults with every known, valid value applied over them, so older
        /// or hand-edited files still load. Unknown keys are ignored. Null if no style is given.
        /// </summary>
        public static HandrailSettings FromValues(IDictionary<string, string> values)
        {
            if (values == null || !values.TryGetValue("style", out string id) || !HandrailStyles.TryParse(id, out HandrailStyle style))
                return null;
            HandrailSettings s = Defaults(style);
            foreach (Field f in Fields)
            {
                if (values.TryGetValue(f.Key, out string v) && v != null) f.Set(s, v);
            }
            s.Clamp();
            return s;
        }

        /// <summary>One line, "key=value;key=value", for user strings.</summary>
        public string ToLine() => string.Join(";", ToValues().Select(kv => kv.Key + "=" + kv.Value));

        public static HandrailSettings FromLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return null;
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string pair in line.Split(';'))
            {
                int eq = pair.IndexOf('=');
                if (eq > 0) values[pair.Substring(0, eq).Trim()] = pair.Substring(eq + 1).Trim();
            }
            return FromValues(values);
        }

        // ---- limits -------------------------------------------------------------------------------

        /// <summary>Keeps every value buildable: positive sizes, small enough gaps, a sensible number of mid-rails.</summary>
        public void Clamp()
        {
            Height = Clamp(Height, 100, 10000);
            Spacing = Clamp(Spacing, 100, 10000);
            FloorGap = Clamp(FloorGap, 0, Height * 0.8);
            PostSize = Clamp(PostSize, 5, 500);
            TabLength = Clamp(TabLength, PostSize / 2 + 5, 2000);
            TabSize = Clamp(TabSize, 4, 300);
            EmbedDepth = Clamp(EmbedDepth, 0, 2000);
            TopRailWidth = Clamp(TopRailWidth, 2, 500);
            TopRailHeight = Clamp(TopRailHeight, 2, 500);
            TopRailDiameter = Clamp(TopRailDiameter, 5, 300);
            BottomRailWidth = Clamp(BottomRailWidth, 2, 500);
            BottomRailHeight = Clamp(BottomRailHeight, 2, 500);
            BarSize = Clamp(BarSize, 2, 200);
            BarGap = Clamp(BarGap, 5, 2000);
            MidRails = Math.Max(0, Math.Min(8, MidRails));
            MidRailDiameter = Clamp(MidRailDiameter, 2, 200);
            CableDiameter = Clamp(CableDiameter, 1, 50);
            CableGap = Clamp(CableGap, 10, 1000);
            FrameWidth = Clamp(FrameWidth, 2, 300);
            FrameDepth = Clamp(FrameDepth, 2, 300);
            SheetThickness = Clamp(SheetThickness, 0.5, 100);
            PanelSideGap = Clamp(PanelSideGap, 0, 1000);
            PanelTopGap = Clamp(PanelTopGap, 0, 1000);
            GlassThickness = Clamp(GlassThickness, 4, 100);
            PaneGap = Clamp(PaneGap, 0, 500);
            ChannelWidth = Clamp(ChannelWidth, GlassThickness + 4, 500);
            ChannelHeight = Clamp(ChannelHeight, GlassSeat + 10, Height * 0.8);
            RodDiameter = Clamp(RodDiameter, 2, 100);
            RodPitch = Clamp(RodPitch, 20, 2000);
        }

        private static double Clamp(double v, double min, double max) => double.IsNaN(v) ? min : Math.Max(min, Math.Min(max, v));

        // ---- per-user memory ------------------------------------------------------------------------

        private const string KeyStyle = HandrailInfo.SettingsPrefix + "style";
        private const string KeyDims = HandrailInfo.SettingsPrefix + "showDimensions";

        private static string StylePrefix(HandrailStyle style) => HandrailInfo.SettingsPrefix + HandrailStyles.Of(style).Id + ".";

        /// <summary>The style chosen last (Bars the first time).</summary>
        public static HandrailStyle LastStyle
        {
            get
            {
                string id = NumbatPlugin.Instance?.Settings.GetString(KeyStyle, "bars");
                return HandrailStyles.TryParse(id, out HandrailStyle s) ? s : HandrailStyle.Bars;
            }
            set => NumbatPlugin.Instance?.Settings.SetString(KeyStyle, HandrailStyles.Of(value).Id);
        }

        /// <summary>A style's remembered settings, or its defaults.</summary>
        public static HandrailSettings Load(HandrailStyle style)
        {
            var p = NumbatPlugin.Instance?.Settings;
            if (p == null) return Defaults(style);
            string prefix = StylePrefix(style);
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["style"] = HandrailStyles.Of(style).Id };
            foreach (Field f in Fields)
            {
                string v = p.GetString(prefix + f.Key, null);
                if (v != null) values[f.Key] = v;
            }
            HandrailSettings s = FromValues(values) ?? Defaults(style);
            s.ShowDimensions = p.GetBool(KeyDims, true);
            return s;
        }

        /// <summary>Remembers these settings for their style.</summary>
        public void Save()
        {
            var p = NumbatPlugin.Instance?.Settings;
            if (p == null) return;
            string prefix = StylePrefix(Style);
            foreach (Field f in Fields) p.SetString(prefix + f.Key, f.Get(this));
            p.SetBool(KeyDims, ShowDimensions);
        }

        /// <summary>Forgets a style's remembered settings, so it starts from its defaults again.</summary>
        public static void Forget(HandrailStyle style)
        {
            var p = NumbatPlugin.Instance?.Settings;
            if (p == null) return;
            string prefix = StylePrefix(style);
            foreach (Field f in Fields) p.DeleteItem(prefix + f.Key);
        }

        /// <summary>Millimetres to model units for this document.</summary>
        public static double MmToModel(RhinoDoc doc) => RhinoMath.UnitScale(UnitSystem.Millimeters, doc.ModelUnitSystem);
    }
}
