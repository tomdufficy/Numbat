using System;
using System.Collections.Generic;
using System.Globalization;
using Rhino;
using Rhino.Geometry;

namespace Numbat.Commands.Modelling.NumbatHandrail
{
    /// <summary>
    /// Builds a handrail's pieces from its layout. Everything is boxes, cylinders and spheres (fast to make and to
    /// preview); only the continuous box rails and the glass channel are extruded from a mitred plan outline, so their
    /// corners meet cleanly. Heights are measured from each run's floor.
    /// </summary>
    internal sealed class HandrailBuilder
    {
        private readonly HandrailSettings _s;
        private readonly double _u;
        private readonly double _tol;
        private readonly HandrailGeometry _g = new HandrailGeometry();
        private readonly Dictionary<string, Brep> _shapes = new Dictionary<string, Brep>();
        private int _panelsOmitted, _baysEmpty;

        private HandrailBuilder(HandrailSettings s, double u, double tolerance)
        {
            _s = s;
            _u = u;
            _tol = tolerance;
        }

        /// <param name="u">Millimetres to model units.</param>
        /// <param name="unit">Unit abbreviation for the preview dimensions ("mm", "m").</param>
        public static HandrailGeometry Build(HandrailPath path, HandrailSettings settings, double u, double tolerance, string unit)
        {
            var b = new HandrailBuilder(settings, u, tolerance);
            if (path == null || path.IsEmpty) return b._g;
            HandrailLayout layout = HandrailSolver.Solve(path, settings, u);
            b.BuildAll(layout);
            b._g.Notes.AddRange(layout.Notes);
            b._g.Posts = layout.Posts.Count;
            b._g.Bays = layout.Bays.Count;
            b._g.Length = path.Length;
            if (settings.ShowDimensions) b.Dimensions(path, layout, unit);
            return b._g;
        }

        private double M(double mm) => mm * _u;

        // ---- heights above the floor (model units) -------------------------------------------------------

        /// <summary>Underside of the top rail: where panels and cables stop.</summary>
        private double RailUnderside
        {
            get
            {
                switch (_s.TopRail)
                {
                    case RailShape.Box: return M(_s.Height - _s.TopRailHeight);
                    case RailShape.Round: return M(_s.Height - _s.TopRailDiameter);
                    default: return M(_s.Height);
                }
            }
        }

        /// <summary>Where posts, bars and rods end at the top: under a box rail, at the centre of a round one.</summary>
        private double MemberTop => _s.TopRail == RailShape.Round ? M(_s.Height - _s.TopRailDiameter / 2) : RailUnderside;

        private bool HasBottomRail => _s.BottomRail && HandrailStyles.CanHaveBottomRail(_s.Style);

        /// <summary>Bottom of the infill: on top of the bottom rail, or the floor gap.</summary>
        private double InfillBottom => M(_s.FloorGap + (HasBottomRail ? _s.BottomRailHeight : 0));

        // ---- the whole handrail -------------------------------------------------------------------------

        private void BuildAll(HandrailLayout layout)
        {
            foreach (HandrailPost post in layout.Posts) Post(post);
            foreach ((Point3d post, Point3d wall) in layout.Tabs) Tab(post, wall);
            foreach ((Polyline line, bool closed) in layout.RailLines)
            {
                double floor = line[0].Z;
                TopRail(line, closed, floor);
                if (_s.Style == HandrailStyle.Glass)
                    Add(HandrailPart.Rails, BoxRail(line, closed, M(_s.ChannelWidth), floor, floor + M(_s.ChannelHeight)));
            }
            foreach (HandrailBay bay in layout.Bays)
            {
                if (bay.ClearLength <= _tol)
                {
                    _baysEmpty++;
                    continue;
                }
                if (HasBottomRail) BottomRail(bay);
                switch (_s.Style)
                {
                    case HandrailStyle.Bars: Bars(bay); break;
                    case HandrailStyle.Glass: Pane(bay); break;
                    case HandrailStyle.Tube: MidRails(bay); break;
                    case HandrailStyle.Cable: Cables(bay); break;
                    case HandrailStyle.Panel: Panel(bay); break;
                    case HandrailStyle.ZigZag: ZigZag(bay); break;
                }
            }
            if (_panelsOmitted > 0)
                _g.Notes.Add($"{_panelsOmitted} panel(s) left out: the bay is too small for the frame and gaps");
            if (_baysEmpty > 0)
                _g.Notes.Add($"{_baysEmpty} bay(s) left empty: shorter than the posts are wide");
        }

