using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace Numbat.Commands.Modelling.NumbatHandrail
{
    /// <summary>
    /// nbHandrailDemo: one example handrail of each style in a row, each showing something different (a corner, a
    /// closed loop, wall ends, several runs), with its path and a label. Built with each style's defaults, not your
    /// remembered settings, on the "nbHandrail demo" layer; running it again replaces that layer's contents.
    /// </summary>
    [CommandStyle(Style.Hidden)]
    public class NumbatHandrailDemoCommand : Command
    {
        private const string LayerName = "nbHandrail demo";

        public override string EnglishName => "nbHandrailDemo";

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            double u = HandrailSettings.MmToModel(doc);
            double tol = doc.ModelAbsoluteTolerance;

            int layer = DemoLayer(doc);
            if (layer < 0)
            {
                RhinoApp.WriteLine($"Could not create the \"{LayerName}\" layer.");
                return Result.Failure;
            }

            var examples = new List<(HandrailStyle style, string note, List<HandrailRun> runs, Action<HandrailSettings> tweak)>();
            Point3d P(double x, double y) => new Point3d(x * u, y * u, 0);
            HandrailRun Run(bool closed, params Point3d[] pts) => HandrailPath.FromPoints(pts, closed, tol);
            double gap = 5000;

            examples.Add((HandrailStyle.Bars, "corner, wall tabs", new List<HandrailRun> { Run(false, P(0, 0), P(3600, 0), P(3600, 1800)) }, s => s.Ends = EndStyle.WallTabs));
            examples.Add((HandrailStyle.Glass, "three panes", new List<HandrailRun> { Run(false, P(gap, 0), P(gap + 3600, 0)) }, null));
            examples.Add((HandrailStyle.Tube, "closed loop", new List<HandrailRun> { Run(true, P(2 * gap, 0), P(2 * gap + 3000, 0), P(2 * gap + 3000, 1800), P(2 * gap, 1800)) }, null));
            examples.Add((HandrailStyle.Cable, "wall ends", new List<HandrailRun> { Run(false, P(3 * gap, 0), P(3 * gap + 3600, 0)) }, s => s.Ends = EndStyle.Wall));
            examples.Add((HandrailStyle.Panel, "raised on feet", new List<HandrailRun> { Run(false, P(4 * gap, 0), P(4 * gap + 1500, 0), P(4 * gap + 3600, 0), P(4 * gap + 3600, 1200)) }, s => s.PostBase = PostBase.Raised));
            examples.Add((HandrailStyle.ZigZag, "two runs", new List<HandrailRun>
            {
                Run(false, P(5 * gap, 0), P(5 * gap + 1600, 0)),
                Run(false, P(5 * gap + 2200, 0), P(5 * gap + 3800, 0)),
            }, null));

            var attrs = new ObjectAttributes { LayerIndex = layer };
            int made = 0;
            foreach ((HandrailStyle style, string note, List<HandrailRun> runs, Action<HandrailSettings> tweak) in examples)
            {
                var path = new HandrailPath(runs.Where(r => r != null));
                HandrailSettings s = HandrailSettings.Defaults(style);
                s.ShowDimensions = false;
                tweak?.Invoke(s);
                HandrailGeometry geometry = HandrailBuilder.Build(path, s, u, tol, "");
                if (HandrailBake.Add(doc, geometry, s, path, layer) != Guid.Empty) made++;
                foreach (HandrailRun run in path.Runs) doc.Objects.AddPolyline(run.ToPolyline(), attrs);

                Point3d at = path.Runs[0].Nodes[0] + new Vector3d(0, -700 * u, 0);
                var text = new TextEntity
                {
                    Plane = new Plane(at, Vector3d.XAxis, Vector3d.YAxis),
                    PlainText = $"{HandrailStyles.Of(style).Name} · {note}",
                    TextHeight = 180 * u,
                };
                doc.Objects.AddText(text, attrs);
            }

            BoundingBox box = BoundingBox.Empty;
            foreach (RhinoObject o in ObjectsOn(doc, layer)) box.Union(o.Geometry.GetBoundingBox(true));
            if (box.IsValid)
            {
                foreach (Rhino.Display.RhinoView view in doc.Views)
                {
                    if (view.ActiveViewport.IsParallelProjection && view.ActiveViewport.CameraDirection.IsParallelTo(Vector3d.ZAxis) != 0) continue;
                    view.ActiveViewport.ZoomBoundingBox(box);
                }
            }
            doc.Views.Redraw();
            RhinoApp.WriteLine($"nbHandrailDemo: {made} example handrails on the \"{LayerName}\" layer. " +
                               "Select one and run nbHandrail to change it, or run nbHandrail to draw your own.");
            return made > 0 ? Result.Success : Result.Failure;
        }

        /// <summary>The demo layer, created if missing, emptied (with its sub-layers) if it exists.</summary>
        private static int DemoLayer(RhinoDoc doc)
        {
            Layer existing = doc.Layers.FirstOrDefault(l => !l.IsDeleted && l.Name == LayerName && l.ParentLayerId == Guid.Empty);
            if (existing == null) return doc.Layers.Add(new Layer { Name = LayerName });
            foreach (RhinoObject o in ObjectsOn(doc, existing.Index).ToList()) doc.Objects.Delete(o, true);
            return existing.Index;
        }

        /// <summary>Objects on a layer or any of its sub-layers.</summary>
        private static IEnumerable<RhinoObject> ObjectsOn(RhinoDoc doc, int layerIndex)
        {
            Layer root = doc.Layers[layerIndex];
            var ids = new HashSet<int> { layerIndex };
            Layer[] children = root.GetChildren(true);
            if (children != null) foreach (Layer c in children) ids.Add(c.Index);
            var settings = new ObjectEnumeratorSettings { IncludeLights = false, HiddenObjects = true, LockedObjects = true };
            return doc.Objects.GetObjectList(settings).Where(o => ids.Contains(o.Attributes.LayerIndex));
        }
    }
}
