using Numbat.Commands.Demo;
using Rhino;
using Rhino.Commands;

namespace Numbat.Commands.Analysis.NumbatAf
{
    /// <summary>
    /// Demo: adds the demo district of some 450 storey volumes (<see cref="DemoSite"/>, shared by every demo) on an
    /// "nbAF demo" layer, as plain geometry, the same as a user's own model. nbAF doesn't track it until the user adds
    /// it in the window, so nbAF can be tried from the start. Running it again replaces the layer's contents. Shipped in
    /// every build but hidden. Dimensions are in metres and converted to the model's units, so it works in mm and m files.
    /// </summary>
    // Hidden: works when typed in full, but doesn't appear in autocomplete, so typing "nb" only offers nbAF.
    [CommandStyle(Style.Hidden)]
    public class NumbatAfDemoCommand : Command
    {
        private const string LayerName = "nbAF demo";

        public override string EnglishName => "nbAFDemo";

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Result result = DemoSite.Add(doc, LayerName, AfInfo.Name, out int count);
            if (result != Result.Success) return result;
            RhinoApp.WriteLine($"{AfInfo.Name}: added {count} storey volumes on layer \"{LayerName}\". To try nbAF, run nbAF, " +
                               "select the volumes and click Add.");
            return Result.Success;
        }
    }
}
