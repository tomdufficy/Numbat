using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;

namespace Numbat.Commands.Modelling.NumbatPaper
{
    /// <summary>
    /// Draws rectangles the size of a paper sheet at a drawing scale (for example A1 at 1:200) on a 1:1 plan, each with
    /// a layout whose detail shows that sheet at the scale. Interactive: a popup asks for the sheet, then sheets follow
    /// the mouse and are placed one after another until Enter. Esc before the first sheet goes back to the popup.
    /// Scripted (-nbPaper): the popup's choices are command-line options.
    /// </summary>
    public class NumbatPaperCommand : Command
    {
        /// <summary>Turn of the sheet about its plane's Z, in degrees. Kept for the Rhino session.</summary>
        private static double _rotation;

        public override string EnglishName => PaperInfo.Name;

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            PaperSettings settings = PaperSettings.Load();
            bool interactive = mode == RunMode.Interactive;
            if (!PaperPlanes.Exists(doc, settings.Plane)) settings.Plane = PaperPlanes.Top;

            while (true)
            {
                if (interactive)
                {
                    PaperSettings chosen = PaperDialog.Ask(RhinoEtoApp.MainWindow, doc, settings);
                    if (chosen == null) return Result.Cancel;
                    settings = chosen;
                    settings.Save();
                }

                Result result = PlaceSheets(doc, settings, !interactive, out int placed);
                if (!interactive && placed > 0) settings.Save();
                if (placed > 0) return Result.Success;
                if (result == Result.Cancel && interactive) continue; // back to the popup
                return result;
            }
        }

        /// <summary>Places sheets one after another until Enter or Esc. Each gets a layout when asked for.</summary>
        private static Result PlaceSheets(RhinoDoc doc, PaperSettings s, bool withSettings, out int placed)
        {
            placed = 0;
            RhinoView startView = doc.Views.ActiveView;
            var pages = new List<RhinoPageView>();
            string firstPrefix = PaperSolver.NamePrefix(s);
            try
            {
                while (true)
                {
                    string NextName()
                    {
                        string prefix = PaperSolver.NamePrefix(s);
                        return PaperSolver.SheetName(prefix, PaperLayout.NextNumber(doc, prefix), s.Scale);
                    }

                    Result result = Place(doc, s, withSettings, NextName, placed > 0, out Plane sheetPlane, out string name);
                    if (result != Result.Success) return placed > 0 ? Result.Success : result;

                    Guid layoutId = Guid.Empty, detailId = Guid.Empty;
                    if (s.Layouts)
                    {
                        if (PaperLayout.Create(doc, s, sheetPlane, name, out RhinoPageView page, out DetailViewObject detail))
                        {
                            pages.Add(page);
                            layoutId = page.MainViewport.Id;
                            detailId = detail.Id;
                        }
                        else
                        {
                            RhinoApp.WriteLine($"{PaperInfo.Name}: the layout for {name} could not be made.");
                        }
                        // Making a layout opens it; carry on placing in the model.
                        if (startView != null) doc.Views.ActiveView = startView;
                    }

                    PaperGeometry sheet = PaperBuilder.Build(s, doc, sheetPlane, name);
                    if (!PaperBake.Add(doc, s, sheet, layoutId, detailId))
                    {
                        RhinoApp.WriteLine($"{PaperInfo.Name}: the sheet could not be added.");
                        return placed > 0 ? Result.Success : Result.Failure;
                    }
                    placed++;
                    doc.Views.Redraw();

                    (double w, double h) = PaperSolver.ModelSize(s, doc);
                    RhinoApp.WriteLine($"{PaperInfo.Name}: {name} added ({PaperSolver.Name(s)}, " +
                                       $"{PaperSolver.FormatLength(w, doc)} × {PaperSolver.FormatLength(h, doc)})" +
                                       (layoutId != Guid.Empty ? ", with its layout." : "."));
                }
            }
            finally
            {
                if (pages.Count > 0)
                {
                    string group = PaperLayout.Group(doc, GroupName(firstPrefix), pages);
                    if (startView != null) doc.Views.ActiveView = startView;
                    RhinoApp.WriteLine($"{PaperInfo.Name}: {pages.Count} layout{(pages.Count == 1 ? "" : "s")} made" +
                                       (group != null ? $", in the layout group {group}" : string.Empty) +
                                       $". Moved or turned a sheet, or renamed a layout? Run {PaperInfo.Name}Sync.");
                }
            }
        }

        /// <summary>The layout group for a run: the prefix without its trailing separator ("A1-" to "A1").</summary>
        private static string GroupName(string prefix)
        {
            string name = (prefix ?? string.Empty).TrimEnd(' ', '-', '_', '.', '·');
            return name.Length > 0 ? name : PaperInfo.Name;
        }

