using System;
using System.Collections.Generic;
using System.Linq;
using Numbat.UI;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;

namespace Numbat.Commands.Modelling.NumbatHandrail
{
    /// <summary>
    /// nbHandrail: a handrail along a flat path. The window opens straight away and leads through the steps: the path
    /// (Select curves or Draw), the style, then the options; Enter bakes. Lines or polylines selected beforehand are used
    /// as the path; a baked handrail selected beforehand opens for editing. Scripted (-nbHandrail): the path and the style
    /// on the command line, baked with that style's saved settings.
    /// </summary>
    public class NumbatHandrailCommand : Command
    {
        public override string EnglishName => "nbHandrail";

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            HandrailPath path = null;
            RhinoObject editing = null;
            if (mode == RunMode.Scripted)
            {
                Result got = GetPath(doc, true, out path, out editing);
                if (got != Result.Success) return got;
            }
            else
            {
                // Interactive: only what is already selected; otherwise the window asks for the path.
                List<RhinoObject> selected = doc.Objects.GetSelectedObjects(false, false).ToList();
                if (selected.Count > 0 && FromObjects(doc, selected, true, out path, out editing)) doc.Objects.UnselectAll();
            }

            HandrailSettings settings;
            if (editing != null && HandrailBake.TryRead(doc, editing, out HandrailSettings stored, out HandrailPath storedPath))
            {
                settings = stored;
                path = storedPath;
            }
            else
            {
                editing = null;
                settings = HandrailSettings.Load(HandrailSettings.LastStyle);
            }
            if (mode == RunMode.Scripted && (path == null || path.IsEmpty)) return Result.Cancel;

            if (mode == RunMode.Scripted) return Scripted(doc, path, settings, editing);

            Display.Load();
            var window = new HandrailWindow(doc, path, settings, editing != null,
                () => PickPoints(doc, out HandrailPath p) == Result.Success ? p : null,
                () => SelectObjects(doc, false, out HandrailPath p, out _) == Result.Success ? p : null);
            bool ok;
            try
            {
                ok = window.ShowSemiModal(doc, RhinoEtoApp.MainWindow);
            }
            finally
            {
                window.ClearPreview();
            }
            if (!ok) return Result.Cancel;
            return Bake(doc, window.Geometry, window.Settings, window.Path, editing);
        }

        private static Result Bake(RhinoDoc doc, HandrailGeometry geometry, HandrailSettings settings, HandrailPath path, RhinoObject replacing)
        {
            if (geometry == null || geometry.IsEmpty)
            {
                RhinoApp.WriteLine($"{HandrailInfo.Name}: nothing to bake.");
                return Result.Nothing;
            }
            int layer = replacing != null ? replacing.Attributes.LayerIndex : -1;
            Guid id = HandrailBake.Add(doc, geometry, settings, path, layer);
            if (id == Guid.Empty)
            {
                RhinoApp.WriteLine($"{HandrailInfo.Name}: the handrail could not be added to the model.");
                return Result.Failure;
            }
            if (replacing != null) HandrailBake.Remove(doc, replacing);
            // The new handrail is left unselected: selected, it would open for editing the next time nbHandrail runs,
            // when the user most likely wants another new one.
            doc.Objects.UnselectAll();
            doc.Views.Redraw();
            string style = HandrailStyles.Of(settings.Style).Name;
            RhinoApp.WriteLine($"{HandrailInfo.Name}: {(replacing != null ? "updated" : "added")} a {style} handrail, " +
                               $"{geometry.Posts} posts, {geometry.Bays} bays. Select it and run {HandrailInfo.Name} again to change it.");
            foreach (string note in geometry.Notes) RhinoApp.WriteLine($"  {note}.");
            return Result.Success;
        }

        // ---- scripted -----------------------------------------------------------------------------------

