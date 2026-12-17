using System;
using System.Collections.Generic;
using System.Globalization;
using Rhino;
using Rhino.DocObjects;

namespace Numbat.Commands.Modelling.NumbatPaper
{
    /// <summary>
    /// Adds a sheet to the document on the nbPaper layer: outline, printable area and label, grouped. Every part
    /// carries the sheet's name; the outline also carries its layout, detail, scale and padding, which nbPaperSync reads.
    /// </summary>
    internal static class PaperBake
    {
        public const string LayerName = "nbPaper";

        /// <summary>The sheet's name, on every part.</summary>
        public const string UserKey = "numbat.paper";

        /// <summary>Which part: <see cref="PartSheet"/>, <see cref="PartPrintable"/> or <see cref="PartLabel"/>.</summary>
        public const string PartKey = "numbat.paper.part";
        public const string PartSheet = "sheet", PartPrintable = "printable", PartLabel = "label";

        /// <summary>On the outline only.</summary>
        public const string LayoutKey = "numbat.paper.layout", DetailKey = "numbat.paper.detail";
        public const string ScaleKey = "numbat.paper.scale", PaddingKey = "numbat.paper.padding";

        /// <summary>Returns false if nothing could be added.</summary>
        public static bool Add(RhinoDoc doc, PaperSettings s, PaperGeometry sheet, Guid layout, Guid detail)
        {
            int layer = EnsureLayer(doc);
            if (layer < 0) return false;

            ObjectAttributes Part(string part)
            {
                var a = new ObjectAttributes { LayerIndex = layer, Name = sheet.Name };
                a.SetUserString(UserKey, sheet.Name);
                a.SetUserString(PartKey, part);
                return a;
            }

            ObjectAttributes outlineAttributes = Part(PartSheet);
            outlineAttributes.SetUserString(ScaleKey, s.Scale.ToString("R", CultureInfo.InvariantCulture));
            outlineAttributes.SetUserString(PaddingKey, s.Padding.ToString("R", CultureInfo.InvariantCulture));
            if (layout != Guid.Empty) outlineAttributes.SetUserString(LayoutKey, layout.ToString());
            if (detail != Guid.Empty) outlineAttributes.SetUserString(DetailKey, detail.ToString());

            Guid outline = doc.Objects.AddPolyline(sheet.Outline, outlineAttributes);
            if (outline == Guid.Empty) return false;

            var parts = new List<Guid> { outline };
            if (sheet.Printable != null)
            {
                Guid printable = doc.Objects.AddPolyline(sheet.Printable, Part(PartPrintable));
                if (printable != Guid.Empty) parts.Add(printable);
            }
            if (sheet.Label != null)
            {
                Guid label = doc.Objects.AddText(sheet.Label, Part(PartLabel));
                if (label != Guid.Empty) parts.Add(label);
            }
            if (parts.Count > 1) doc.Groups.Add(parts);
            return true;
        }

        /// <summary>The top-level nbPaper layer; an existing one is used as it is.</summary>
        private static int EnsureLayer(RhinoDoc doc)
        {
            int index = doc.Layers.FindByFullPath(LayerName, -1);
            if (index >= 0) return index;
            if (!ModelComponent.IsValidComponentName(LayerName)) return -1;
            return doc.Layers.Add(new Layer { Name = LayerName });
        }
    }
}
