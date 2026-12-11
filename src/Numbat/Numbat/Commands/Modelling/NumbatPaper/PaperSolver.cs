using System;
using System.Globalization;
using Rhino;
using Rhino.Geometry;

namespace Numbat.Commands.Modelling.NumbatPaper
{
    /// <summary>Pure maths for nbPaper: sheet sizes, scaling to model units, names and the outline.</summary>
    internal static class PaperSolver
    {
        /// <summary>Text height and its distance from the sheet edge, in paper mm.</summary>
        public const double LabelHeightMm = 5;
        public const double LabelMarginMm = 5;

        private const double MinScale = 1e-3, MaxScale = 1e6;
        private const double MinPaperMm = 1, MaxPaperMm = 100000;

        public static bool IsValidScale(double n) => !double.IsNaN(n) && n >= MinScale && n <= MaxScale;

        public static bool IsValidPaperLength(double mm) => !double.IsNaN(mm) && mm >= MinPaperMm && mm <= MaxPaperMm;

        /// <summary>Short and long side of an A-series sheet (ISO 216), in mm.</summary>
        public static (double shortSide, double longSide) SeriesA(PaperSize size)
        {
            switch (size)
            {
                case PaperSize.A0: return (841, 1189);
                case PaperSize.A1: return (594, 841);
                case PaperSize.A2: return (420, 594);
                case PaperSize.A3: return (297, 420);
                case PaperSize.A4: return (210, 297);
                default: throw new ArgumentOutOfRangeException(nameof(size));
            }
        }

        /// <summary>Sheet width (along the CPlane's X) and height on paper, in mm, with the orientation applied.</summary>
        public static (double width, double height) PaperMm(PaperSettings s)
        {
            double a, b;
            if (s.Size == PaperSize.Custom) (a, b) = (Math.Min(s.CustomWidth, s.CustomHeight), Math.Max(s.CustomWidth, s.CustomHeight));
            else (a, b) = SeriesA(s.Size);
            return s.Landscape ? (b, a) : (a, b);
        }

        /// <summary>Paper millimetres to model units at the drawing's scale.</summary>
        public static double PaperToModel(PaperSettings s, RhinoDoc doc) =>
            s.Scale * RhinoMath.UnitScale(UnitSystem.Millimeters, doc.ModelUnitSystem);

        /// <summary>Sheet width and height in model units.</summary>
        public static (double width, double height) ModelSize(PaperSettings s, RhinoDoc doc)
        {
            (double w, double h) = PaperMm(s);
            double f = PaperToModel(s, doc);
            return (w * f, h * f);
        }

        /// <summary>Closed rectangle of the given size centred on the plane's origin, along its X and Y.</summary>
        public static Polyline Outline(Plane plane, double width, double height)
        {
            double x = width / 2, y = height / 2;
            return new Polyline(new[]
            {
                plane.PointAt(-x, -y), plane.PointAt(x, -y), plane.PointAt(x, y), plane.PointAt(-x, y), plane.PointAt(-x, -y),
            });
        }

        /// <summary>The sheet's centre plane: <paramref name="cplane"/> moved to <paramref name="centre"/> and turned about its Z.</summary>
        public static Plane SheetPlane(Plane cplane, Point3d centre, double rotationDegrees)
        {
            var plane = new Plane(cplane) { Origin = centre };
            if (rotationDegrees != 0) plane.Rotate(RhinoMath.ToRadians(rotationDegrees), plane.ZAxis, centre);
            return plane;
        }

        /// <summary>"1:200", "1:2.5".</summary>
        public static string FormatScale(double n) => "1:" + n.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>Reads "1:200", "1 : 200" or "200". Returns null when it isn't a usable scale.</summary>
        public static double? ParseScale(string text)
        {
            text = (text ?? string.Empty).Replace(" ", string.Empty);
            int colon = text.IndexOf(':');
            if (colon >= 0)
            {
                double? left = ParseNumber(text.Substring(0, colon)), right = ParseNumber(text.Substring(colon + 1));
                if (!left.HasValue || !right.HasValue || left.Value <= 0) return null;
                double n = right.Value / left.Value;
                return IsValidScale(n) ? n : (double?)null;
            }
            double? v = ParseNumber(text);
            return v.HasValue && IsValidScale(v.Value) ? v : null;
        }

        /// <summary>Number with . or , as decimal mark.</summary>
        public static double? ParseNumber(string text)
        {
            text = (text ?? string.Empty).Trim();
            if (text.Length == 0) return null;
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return v;
            if (double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            return null;
        }

        /// <summary>"A1 landscape · 1:200", or "700 × 1000 mm portrait · 1:50" for a custom sheet.</summary>
        public static string Name(PaperSettings s)
        {
            string size = s.Size == PaperSize.Custom
                ? $"{Mm(Math.Min(s.CustomWidth, s.CustomHeight))} × {Mm(Math.Max(s.CustomWidth, s.CustomHeight))} mm"
                : s.Size.ToString();
            return $"{size} {(s.Landscape ? "landscape" : "portrait")} · {FormatScale(s.Scale)}";
        }

        /// <summary>A length with the model's unit, e.g. "168.2 m" or "168 200 mm".</summary>
        public static string FormatLength(double value, RhinoDoc doc)
        {
            string unit = doc.GetUnitSystemName(true, false, true, true);
            double magnitude = Math.Abs(value);
            string format = magnitude >= 1000 ? "#,0" : magnitude >= 100 ? "#,0.#" : magnitude >= 1 ? "#,0.##" : "0.####";
            return value.ToString(format, CultureInfo.CurrentCulture) + " " + unit;
        }

        private static string Mm(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
