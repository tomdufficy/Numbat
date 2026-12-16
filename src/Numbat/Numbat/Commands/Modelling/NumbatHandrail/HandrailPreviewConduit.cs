using System.Collections.Generic;
using System.Drawing;
using Numbat.UI;
using Rhino.Display;
using Rhino.Geometry;

namespace Numbat.Commands.Modelling.NumbatHandrail
{
    /// <summary>
    /// Draws the handrail being configured: shaded solids with their edges, glass see-through, and the dimensions.
    /// The pieces are meshed once per change (repeated pieces once per shape) and drawn as one mesh per kind, so
    /// orbiting the view stays smooth with hundreds of bars.
    /// </summary>
    internal sealed class HandrailPreviewConduit : DisplayConduit
    {
        private Mesh _solid, _glass;
        private List<Line> _edges = new List<Line>();
        private HandrailGeometry _geometry;
        private BoundingBox _bounds = BoundingBox.Empty;
        private List<Line> _ghost = new List<Line>();

        /// <summary>
        /// Before a style is chosen: a ghosted stand-in railing along the path, dashed lines only (floor line, posts,
        /// top and middle rail), so the path reads as a handrail without suggesting a style.
        /// </summary>
        public void SetGhost(HandrailPath path, HandrailSettings settings, double u)
        {
            Set(null);
            if (path == null || path.IsEmpty) return;
            HandrailSettings s = settings.Clone();
            s.Style = HandrailStyle.Bars; // posts at every station, whatever the highlighted style
            HandrailLayout layout = HandrailSolver.Solve(path, s, u);
            double h = s.Height * u;
            foreach (HandrailBay bay in layout.Bays)
            {
                foreach (double z in new[] { 0, h / 2, h })
                    _ghost.Add(new Line(bay.Start + Vector3d.ZAxis * z, bay.End + Vector3d.ZAxis * z));
            }
            foreach (HandrailBay bay in layout.Bays)
            {
                _ghost.Add(new Line(bay.Start, bay.Start + Vector3d.ZAxis * h));
                _ghost.Add(new Line(bay.End, bay.End + Vector3d.ZAxis * h));
            }
            foreach (Line l in _ghost) _bounds.Union(l.BoundingBox);
        }

        public void Set(HandrailGeometry geometry)
        {
            _ghost = new List<Line>();
            _geometry = geometry;
            _solid = new Mesh();
            _glass = new Mesh();
            _edges = new List<Line>();
            _bounds = BoundingBox.Empty;
            if (geometry == null) return;

            var meshes = new Dictionary<Brep, Mesh>();
            var edges = new Dictionary<Brep, List<Line>>();
            foreach (HandrailMember m in geometry.Members)
            {
                if (!meshes.TryGetValue(m.Shape, out Mesh mesh))
                {
                    mesh = new Mesh();
                    Mesh[] parts = Mesh.CreateFromBrep(m.Shape, MeshingParameters.FastRenderMesh);
                    if (parts != null) foreach (Mesh p in parts) mesh.Append(p);
                    meshes[m.Shape] = mesh;
                    var lines = new List<Line>();
                    foreach (BrepEdge e in m.Shape.Edges)
                    {
                        // Straight edges only: the seams of cylinders and spheres would only add noise.
                        if (e.IsLinear(0.001)) lines.Add(new Line(e.PointAtStart, e.PointAtEnd));
                    }
                    edges[m.Shape] = lines;
                }
                Mesh placed = mesh;
                if (!m.Xform.IsIdentity)
                {
                    placed = mesh.DuplicateMesh();
                    placed.Transform(m.Xform);
                }
                (m.Part == HandrailPart.Glass ? _glass : _solid).Append(placed);
                foreach (Line l in edges[m.Shape])
                {
                    Line t = l;
                    if (!m.Xform.IsIdentity) t.Transform(m.Xform);
                    _edges.Add(t);
                }
            }
            _bounds = geometry.Bounds;
        }

        protected override void CalculateBoundingBox(CalculateBoundingBoxEventArgs e)
        {
            if (_bounds.IsValid) e.IncludeBoundingBox(_bounds);
        }

        protected override void PostDrawObjects(DrawEventArgs e)
        {
            if (_ghost.Count > 0)
            {
                Color ghost = ToSystem(Kit.Colours.IsDark ? Kit.Sequential[1] : Kit.Sequential[3]);
                foreach (Line l in _ghost) e.Display.DrawDottedLine(l.From, l.To, ghost);
            }
            if (_geometry == null) return;
            // The tool's colours come from the kit's logo ramp, read at draw time so they follow the theme.
            Color solid = ToSystem(Kit.Sequential[1]);
            Color glass = ToSystem(Kit.Diverging[1]);
            Color edge = ToSystem(Kit.Colours.IsDark ? Kit.Sequential[0] : Kit.Sequential[4]);
            if (_solid.Vertices.Count > 0) e.Display.DrawMeshShaded(_solid, new DisplayMaterial(solid, 0.1));
            if (_glass.Vertices.Count > 0) e.Display.DrawMeshShaded(_glass, new DisplayMaterial(glass, 0.65));
            if (_edges.Count > 0) e.Display.DrawLines(_edges, edge, 1);
        }

        protected override void DrawForeground(DrawEventArgs e)
        {
            if (_geometry == null || _geometry.DimLines.Count == 0) return;
            Color ink = ToSystem(Kit.Colours.IsDark ? Kit.Sequential[2] : Kit.Sequential[4]);
            e.Display.DrawLines(_geometry.DimLines, ink, 1);
            foreach ((Point3d at, string text) in _geometry.DimLabels) e.Display.DrawDot(at, text, ink, Color.White);
        }

        private static Color ToSystem(Eto.Drawing.Color c) => Color.FromArgb(c.Rb, c.Gb, c.Bb);
    }
}