        /// <summary>
        /// Asks for the sheet's centre with a live preview. With <paramref name="withSettings"/>, the sheet's settings
        /// are options too (scripted mode). With <paramref name="more"/>, Enter ends the run.
        /// </summary>
        private static Result Place(RhinoDoc doc, PaperSettings s, bool withSettings, Func<string> nameNow, bool more,
                                    out Plane sheetPlane, out string name)
        {
            sheetPlane = Plane.WorldXY;
            name = null;
            var sizes = (PaperSize[])Enum.GetValues(typeof(PaperSize));
            string[] planeOptions = { "Top", "CPlane" };

            while (true)
            {
                // Options can change the size, scale or prefix, and so the name.
                name = nameNow();
                string shown = name;

                // The active construction plane follows the viewport under the mouse; the others are fixed.
                Plane? fixedPlane = s.Plane == PaperPlanes.ActiveCPlane ? null : PaperPlanes.Resolve(doc, s.Plane, null);
                if (s.Plane != PaperPlanes.ActiveCPlane && !fixedPlane.HasValue)
                {
                    RhinoApp.WriteLine($"{PaperInfo.Name}: {PaperPlanes.Describe(s.Plane)} no longer exists; using Top.");
                    s.Plane = PaperPlanes.Top;
                    fixedPlane = Plane.WorldXY;
                }
                Plane BasePlane(RhinoViewport vp) => fixedPlane ?? vp?.ConstructionPlane() ?? doc.Views.ActiveView.ActiveViewport.ConstructionPlane();

                var gp = new GetPoint();
                string turned = _rotation == 0 ? string.Empty : $", turned {_rotation.ToString("0.##", CultureInfo.CurrentCulture)}°";
                gp.SetCommandPrompt($"Centre of sheet {name} on {PaperPlanes.Describe(s.Plane)}{turned}" + (more ? ". Enter when done" : string.Empty));
                gp.AcceptNothing(more);
                if (fixedPlane.HasValue) gp.Constrain(fixedPlane.Value, false);
                int rotate = gp.AddOption("Rotate");
                int align = gp.AddOption("AlignToLine");

                int size = -1, scale = -1, width = -1, height = -1, padding = -1, plane = -1, prefix = -1;
                OptionToggle landscape = null, layouts = null, label = null;
                if (withSettings)
                {
                    size = gp.AddOptionList("Size", sizes.Select(z => z.ToString()), Array.IndexOf(sizes, s.Size));
                    landscape = new OptionToggle(s.Landscape, "Portrait", "Landscape");
                    gp.AddOptionToggle("Orientation", ref landscape);
                    scale = gp.AddOption("Scale");
                    if (s.Size == PaperSize.Custom)
                    {
                        width = gp.AddOption("Width");
                        height = gp.AddOption("Height");
                    }
                    padding = gp.AddOption("Padding");
                    plane = gp.AddOptionList("Plane", planeOptions, s.Plane == PaperPlanes.ActiveCPlane ? 1 : 0);
                    layouts = new OptionToggle(s.Layouts, "No", "Yes");
                    gp.AddOptionToggle("Layouts", ref layouts);
                    prefix = gp.AddOption("NamePrefix");
                    label = new OptionToggle(s.Label, "Off", "On");
                    gp.AddOptionToggle("Label", ref label);
                }

                gp.DynamicDraw += (sender, e) =>
                {
                    Plane at = PaperSolver.SheetPlane(BasePlane(e.Viewport), e.CurrentPoint, _rotation);
                    PaperGeometry preview = PaperBuilder.Build(s, doc, at, shown);
                    System.Drawing.Color colour = Rhino.ApplicationSettings.AppearanceSettings.FeedbackColor;
                    e.Display.DrawPolyline(preview.Outline, colour, 2);
                    if (preview.Printable != null) e.Display.DrawPolyline(preview.Printable, colour, 1);
                    if (preview.Label != null) e.Display.DrawAnnotation(preview.Label, colour);
                };

                GetResult result = gp.Get();
                if (result == GetResult.Point)
                {
                    sheetPlane = PaperSolver.SheetPlane(BasePlane(gp.View()?.ActiveViewport), gp.Point(), _rotation);
                    return Result.Success;
                }
                if (result == GetResult.Nothing) return Result.Nothing;
                if (result != GetResult.Option) return Result.Cancel;

                int index = gp.Option().Index;
                if (landscape != null) s.Landscape = landscape.CurrentValue;
                if (layouts != null) s.Layouts = layouts.CurrentValue;
                if (label != null) s.Label = label.CurrentValue;

                if (index == rotate)
                {
                    if (AskRotation(BasePlane) == Result.Cancel) return Result.Cancel;
                }
                else if (index == align)
                {
                    if (AskAlignment(BasePlane) == Result.Cancel) return Result.Cancel;
                }
                else if (index == size)
                {
                    s.Size = sizes[gp.Option().CurrentListOptionIndex];
                    if (!PaperSolver.IsValidPadding(s, s.Padding)) s.Padding = 0;
                }
                else if (index == scale)
                {
                    double n = s.Scale;
                    if (RhinoGet.GetNumber("Drawing scale 1:N, enter N", false, ref n, 0.001, 1e6) != Result.Success) return Result.Cancel;
                    s.Scale = n;
                }
                else if (index == width || index == height)
                {
                    double v = index == width ? s.CustomWidth : s.CustomHeight;
                    if (RhinoGet.GetNumber($"Sheet {(index == width ? "width" : "height")} on paper in mm", false, ref v, 1, 100000) != Result.Success)
                        return Result.Cancel;
                    if (index == width) s.CustomWidth = v; else s.CustomHeight = v;
                    if (!PaperSolver.IsValidPadding(s, s.Padding)) s.Padding = 0;
                }
                else if (index == padding)
                {
                    double v = s.Padding;
                    if (RhinoGet.GetNumber("Padding on paper in mm, between the sheet's edge and the printable area", false, ref v, 0, 100000) != Result.Success)
                        return Result.Cancel;
                    if (PaperSolver.IsValidPadding(s, v)) s.Padding = v;
                    else RhinoApp.WriteLine($"{PaperInfo.Name}: {v:0.#} mm of padding leaves no printable area on this sheet.");
                }
                else if (index == plane)
                {
                    s.Plane = gp.Option().CurrentListOptionIndex == 1 ? PaperPlanes.ActiveCPlane : PaperPlanes.Top;
                }
                else if (index == prefix)
                {
                    string text = string.Empty;
                    Result got = RhinoGet.GetString("Start of each sheet's name (Enter: the sheet size, e.g. A1-)", true, ref text);
                    if (got == Result.Nothing || (got == Result.Success && string.IsNullOrWhiteSpace(text))) s.NamePrefix = string.Empty;
                    else if (got == Result.Success) s.NamePrefix = text;
                    else return Result.Cancel;
                }
            }
        }