        /// <summary>Where posts start: on the floor, at the floor gap (raised), or below the floor (embedded).</summary>
        private double PostBottom
        {
            get
            {
                switch (_s.PostBase)
                {
                    case PostBase.Raised: return M(_s.FloorGap);
                    case PostBase.Embedded: return -M(_s.EmbedDepth);
                    default: return 0;
                }
            }
        }

        private void Post(HandrailPost post)
        {
            double bottom = PostBottom, height = MemberTop - bottom;
            if (height <= _tol) return;
            double size = M(_s.PostSize);
            string key = $"post|{_s.PostShape}|{K(size)}|{K(height)}";
            Brep shape = Shape(key, () => Column(_s.PostShape, size, height));
            AddPlaced(HandrailPart.Posts, key, "Post", shape, Place(post.Point + Vector3d.ZAxis * bottom, post.Along));

            // A raised railing can stand on feet: a slimmer leg on a square base plate under each post.
            if (_s.PostBase == PostBase.Raised && _s.SupportFeet && bottom > _tol)
            {
                double plate = Math.Min(M(8), bottom / 3), leg = size * 0.6, width = size * 2;
                string footKey = $"foot|{_s.PostShape}|{K(size)}|{K(bottom)}";
                Brep foot = Shape(footKey, () =>
                {
                    var b = new Box(Plane.WorldXY, new Interval(-width / 2, width / 2), new Interval(-width / 2, width / 2), new Interval(0, plate)).ToBrep();
                    Brep l = Column(_s.PostShape, leg, bottom - plate);
                    l.Translate(0, 0, plate);
                    b.Append(l);
                    return b;
                });
                AddPlaced(HandrailPart.Posts, footKey, "Support foot", foot, Place(post.Point, post.Along));
            }
        }

        private static Brep Column(PostShape shape, double size, double height) => shape == PostShape.Round
            ? new Cylinder(new Circle(Plane.WorldXY, size / 2), height).ToBrep(true, true)
            : new Box(Plane.WorldXY, new Interval(-size / 2, size / 2), new Interval(-size / 2, size / 2), new Interval(0, height)).ToBrep();

        /// <summary>Two square tabs from the end post's face to the wall: one under the top rail, one above the bottom of the infill.</summary>
        private void Tab(Point3d post, Point3d wall)
        {
            Vector3d dir = wall - post;
            dir.Z = 0;
            double reach = dir.Length;
            if (!dir.Unitize()) return;
            double start = M(_s.PostSize) / 2, len = reach - start, size = M(_s.TabSize);
            if (len <= _tol) return;
            string key = $"tab|{K(size)}|{K(len)}";
            Brep shape = Shape(key, () => BoxAlongX(len, size, size));
            double upper = MemberTop - M(75), lower = InfillBottom + M(75);
            foreach (double z in upper > lower ? new[] { upper, lower } : new[] { (upper + lower) / 2 })
                AddPlaced(HandrailPart.Rails, key, "Wall tab", shape, Place(post + dir * start + Vector3d.ZAxis * z, dir));
        }

        private void TopRail(Polyline line, bool closed, double floor)
        {
            switch (_s.TopRail)
            {
                case RailShape.Box:
                    Add(HandrailPart.Rails, BoxRail(line, closed, M(_s.TopRailWidth), floor + M(_s.Height - _s.TopRailHeight), floor + M(_s.Height)));
                    break;
                case RailShape.Round:
                    RoundRail(line, closed, M(_s.TopRailDiameter), floor + M(_s.Height - _s.TopRailDiameter / 2));
                    break;
            }
        }

        private void BottomRail(HandrailBay bay)
        {
            double z = bay.Start.Z + M(_s.FloorGap + _s.BottomRailHeight / 2);
            double len = bay.ClearLength;
            double w = M(_s.BottomRailWidth), h = M(_s.BottomRailHeight);
            string key = $"brail|{K(w)}|{K(h)}|{K(len)}";
            Brep shape = Shape(key, () => BoxAlongX(len, w, h));
            AddPlaced(HandrailPart.Rails, key, "Bottom rail", shape, Place(bay.At(bay.ClearStart, z), bay.Dir));
        }

