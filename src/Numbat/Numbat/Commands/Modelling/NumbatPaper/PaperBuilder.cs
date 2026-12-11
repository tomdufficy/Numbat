using Rhino;
using Rhino.Geometry;

namespace Numbat.Commands.Modelling.NumbatPaper
{
    /// <summary>The sheet as placed: its outline and, when asked for, its label.</summary>
    internal sealed class PaperGeometry
    {
        public Polyline Outline { get; set; }
        public TextEntity Label { get; set; }
        public string Name { get; set; }
    }

    /// <summary>Builds the sheet for a centre plane. Used for the live preview and for the bake.</summary>
    internal static class PaperBuilder
    {
        public static PaperGeometry Build(PaperSettings s, RhinoDoc doc, Plane sheetPlane)
        {
            (double w, double h) = PaperSolver.ModelSize(s, doc);
            var result = new PaperGeometry { Outline = PaperSolver.Outline(sheetPlane, w, h), Name = PaperSolver.Name(s) };
            if (!s.Label) return result;

            double f = PaperSolver.PaperToModel(s, doc);
            double margin = PaperSolver.LabelMarginMm * f;
            var corner = new Plane(sheetPlane) { Origin = sheetPlane.PointAt(w / 2 - margin, -h / 2 + margin) };
            TextEntity text = TextEntity.Create(result.Name, corner, doc.DimStyles.Current, false, 0, 0);
            if (text != null)
            {
                text.Justification = TextJustification.BottomRight;
                // Fixed size on paper whatever the document's dimension style or model space scale says.
                text.DimensionScale = 1;
                text.TextHeight = PaperSolver.LabelHeightMm * f;
                result.Label = text;
            }
            return result;
        }
    }
}