        /// <summary>Asks for the sheet's turn about its plane's Z: an angle, or two points along the sheet's bottom edge.</summary>
        private static Result AskRotation(Func<RhinoViewport, Plane> basePlane)
        {
            var gn = new GetNumber();
            gn.SetCommandPrompt("Rotation angle in degrees");
            gn.SetDefaultNumber(_rotation);
            gn.AcceptNothing(true);
            int byPoints = gn.AddOption("TwoPoints");
            GetResult r = gn.Get();
            if (r == GetResult.Nothing) return Result.Success;
            if (r == GetResult.Number)
            {
                double degrees = gn.Number() % 360;
                _rotation = degrees < 0 ? degrees + 360 : degrees;
                return Result.Success;
            }
            if (r != GetResult.Option || gn.Option().Index != byPoints) return Result.Cancel;

            var first = new GetPoint();
            first.SetCommandPrompt("Start of a line along the sheet's bottom edge");
            if (first.Get() != GetResult.Point) return Result.Cancel;
            Point3d a = first.Point();
            Plane plane = basePlane(first.View()?.ActiveViewport);

            var second = new GetPoint();
            second.SetCommandPrompt("End of the line");
            second.SetBasePoint(a, true);
            second.DrawLineFromPoint(a, true);
            if (second.Get() != GetResult.Point) return Result.Cancel;

            double? angle = PaperSolver.AngleAlong(plane, second.Point() - a);
            if (angle.HasValue) _rotation = angle.Value;
            return Result.Success;
        }

        /// <summary>
        /// Lines the sheet's bottom edge up with a picked line, or a polyline segment or curve at the picked point. The
        /// angle is kept, so every sheet placed after it matches.
        /// </summary>
        private static Result AskAlignment(Func<RhinoViewport, Plane> basePlane)
        {
            var go = new GetObject();
            go.SetCommandPrompt("Line to align the sheets' bottom edge with");
            go.GeometryFilter = ObjectType.Curve;
            go.SubObjectSelect = true;
            go.EnablePreSelect(false, true);
            if (go.Get() != GetResult.Object) return Result.Cancel;

            ObjRef picked = go.Object(0);
            Curve curve = picked.Curve();
            if (curve == null) return Result.Cancel;
            Vector3d direction;
            if (curve.IsLinear()) direction = curve.PointAtEnd - curve.PointAtStart;
            else
            {
                if (picked.CurveParameter(out double t) == null) t = curve.Domain.Mid;
                direction = curve.TangentAt(t);
            }

            double? angle = PaperSolver.AngleAlong(basePlane(go.View()?.ActiveViewport), direction);
            if (!angle.HasValue)
            {
                RhinoApp.WriteLine($"{PaperInfo.Name}: that line is square to the sheets' plane, so it gives no direction.");
                return Result.Success;
            }
            _rotation = angle.Value;
            return Result.Success;
        }
    }
}