        // ---- infill -------------------------------------------------------------------------------------

        private void Bars(HandrailBay bay)
        {
            double len = bay.ClearLength, b = M(_s.BarSize), gap = M(_s.BarGap);
            if (len <= gap) return; // the opening is already narrow enough
            int n = (int)Math.Ceiling((len - gap) / (b + gap) - 1e-9);
            if (n <= 0) return;
            double clear = (len - n * b) / (n + 1);
            double bottom = InfillBottom, top = MemberTop;
            if (top - bottom <= _tol) return;
            string key = $"bar|{K(b)}|{K(top - bottom)}";
            Brep shape = Shape(key, () => new Box(Plane.WorldXY, new Interval(-b / 2, b / 2), new Interval(-b / 2, b / 2), new Interval(0, top - bottom)).ToBrep());
            for (int i = 0; i < n; i++)
            {
                double d = bay.ClearStart + clear * (i + 1) + b * (i + 0.5);
                AddPlaced(HandrailPart.Infill, key, "Bar", shape, Place(bay.At(d, bay.Start.Z + bottom), bay.Dir));
            }
        }

        private void MidRails(HandrailBay bay)
        {
            int n = _s.MidRails;
            if (n <= 0) return;
            double d = M(_s.MidRailDiameter), len = bay.ClearLength;
            // The lowest mid-rail's underside sits the floor gap above the floor; the rest are spaced evenly up to the top rail.
            double low = M(_s.FloorGap) + d / 2, high = MemberTop;
            if (high - low <= d) return;
            string key = $"mid|{K(d)}|{K(len)}";
            Brep shape = Shape(key, () => CylinderAlongX(len, d / 2));
            for (int k = 0; k < n; k++)
            {
                double z = bay.Start.Z + low + (high - low) * k / n;
                AddPlaced(HandrailPart.Rails, key, "Mid-rail", shape, Place(bay.At(bay.ClearStart, z), bay.Dir));
            }
        }

        /// <summary>Cables run from post centre to post centre, as if threaded through the posts.</summary>
        private void Cables(HandrailBay bay)
        {
            double d = M(_s.CableDiameter), gap = M(_s.CableGap), len = bay.Length;
            double low = M(_s.FloorGap), high = RailUnderside;
            if (high - low <= d) return;
            int n = Math.Max(1, (int)Math.Ceiling((high - low) / (gap + d) - 1e-9));
            double step = (high - low) / n;
            string key = $"cable|{K(d)}|{K(len)}";
            Brep shape = Shape(key, () => CylinderAlongX(len, d / 2));
            for (int k = 0; k < n; k++)
                AddPlaced(HandrailPart.Infill, key, "Cable", shape, Place(bay.At(0, bay.Start.Z + low + k * step), bay.Dir));
        }

        private void Panel(HandrailBay bay)
        {
            double side = M(_s.PanelSideGap), fw = M(_s.FrameWidth), fd = M(_s.FrameDepth), t = M(_s.SheetThickness);
            double w = bay.ClearLength - 2 * side;
            double z0 = InfillBottom, z1 = RailUnderside - M(_s.PanelTopGap);
            double h = z1 - z0;
            if (w <= 2 * fw + _tol || h <= 2 * fw + _tol)
            {
                _panelsOmitted++;
                return;
            }
            Transform at = Place(bay.At(bay.ClearStart + side, bay.Start.Z + z0), bay.Dir);

            string frameKey = $"frame|{_s.MitredFrame}|{K(w)}|{K(h)}|{K(fw)}|{K(fd)}";
            Brep frame = Shape(frameKey, () => _s.MitredFrame ? MitredFrame(w, h, fw, fd) : SolidFrame(w, h, fw, fd));
            if (frame != null) AddPlaced(HandrailPart.Infill, frameKey, "Panel frame", frame, at);

            string sheetKey = $"sheet|{K(w)}|{K(h)}|{K(fw)}|{K(t)}";
            Brep sheet = Shape(sheetKey, () => new Box(Plane.WorldXY, new Interval(fw, w - fw), new Interval(-t / 2, t / 2), new Interval(fw, h - fw)).ToBrep());
            AddPlaced(HandrailPart.Infill, sheetKey, "Panel sheet", sheet, at);

            // Two fixing clips each side, from the post face to the frame.
            if (side > _tol)
            {
                double clipH = fw, clipD = Math.Max(fd / 3, M(4));
                string clipKey = $"clip|{K(side)}|{K(clipH)}|{K(clipD)}";
                Brep clip = Shape(clipKey, () => new Box(Plane.WorldXY, new Interval(0, side), new Interval(-clipD / 2, clipD / 2), new Interval(-clipH / 2, clipH / 2)).ToBrep());
                foreach (double f in new[] { 0.2, 0.8 })
                {
                    double z = bay.Start.Z + z0 + h * f;
                    AddPlaced(HandrailPart.Infill, clipKey, "Panel clip", clip, Place(bay.At(bay.ClearStart, z), bay.Dir));
                    AddPlaced(HandrailPart.Infill, clipKey, "Panel clip", clip, Place(bay.At(bay.ClearEnd, z), -bay.Dir));
                }
            }
        }