        private static Result Scripted(RhinoDoc doc, HandrailPath path, HandrailSettings settings, RhinoObject editing)
        {
            string[] names = HandrailStyles.All.Select(i => i.Style.ToString()).ToArray();
            var go = new GetOption();
            go.SetCommandPrompt("Handrail style. Press Enter to bake");
            go.AcceptNothing(true);
            while (true)
            {
                go.ClearCommandOptions();
                int styleOpt = go.AddOptionList("Style", names, Array.IndexOf(names, settings.Style.ToString()));
                var height = new OptionDouble(settings.Height * HandrailSettings.MmToModel(doc), true, 0);
                go.AddOptionDouble("Height", ref height);
                GetResult r = go.Get();
                if (r == GetResult.Nothing) break;
                if (r != GetResult.Option) return Result.Cancel;
                if (go.Option().Index == styleOpt)
                {
                    HandrailStyles.TryParse(names[go.Option().CurrentListOptionIndex], out HandrailStyle style);
                    settings = HandrailSettings.Load(style);
                }
                else
                {
                    settings.Height = height.CurrentValue / HandrailSettings.MmToModel(doc);
                }
            }
            settings.ShowDimensions = false;
            settings.Clamp();
            HandrailGeometry geometry = HandrailBuilder.Build(path, settings, HandrailSettings.MmToModel(doc), doc.ModelAbsoluteTolerance, "");
            return Bake(doc, geometry, settings, path, editing);
        }

        // ---- the path -----------------------------------------------------------------------------------

        /// <summary>
        /// The path from the selection if it holds usable polylines or a handrail, otherwise from the user: click
        /// corners, or choose Select to pick polylines (or a handrail to edit) in the model.
        /// </summary>
        private static Result GetPath(RhinoDoc doc, bool allowHandrail, out HandrailPath path, out RhinoObject handrail)
        {
            path = null;
            handrail = null;
            List<RhinoObject> selected = doc.Objects.GetSelectedObjects(false, false).ToList();
            if (selected.Count > 0 && FromObjects(doc, selected, allowHandrail, out path, out handrail))
            {
                doc.Objects.UnselectAll();
                return Result.Success;
            }
            RhinoObject picked = null;
            Result result = PickPoints(doc, out path, allowHandrail, h => picked = h);
            handrail = picked;
            return result;
        }

        private static Result PickPoints(RhinoDoc doc, out HandrailPath path) => PickPoints(doc, out path, false, null);

        /// <summary>
        /// Click the handrail's corners; Enter finishes, Close goes back to the start, Undo removes the last point.
        /// On the command line (-nbHandrail) the first prompt also offers Select, to use polylines from the model instead.
        /// </summary>
        private static Result PickPoints(RhinoDoc doc, out HandrailPath path, bool allowHandrail, Action<RhinoObject> editHandrail)
        {
            path = null;
            var points = new List<Point3d>();
            double tol = doc.ModelAbsoluteTolerance;
            System.Drawing.Color ink = System.Drawing.Color.FromArgb(Kit.Sequential[3].Rb, Kit.Sequential[3].Gb, Kit.Sequential[3].Bb);
            bool closed = false;

            while (true)
            {
                var gp = new GetPoint();
                int select = -1, undo = -1, close = -1;
                if (points.Count == 0)
                {
                    gp.SetCommandPrompt(editHandrail != null
                        ? "Start of the handrail, or Select polylines or a handrail to change"
                        : "Start of the handrail");
                    if (editHandrail != null) select = gp.AddOption("Select");
                }
                else
                {
                    Point3d last = points[points.Count - 1];
                    gp.SetCommandPrompt(points.Count < 2 ? "Next corner" : "Next corner. Press Enter to finish");
                    gp.SetBasePoint(last, true);
                    gp.DrawLineFromPoint(last, true);
                    gp.Constrain(new Plane(new Point3d(0, 0, points[0].Z), Vector3d.ZAxis), false);
                    gp.AcceptNothing(points.Count >= 2);
                    undo = gp.AddOption("Undo");
                    if (points.Count >= 3) close = gp.AddOption("Close");
                    List<Point3d> drawn = points;
                    gp.DynamicDraw += (s, e) =>
                    {
                        for (int i = 0; i < drawn.Count - 1; i++) e.Display.DrawLine(drawn[i], drawn[i + 1], ink, 2);
                    };
                }

                GetResult r = gp.Get();
                if (r == GetResult.Nothing) break;
                if (r == GetResult.Option)
                {
                    int index = gp.Option().Index;
                    if (index == select)
                    {
                        Result sel = SelectObjects(doc, allowHandrail, out path, out RhinoObject handrail);
                        if (sel == Result.Success && handrail != null) editHandrail?.Invoke(handrail);
                        return sel;
                    }
                    if (index == undo) points.RemoveAt(points.Count - 1);
                    if (index == close)
                    {
                        closed = true;
                        break;
                    }
                    continue;
                }
                if (r != GetResult.Point) return Result.Cancel;
                Point3d p = gp.Point();
                if (points.Count > 0) p.Z = points[0].Z;
                if (points.Count > 0 && p.DistanceTo(points[points.Count - 1]) <= tol)
                {
                    RhinoApp.WriteLine("That point is the same as the last one.");
                    continue;
                }
                points.Add(p);
            }

            HandrailRun run = HandrailPath.FromPoints(points, closed, tol);
            if (run == null) return Result.Cancel;
            path = new HandrailPath(new[] { run });
            return Result.Success;
        }

