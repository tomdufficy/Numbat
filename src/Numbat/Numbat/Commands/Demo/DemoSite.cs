using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace Numbat.Commands.Demo
{
    /// <summary>
    /// The example geometry of every demo command (nbAFDemo, nbGFADemo, and any future one): a district of some 450
    /// storey volumes, read from DemoSite.txt (embedded). The file holds coordinates only, from a hand-made mass model
    /// moved to the origin, with its small modelling gaps and overlaps kept as a test of the tools' model checks.
    /// Never round, rotate or "tidy" it (see CLAUDE.md).
    /// </summary>
    internal sealed class DemoSite
    {
        private readonly List<(double z0, double height, Point3d[] outline)> _volumes = new List<(double, double, Point3d[])>();

        /// <summary>
        /// Puts the demo site on the top-level layer <paramref name="layerName"/> as plain extrusions, in the model's
        /// units, replacing what that layer held before, and zooms to it. Prints why on failure.
        /// </summary>
        /// <param name="toolName">Prefix for messages, e.g. "nbAF".</param>
        /// <param name="count">The number of volumes added.</param>
        public static Result Add(RhinoDoc doc, string layerName, string toolName, out int count)
        {
            count = 0;
            DemoSite site = Load();
            if (site == null)
            {
                RhinoApp.WriteLine($"{toolName}: the demo site was not included in this build.");
                return Result.Failure;
            }

            int layer = GetOrAddLayer(doc, layerName);
            if (layer < 0)
            {
                RhinoApp.WriteLine($"{toolName}: could not create the \"{layerName}\" layer.");
                return Result.Failure;
            }
            foreach (RhinoObject old in doc.Objects.FindByLayer(doc.Layers[layer]) ?? Array.Empty<RhinoObject>())
            {
                doc.Objects.Delete(old, true);
            }

            double s = RhinoMath.UnitScale(UnitSystem.Meters, doc.ModelUnitSystem);
            var attr = new ObjectAttributes { LayerIndex = layer };
            foreach (Extrusion e in site.Volumes(s))
            {
                if (doc.Objects.AddExtrusion(e, attr) != Guid.Empty) count++;
            }

            doc.Views.ActiveView?.ActiveViewport.ZoomExtents();
            doc.Views.Redraw();
            return Result.Success;
        }

        private static int GetOrAddLayer(RhinoDoc doc, string layerName)
        {
            int existing = doc.Layers.FindByFullPath(layerName, -1);
            if (existing >= 0) return existing;
            return doc.Layers.Add(new Layer { Name = layerName, Color = Color.FromArgb(200, 200, 205) });
        }

        private static DemoSite Load()
        {
            System.Reflection.Assembly asm = typeof(DemoSite).Assembly;
            string name = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("DemoSite.txt"));
            if (name == null) return null;
            var site = new DemoSite();
            using (var reader = new System.IO.StreamReader(asm.GetManifestResourceStream(name)))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length == 0 || parts[0].StartsWith("#")) continue;
                    double[] n = parts.Skip(1).Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                    if (parts[0] == "V" && n.Length >= 8) site._volumes.Add((n[0], n[1], Points(n, 2)));
                }
            }
            return site;
        }

        private static Point3d[] Points(double[] n, int start)
        {
            var pts = new List<Point3d>();
            for (int i = start; i + 1 < n.Length; i += 2) pts.Add(new Point3d(n[i], n[i + 1], 0));
            return pts.ToArray();
        }

        /// <param name="s">One metre in model units.</param>
        private IEnumerable<Extrusion> Volumes(double s)
        {
            foreach (var (z0, height, outline) in _volumes)
            {
                var pts = outline.Select(p => new Point3d(p.X * s, p.Y * s, z0 * s)).ToList();
                pts.Add(pts[0]);
                // Outlines run anticlockwise, so a positive height extrudes upwards.
                Extrusion e = Extrusion.Create(new PolylineCurve(pts), height * s, true);
                if (e != null) yield return e;
            }
        }
    }
}