        private void Pane(HandrailBay bay)
        {
            double t = M(_s.GlassThickness), len = bay.ClearLength;
            double z0 = M(HandrailSettings.GlassSeat), z1 = RailUnderside;
            if (z1 - z0 <= _tol) return;
            string key = $"pane|{K(t)}|{K(len)}|{K(z1 - z0)}";
            Brep shape = Shape(key, () => new Box(Plane.WorldXY, new Interval(0, len), new Interval(-t / 2, t / 2), new Interval(0, z1 - z0)).ToBrep());
            AddPlaced(HandrailPart.Glass, key, "Glass pane", shape, Place(bay.At(bay.ClearStart, bay.Start.Z + z0), bay.Dir));
        }

        private void ZigZag(HandrailBay bay)
        {
            double r = M(_s.RodDiameter) / 2, len = bay.ClearLength - 2 * r;
            double low = InfillBottom + r, high = MemberTop - r;
            if (len <= _tol || high - low <= _tol) return;
            int n = Math.Max(1, (int)Math.Round(len / M(_s.RodPitch)));
            Vector3d side = Vector3d.CrossProduct(Vector3d.ZAxis, bay.Dir);
            Point3d prev = bay.At(bay.ClearStart + r, bay.Start.Z + high);
            for (int i = 1; i <= n; i++)
            {
                Point3d next = bay.At(bay.ClearStart + r + len * i / n, bay.Start.Z + (i % 2 == 1 ? low : high));
                Vector3d axis = next - prev;
                double rodLen = axis.Length;
                axis.Unitize();
                // Each rod runs a radius past both ends, so neighbouring rods overlap at the turns.
                string key = $"rod|{K(r)}|{K(rodLen)}";
                Brep shape = Shape(key, () => CylinderAlongX(rodLen + 2 * r, r, -r));
                var plane = new Plane(prev, axis, side);
                AddPlaced(HandrailPart.Infill, key, "Rod", shape, Transform.PlaneToPlane(Plane.WorldXY, plane));
                prev = next;
            }
        }

        // ---- shapes -------------------------------------------------------------------------------------

        /// <summary>A box rail along a polyline, extruded from its mitred plan outline (closed runs: a ring).</summary>
        private Brep BoxRail(Polyline line, bool closed, double width, double z0, double z1)
        {
            var pts = new List<Point3d>(line);
            if (closed && pts.Count > 1 && pts[0].DistanceTo(pts[pts.Count - 1]) <= _tol) pts.RemoveAt(pts.Count - 1);
            int n = pts.Count;
            if (n < 2 || z1 - z0 <= _tol) return null;
            var left = new List<Point3d>();
            var right = new List<Point3d>();
            double half = width / 2;
            for (int i = 0; i < n; i++)
            {
                bool hasIn = closed || i > 0, hasOut = closed || i < n - 1;
                Vector3d nIn = hasIn ? Normal(pts[(i - 1 + n) % n], pts[i]) : Vector3d.Unset;
                Vector3d nOut = hasOut ? Normal(pts[i], pts[(i + 1) % n]) : Vector3d.Unset;
                Vector3d offset;
                if (hasIn && hasOut)
                {
                    Vector3d m = nIn + nOut;
                    if (!m.Unitize()) m = nIn;
                    double cos = Math.Max(0.25, m * nIn); // mitres of very sharp corners are capped at 4× the half width
                    offset = m * (half / cos);
                }
                else offset = (hasIn ? nIn : nOut) * half;
                left.Add(Flat(pts[i] + offset, z0));
                right.Add(Flat(pts[i] - offset, z0));
            }

            var loops = new List<Curve>();
            if (closed)
            {
                left.Add(left[0]);
                right.Add(right[0]);
                loops.Add(new PolylineCurve(left));
                loops.Add(new PolylineCurve(right));
            }
            else
            {
                var outline = new List<Point3d>(left);
                for (int i = n - 1; i >= 0; i--) outline.Add(right[i]);
                outline.Add(left[0]);
                loops.Add(new PolylineCurve(outline));
            }
            Brep[] planar = Brep.CreatePlanarBreps(loops, _tol);
            if (planar == null || planar.Length == 0 || planar[0].Faces.Count == 0) return null;
            return planar[0].Faces[0].CreateExtrusion(new LineCurve(Point3d.Origin, new Point3d(0, 0, z1 - z0)), true);
        }

