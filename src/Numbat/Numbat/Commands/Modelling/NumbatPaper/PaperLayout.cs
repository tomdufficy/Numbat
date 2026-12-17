using System;
using System.Collections.Generic;
using System.Reflection;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace Numbat.Commands.Modelling.NumbatPaper
{
    /// <summary>
    /// Layouts for sheets: one layout the size of the paper, with one detail filling the printable area. The detail
    /// looks straight down onto the sheet's plane, with the sheet's Y as up, at the drawing scale, and is locked.
    /// </summary>
    internal static class PaperLayout
    {
        /// <summary>Makes the layout and its detail. Returns false when Rhino refused either.</summary>
        public static bool Create(RhinoDoc doc, PaperSettings s, Plane sheetPlane, string name,
                                  out RhinoPageView page, out DetailViewObject detail)
        {
            detail = null;
            (double w, double h) = PaperSolver.PaperMm(s);
            double toPage = RhinoMath.UnitScale(UnitSystem.Millimeters, doc.PageUnitSystem);

            page = doc.Views.AddPageView(name, w * toPage, h * toPage);
            if (page == null) return false;

            double p = s.Padding * toPage;
            detail = page.AddDetailView(name, new Point2d(p, h * toPage - p), new Point2d(w * toPage - p, p),
                                        DefinedViewportProjection.Top);
            if (detail == null) return false;

            Fit(doc, detail, sheetPlane, s.Scale);
            return true;
        }

        /// <summary>Points the detail at the sheet's centre, turned with the sheet, at 1:<paramref name="scale"/>, and locks it.</summary>
        public static void Fit(RhinoDoc doc, DetailViewObject detail, Plane sheetPlane, double scale)
        {
            DetailView geometry = detail.DetailGeometry;
            geometry.IsProjectionLocked = false;
            detail.CommitChanges();

            RhinoViewport vp = detail.Viewport;
            vp.ChangeToParallelProjection(true);
            BoundingBox box = doc.Objects.BoundingBox;
            double distance = box.IsValid ? Math.Max(box.Diagonal.Length, 1) * 2 : 1000 * RhinoMath.UnitScale(UnitSystem.Meters, doc.ModelUnitSystem);
            vp.SetCameraLocations(sheetPlane.Origin, sheetPlane.Origin + sheetPlane.ZAxis * distance);
            vp.CameraUp = sheetPlane.YAxis;
            detail.CommitViewportChanges();

            geometry = detail.DetailGeometry;
            // 1 mm on paper shows N mm of model, each given in the document's own units: SetScale doesn't reliably
            // convert between units itself (a metres model came out 1000 times too small).
            geometry.SetScale(scale * RhinoMath.UnitScale(UnitSystem.Millimeters, doc.ModelUnitSystem), doc.ModelUnitSystem,
                              RhinoMath.UnitScale(UnitSystem.Millimeters, doc.PageUnitSystem), doc.PageUnitSystem);
            geometry.IsProjectionLocked = true;
            detail.CommitChanges();
        }

        /// <summary>The layout with this id, or null.</summary>
        public static RhinoPageView FindPage(RhinoDoc doc, Guid id)
        {
            foreach (RhinoPageView page in doc.Views.GetPageViews())
                if (page.MainViewport.Id == id) return page;
            return null;
        }

        /// <summary>The next free sheet number for this prefix, after every layout and sheet that already uses it.</summary>
        public static int NextNumber(RhinoDoc doc, string prefix)
        {
            int max = 0;
            foreach (RhinoPageView page in doc.Views.GetPageViews())
                max = Math.Max(max, PaperSolver.NumberIn(page.PageName, prefix));
            foreach (RhinoObject o in doc.Objects.GetObjectList(ObjectType.Curve))
                max = Math.Max(max, PaperSolver.NumberIn(o.Attributes.GetUserString(PaperBake.UserKey), prefix));
            return max + 1;
        }

        /// <summary>
        /// Rhino 9 and later: puts the layouts in the layout group called <paramref name="name"/>, made if missing.
        /// Rhino 8 has no layout groups; there it does nothing. Called by reflection because Numbat builds against
        /// RhinoCommon 8. Returns the group's name when the layouts were grouped.
        /// </summary>
        public static string Group(RhinoDoc doc, string name, IList<RhinoPageView> pages)
        {
            if (pages.Count == 0) return null;
            try
            {
                object table = typeof(RhinoDoc).GetProperty("PageViewGroups")?.GetValue(doc);
                Type groupType = typeof(RhinoDoc).Assembly.GetType("Rhino.DocObjects.PageViewGroup");
                if (table == null || groupType == null) return null;
                Type tableType = table.GetType();

                object existing = tableType.GetMethod("FindName", new[] { typeof(string) })?.Invoke(table, new object[] { name });
                if (existing != null)
                {
                    int index = (int)groupType.GetProperty("Index").GetValue(existing);
                    MethodInfo addTo = typeof(RhinoPageView).GetMethod("AddToPageViewGroup", new[] { typeof(int) });
                    if (addTo == null) return null;
                    foreach (RhinoPageView page in pages) addTo.Invoke(page, new object[] { index });
                    return name;
                }

                object group = Activator.CreateInstance(groupType);
                groupType.GetProperty("Name")?.SetValue(group, name);
                MethodInfo add = tableType.GetMethod("Add", new[] { groupType, typeof(IEnumerable<RhinoPageView>) });
                if (add == null) return null;
                add.Invoke(table, new object[] { group, pages });
                return name;
            }
            catch (Exception e)
            {
                RhinoApp.WriteLine($"{PaperInfo.Name}: the layouts could not be grouped ({e.GetBaseException().Message}).");
                return null;
            }
        }
    }
}
