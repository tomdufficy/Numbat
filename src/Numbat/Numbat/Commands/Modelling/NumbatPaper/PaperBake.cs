using System;
using System.Collections.Generic;
using Rhino;
using Rhino.DocObjects;

namespace Numbat.Commands.Modelling.NumbatPaper
{
    /// <summary>Adds a sheet to the document on the nbPaper layer. Outline and label are grouped.</summary>
    internal static class PaperBake
    {
        public const string LayerName = "nbPaper";
        public const string UserKey = "numbat.paper";

        /// <summary>Returns false if nothing could be added.</summary>
        public static bool Add(RhinoDoc doc, PaperGeometry sheet)
        {
            int layer = EnsureLayer(doc);
            if (layer < 0) return false;

            var attributes = new ObjectAttributes { LayerIndex = layer, Name = sheet.Name };
            attributes.SetUserString(UserKey, sheet.Name);

            Guid outline = doc.Objects.AddPolyline(sheet.Outline, attributes);
            if (outline == Guid.Empty) return false;
            if (sheet.Label == null) return true;

            Guid label = doc.Objects.AddText(sheet.Label, attributes);
            if (label != Guid.Empty) doc.Groups.Add(new List<Guid> { outline, label });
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