        /// <summary>A round rail: a cylinder per segment and a ball at each corner.</summary>
        private void RoundRail(Polyline line, bool closed, double diameter, double z)
        {
            double r = diameter / 2;
            int n = line.Count;
            for (int i = 0; i < n - 1; i++)
            {
                Point3d a = Flat(line[i], z), b = Flat(line[i + 1], z);
                double len = a.DistanceTo(b);
                if (len <= _tol) continue;
                Add(HandrailPart.Rails, new Cylinder(new Circle(new Plane(a, b - a), r), len).ToBrep(true, true));
            }
            for (int i = closed ? 0 : 1; i < n - 1; i++) Add(HandrailPart.Rails, new Sphere(Flat(line[i], z), r).ToBrep());
        }

        private static Brep BoxAlongX(double len, double w, double h) =>
            new Box(Plane.WorldXY, new Interval(0, len), new Interval(-w / 2, w / 2), new Interval(-h / 2, h / 2)).ToBrep();

        private static Brep CylinderAlongX(double len, double r, double start = 0) =>
            new Cylinder(new Circle(new Plane(new Point3d(start, 0, 0), Vector3d.YAxis, Vector3d.ZAxis), r), len).ToBrep(true, true);

        /// <summary>A frame in the XZ plane, w wide, h high, one piece.</summary>
        private Brep SolidFrame(double w, double h, double fw, double fd)
        {
            Curve outer = Rect(0, w, 0, h), inner = Rect(fw, w - fw, fw, h - fw);
            Brep[] planar = Brep.CreatePlanarBreps(new[] { outer, inner }, _tol);
            if (planar == null || planar.Length == 0 || planar[0].Faces.Count == 0) return null;
            Brep b = planar[0].Faces[0].CreateExtrusion(new LineCurve(Point3d.Origin, new Point3d(0, fd, 0)), true);
            b?.Translate(0, -fd / 2, 0);
            return b;
        }

        /// <summary>A frame of four mitred members, joined into one piece.</summary>
        private Brep MitredFrame(double w, double h, double fw, double fd)
        {
            var corners = new[]
            {
                new[] { new Point2d(0, 0), new Point2d(w, 0), new Point2d(w - fw, fw), new Point2d(fw, fw) },
                new[] { new Point2d(w, 0), new Point2d(w, h), new Point2d(w - fw, h - fw), new Point2d(w - fw, fw) },
                new[] { new Point2d(w, h), new Point2d(0, h), new Point2d(fw, h - fw), new Point2d(w - fw, h - fw) },
                new[] { new Point2d(0, h), new Point2d(0, 0), new Point2d(fw, fw), new Point2d(fw, h - fw) },
            };
            var parts = new List<Brep>();
            foreach (Point2d[] quad in corners)
            {
                var pl = new Polyline();
                foreach (Point2d p in quad) pl.Add(new Point3d(p.X, 0, p.Y));
                pl.Add(pl[0]);
                Brep[] planar = Brep.CreatePlanarBreps(pl.ToNurbsCurve(), _tol);
                if (planar == null || planar.Length == 0 || planar[0].Faces.Count == 0) continue;
                Brep member = planar[0].Faces[0].CreateExtrusion(new LineCurve(Point3d.Origin, new Point3d(0, fd, 0)), true);
                if (member == null) continue;
                member.Translate(0, -fd / 2, 0);
                parts.Add(member);
            }
            if (parts.Count == 0) return null;
            // Kept as separate faces of one polysurface so the mitre joints stay visible.
            var frame = new Brep();
            foreach (Brep p in parts) frame.Append(p);
            return frame;
        }

