using System;
using System.Globalization;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;

namespace Numbat.Commands.Modelling.NumbatPaper
{
    /// <summary>
    /// Draws a rectangle the size of a paper sheet at a drawing scale (for example A1 at 1:200), centred on a picked
    /// point on the active CPlane. Interactive: a popup asks for the sheet, then the sheet follows the mouse until
    /// it is placed. Esc while placing goes back to the popup; Cancel or Esc in the popup ends the command.
    /// Scripted (-nbPaper): the popup's choices are command-line options.
    /// </summary>
    public class NumbatPaperCommand : Command
    {
        /// <summary>Turn of the sheet about the CPlane's Z, in degrees. Kept for the Rhino session.</summary>
        private static double _rotation;

        public override string EnglishName => PaperInfo.Name;

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            PaperSettings settings = PaperSettings.Load();
            bool interactive = mode == RunMode.Interactive;

            while (true)
            {
                if (interactive)
                {
                    PaperSettings chosen = PaperDialog.Ask(RhinoEtoApp.MainWindow, doc, settings);
                    if (chosen == null) return Result.Cancel;
                    settings = chosen;
                    settings.Save();
                }

                Result placed = Place(doc, settings, !interactive, out Plane sheetPlane);
                if (placed == Result.Cancel && interactive) continue; // back to the popup
                if (placed != Result.Success) return placed;

                if (!interactive) settings.Save();
                PaperGeometry sheet = PaperBuilder.Build(settings, doc, sheetPlane);
                if (!PaperBake.Add(doc, sheet))
                {
                    RhinoApp.WriteLine($"{PaperInfo.Name}: the sheet could not be added.");
                    return Result.Failure;
                }
                doc.Views.Redraw();
                (double w, double h) = PaperSolver.ModelSize(settings, doc);
                RhinoApp.WriteLine($"{PaperInfo.Name}: {sheet.Name} added on layer {PaperBake.LayerName}, " +
                                   $"{PaperSolver.FormatLength(w, doc)} × {PaperSolver.FormatLength(h, doc)}.");
                return Result.Success;
            }
        }

        /// <summary>Asks for the sheet's centre with a live preview. With <paramref name="withSettings"/>, the sheet's
        /// size, orientation, scale and label are options too (scripted mode).</summary>
        private static Result Place(RhinoDoc doc, PaperSettings s, bool withSettings, out Plane sheetPlane)
        {
            sheetPlane = Plane.WorldXY;
            var sizes = (PaperSize[])Enum.GetValues(typeof(PaperSize));

            while (true)
            {
                var gp = new GetPoint();
                string turned = _rotation == 0 ? string.Empty : $", turned {_rotation.ToString("0.##", CultureInfo.CurrentCulture)}°";
                gp.SetCommandPrompt($"Centre of the {PaperSolver.Name(s)} sheet{turned}");
                int rotate = gp.AddOption("Rotate");

                int size = -1, scale = -1, width = -1, height = -1;
                OptionToggle landscape = null, label = null;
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
                    label = new OptionToggle(s.Label, "Off", "On");
                    gp.AddOptionToggle("Label", ref label);
                }

                gp.DynamicDraw += (sender, e) =>
                {
                    Plane cplane = e.Viewport.ConstructionPlane();
                    PaperGeometry preview = PaperBuilder.Build(s, doc, PaperSolver.SheetPlane(cplane, e.CurrentPoint, _rotation));
                    System.Drawing.Color colour = Rhino.ApplicationSettings.AppearanceSettings.FeedbackColor;
                    e.Display.DrawPolyline(preview.Outline, colour, 2);
                    if (preview.Label != null) e.Display.DrawAnnotation(preview.Label, colour);
                };

                GetResult result = gp.Get();
                if (result == GetResult.Point)
                {
                    Plane cplane = gp.View()?.ActiveViewport.ConstructionPlane() ?? doc.Views.ActiveView.ActiveViewport.ConstructionPlane();
                    sheetPlane = PaperSolver.SheetPlane(cplane, gp.Point(), _rotation);
                    return Result.Success;
                }
                if (result != GetResult.Option) return Result.Cancel;

                int index = gp.Option().Index;
                if (landscape != null) s.Landscape = landscape.CurrentValue;
                if (label != null) s.Label = label.CurrentValue;

                if (index == rotate)
                {
                    if (AskRotation() == Result.Cancel) return Result.Cancel;
                }
                else if (index == size)
                {
                    s.Size = sizes[gp.Option().CurrentListOptionIndex];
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
                }
            }
        }

        /// <summary>Asks for the sheet's turn about the CPlane's Z: an angle, or two points along the sheet's bottom edge.</summary>
        private static Result AskRotation()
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
                _rotation = Normalise(gn.Number());
                return Result.Success;
            }
            if (r != GetResult.Option || gn.Option().Index != byPoints) return Result.Cancel;

            var first = new GetPoint();
            first.SetCommandPrompt("Start of a line along the sheet's bottom edge");
            if (first.Get() != GetResult.Point) return Result.Cancel;
            Point3d a = first.Point();
            Plane cplane = first.View().ActiveViewport.ConstructionPlane();

            var second = new GetPoint();
            second.SetCommandPrompt("End of the line");
            second.SetBasePoint(a, true);
            second.DrawLineFromPoint(a, true);
            if (second.Get() != GetResult.Point) return Result.Cancel;

            Vector3d along = second.Point() - a;
            double x = along * cplane.XAxis, y = along * cplane.YAxis;
            if (Math.Abs(x) < RhinoMath.ZeroTolerance && Math.Abs(y) < RhinoMath.ZeroTolerance) return Result.Success;
            _rotation = Normalise(RhinoMath.ToDegrees(Math.Atan2(y, x)));
            return Result.Success;
        }

        private static double Normalise(double degrees)
        {
            degrees %= 360;
            return degrees < 0 ? degrees + 360 : degrees;
        }
    }
}
