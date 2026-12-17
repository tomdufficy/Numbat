using Rhino;
using Rhino.Geometry;

namespace Numbat.Commands.Modelling.NumbatPaper
{
    /// <summary>The sheet as placed: its outline, printable area, label and name.</summary>
    internal sealed class PaperGeometry
    {
        public Plane Plane { get; set; }
        public Polyline Outline { get; set; }

        /// <summary>The sheet less its padding; null when there is no padding.</summary>
        public Polyline Printable { get; set; }

        public TextEntity Label { get; set; }
        public string Name { get; set; }
    }

    /// <summary>Builds the sheet for a centre plane. Used for the live preview and for the bake.</summary>
    internal static class PaperBuilder
    {
        public static PaperGeometry Build(PaperSettings s, RhinoDoc doc, Plane sheetPlane, string name)
        {
            (double w, double h) = PaperSolver.ModelSize(s, doc);
            var result = new PaperGeometry
            {
                Plane = sheetPlane,
                Outline = PaperSolver.Outline(sheetPlane, w, h),
                Name = name,
            };
            if (s.Padding > 0)
            {
                (double pw, double ph) = PaperSolver.PrintableModelSize(s, doc);
                result.Printable = PaperSolver.Outline(sheetPlane, pw, ph);
            }
            if (!s.Label) return result;

            // Above the top left corner, outside the sheet, so it never prints.
            double f = PaperSolver.PaperToModel(s, doc);
            double gap = PaperSolver.LabelMarginMm * f;
            var corner = new Plane(sheetPlane) { Origin = sheetPlane.PointAt(-w / 2, h / 2 + gap) };
            result.Label = MakeLabel(name, corner, PaperSolver.LabelHeightMm * f, doc);
            return result;
        }

        public static TextEntity MakeLabel(string text, Plane corner, double height, RhinoDoc doc)
        {
            TextEntity label = TextEntity.Create(text, corner, doc.DimStyles.Current, false, 0, 0);
            if (label == null) return null;
            label.Justification = TextJustification.BottomLeft;
            // Fixed size on paper whatever the document's dimension style or model space scale says.
            label.DimensionScale = 1;
            label.TextHeight = height;
            return label;
        }
    }
}