        private static Curve Rect(double x0, double x1, double z0, double z1) => new PolylineCurve(new[]
        {
            new Point3d(x0, 0, z0), new Point3d(x1, 0, z0), new Point3d(x1, 0, z1), new Point3d(x0, 0, z1), new Point3d(x0, 0, z0),
        });

        // ---- helpers ------------------------------------------------------------------------------------

        private Brep Shape(string key, Func<Brep> make)
        {
            if (!_shapes.TryGetValue(key, out Brep shape))
            {
                shape = make();
                _shapes[key] = shape;
            }
            return shape;
        }

        private void Add(HandrailPart part, Brep brep)
        {
            if (brep != null) _g.Members.Add(new HandrailMember { Part = part, Shape = brep });
        }

        private void AddPlaced(HandrailPart part, string key, string label, Brep shape, Transform xform)
        {
            if (shape != null) _g.Members.Add(new HandrailMember { Part = part, Key = key, Label = label, Shape = shape, Xform = xform });
        }

        /// <summary>From the origin to a point, X along the run, Y across it, Z up.</summary>
        private static Transform Place(Point3d at, Vector3d along) =>
            Transform.PlaneToPlane(Plane.WorldXY, new Plane(at, along, Vector3d.CrossProduct(Vector3d.ZAxis, along)));

        private static Vector3d Normal(Point3d a, Point3d b)
        {
            Vector3d d = b - a;
            d.Z = 0;
            d.Unitize();
            return Vector3d.CrossProduct(Vector3d.ZAxis, d);
        }

        private static Point3d Flat(Point3d p, double z) => new Point3d(p.X, p.Y, z);

        /// <summary>A length in a shape key: model units to 0.01 mm, so equal pieces share one block.</summary>
        private string K(double model) => Math.Round(model / _u, 2).ToString(CultureInfo.InvariantCulture);

        // ---- preview dimensions -------------------------------------------------------------------------

        private void Dimensions(HandrailPath path, HandrailLayout layout, string unit)
        {
            double above = M(_s.Height + 150), tick = M(40), lift = M(70);
            bool glass = _s.Style == HandrailStyle.Glass;
            foreach ((Point3d a, Point3d b, int bays) in layout.Segments)
            {
                Point3d p = Flat(a, a.Z + above), q = Flat(b, b.Z + above);
                _g.DimLines.Add(new Line(p, q));
                _g.DimLines.Add(new Line(p - Vector3d.ZAxis * tick, p + Vector3d.ZAxis * tick));
                _g.DimLines.Add(new Line(q - Vector3d.ZAxis * tick, q + Vector3d.ZAxis * tick));
                double len = a.DistanceTo(b);
                string text = Format(len, unit);
                if (bays > 1) text += $"  ·  {bays} × {Format(len / bays, unit)}";
                if (glass && bays == 1) text += "  ·  1 pane";
                Point3d mid = (p + q) / 2;
                _g.DimLabels.Add((mid + Vector3d.ZAxis * lift, text));
            }

            // Height, beside the first node of the first run, on the outside.
            HandrailRun run = path.Runs[0];
            Vector3d dir = HandrailSolver.Direction(run.Segment(0));
            Vector3d outward = -Vector3d.CrossProduct(Vector3d.ZAxis, dir) * M(250);
            Point3d foot = run.Nodes[0] + outward;
            Point3d head = foot + Vector3d.ZAxis * M(_s.Height);
            _g.DimLines.Add(new Line(foot, head));
            _g.DimLines.Add(new Line(foot - dir * tick, foot + dir * tick));
            _g.DimLines.Add(new Line(head - dir * tick, head + dir * tick));
            _g.DimLabels.Add(((foot + head) / 2, "h " + Format(M(_s.Height), unit)));
        }

        /// <summary>A length in model units, to about a millimetre, with its unit.</summary>
        private string Format(double model, string unit)
        {
            int decimals = Math.Max(0, Math.Min(6, (int)Math.Ceiling(-Math.Log10(_u) - 1e-9)));
            return model.ToString("F" + decimals, CultureInfo.InvariantCulture) + " " + unit;
        }
    }
}
