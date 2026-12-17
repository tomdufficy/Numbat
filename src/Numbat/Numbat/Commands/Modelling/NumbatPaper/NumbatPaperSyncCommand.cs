using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace Numbat.Commands.Modelling.NumbatPaper
{
    /// <summary>
    /// Brings nbPaper's layouts back in line with their sheets: each detail is re-centred and turned to match its sheet
    /// (after the sheet was moved or rotated), and a layout's new name is copied to its sheet and label.
    /// </summary>
    [CommandStyle(Style.Hidden)]
    public class NumbatPaperSyncCommand : Command
    {
        public override string EnglishName => PaperInfo.Name + "Sync";

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            int synced = 0, renamed = 0, missing = 0, copies = 0, broken = 0;
            var seen = new HashSet<Guid>();

            foreach (RhinoObject o in doc.Objects.GetObjectList(ObjectType.Curve).ToList())
            {
                ObjectAttributes a = o.Attributes;
                if (a.GetUserString(PaperBake.PartKey) != PaperBake.PartSheet) continue;
                if (!Guid.TryParse(a.GetUserString(PaperBake.LayoutKey), out Guid layoutId)) continue;

                // A copied sheet points at the same layout as its original: only the first one drives it.
                if (!seen.Add(layoutId)) { copies++; continue; }

                RhinoPageView page = PaperLayout.FindPage(doc, layoutId);
                DetailViewObject detail = Guid.TryParse(a.GetUserString(PaperBake.DetailKey), out Guid detailId)
                    ? doc.Objects.FindId(detailId) as DetailViewObject
                    : null;
                if (page == null || detail == null) { missing++; continue; }

                Plane? plane = (o.Geometry as Curve) != null && ((Curve)o.Geometry).TryGetPolyline(out Polyline outline)
                    ? PaperSolver.PlaneFromOutline(outline)
                    : null;
                bool scaleRead = double.TryParse(a.GetUserString(PaperBake.ScaleKey), NumberStyles.Float, CultureInfo.InvariantCulture, out double scale);
                if (!plane.HasValue || !scaleRead || !PaperSolver.IsValidScale(scale)) { broken++; continue; }

                PaperLayout.Fit(doc, detail, plane.Value, scale);
                synced++;

                string name = page.PageName;
                if (!string.IsNullOrEmpty(name) && name != a.GetUserString(PaperBake.UserKey))
                {
                    Rename(doc, o, name);
                    renamed++;
                }
            }

            doc.Views.Redraw();
            string text = $"{PaperInfo.Name}: {synced} layout{(synced == 1 ? "" : "s")} lined up with {(synced == 1 ? "its sheet" : "their sheets")}";
            if (renamed > 0) text += $", {renamed} sheet{(renamed == 1 ? "" : "s")} renamed after {(renamed == 1 ? "its" : "their")} layout";
            text += ".";
            if (missing > 0) text += $" {missing} sheet{(missing == 1 ? "'s layout or detail was" : "s' layouts or details were")} deleted.";
            if (copies > 0) text += $" {copies} copied sheet{(copies == 1 ? " has" : "s have")} no layout of {(copies == 1 ? "its" : "their")} own.";
            if (broken > 0) text += $" {broken} sheet{(broken == 1 ? " was" : "s were")} changed so much that it can't be read (no longer a rectangle).";
            RhinoApp.WriteLine(text);
            return Result.Success;
        }

        /// <summary>Gives the sheet and the other parts of its group the layout's name.</summary>
        private static void Rename(RhinoDoc doc, RhinoObject sheet, string name)
        {
            var parts = new List<RhinoObject> { sheet };
            foreach (int group in sheet.Attributes.GetGroupList() ?? new int[0])
                foreach (RhinoObject member in doc.Groups.GroupMembers(group))
                    if (member.Id != sheet.Id && member.Attributes.GetUserString(PaperBake.PartKey) != null) parts.Add(member);

            foreach (RhinoObject part in parts)
            {
                ObjectAttributes a = part.Attributes.Duplicate();
                a.Name = name;
                a.SetUserString(PaperBake.UserKey, name);
                if (a.GetUserString(PaperBake.PartKey) == PaperBake.PartLabel && part.Geometry is TextEntity text)
                {
                    var renamed = (TextEntity)text.Duplicate();
                    renamed.PlainText = name;
                    doc.Objects.Replace(part.Id, renamed);
                }
                doc.Objects.ModifyAttributes(part.Id, a, true);
            }
        }
    }
}