        /// <summary>Select flat lines or polylines (each a run) or, when allowed, one baked handrail to change.</summary>
        private static Result SelectObjects(RhinoDoc doc, bool allowHandrail, out HandrailPath path, out RhinoObject handrail)
        {
            path = null;
            handrail = null;
            double tol = doc.ModelAbsoluteTolerance;
            var go = new GetObject();
            go.SetCommandPrompt(allowHandrail ? "Select flat polylines, or a handrail to change" : "Select flat polylines");
            go.GeometryFilter = ObjectType.Curve | (allowHandrail ? ObjectType.InstanceReference : ObjectType.None);
            go.SetCustomGeometryFilter((obj, geometry, ci) =>
                obj is InstanceObject ? allowHandrail && HandrailBake.IsHandrail(obj)
                                      : HandrailPath.FromCurve(geometry as Curve, tol, out _) != null);
            go.SubObjectSelect = false;
            go.EnablePreSelect(false, true);
            go.GetMultiple(1, 0);
            if (go.CommandResult() != Result.Success) return go.CommandResult();
            List<RhinoObject> objects = go.Objects().Select(o => o.Object()).Where(o => o != null).ToList();
            if (!FromObjects(doc, objects, allowHandrail, out path, out handrail)) return Result.Cancel;
            doc.Objects.UnselectAll();
            return Result.Success;
        }

        /// <summary>
        /// Runs from the objects' curves, or a handrail to edit (the first one, if allowed and found). Curves that
        /// can't be handrail runs are reported and skipped.
        /// </summary>
        private static bool FromObjects(RhinoDoc doc, List<RhinoObject> objects, bool allowHandrail, out HandrailPath path, out RhinoObject handrail)
        {
            path = null;
            handrail = allowHandrail ? objects.FirstOrDefault(HandrailBake.IsHandrail) : null;
            if (handrail != null)
            {
                if (objects.Count > 1) RhinoApp.WriteLine($"{HandrailInfo.Name}: changing the selected handrail; the other selected objects are ignored.");
                return true;
            }
            var runs = new List<HandrailRun>();
            int curved = 0, sloped = 0;
            foreach (RhinoObject o in objects)
            {
                if (!(o.Geometry is Curve curve)) continue;
                HandrailRun run = HandrailPath.FromCurve(curve, doc.ModelAbsoluteTolerance, out HandrailPath.Problem problem);
                if (run != null) runs.Add(run);
                else if (problem == HandrailPath.Problem.NotStraight) curved++;
                else if (problem == HandrailPath.Problem.NotFlat) sloped++;
            }
            if (curved > 0) RhinoApp.WriteLine($"{HandrailInfo.Name}: skipped {curved} curve(s) that aren't lines or polylines (curved handrails aren't supported yet).");
            if (sloped > 0) RhinoApp.WriteLine($"{HandrailInfo.Name}: skipped {sloped} curve(s) that aren't flat (sloped handrails aren't supported yet).");
            if (runs.Count == 0) return false;
            path = new HandrailPath(runs);
            return true;
        }
    }
}
