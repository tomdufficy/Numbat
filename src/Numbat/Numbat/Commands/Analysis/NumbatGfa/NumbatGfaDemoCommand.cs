using Numbat.Commands.Demo;
using Rhino;
using Rhino.Commands;

namespace Numbat.Commands.Analysis.NumbatGfa
{
    /// <summary>
    /// Demo: adds the demo district of some 450 storey volumes (<see cref="DemoSite"/>, shared by every demo) on an
    /// "nbGFA demo" layer, as plain geometry with no uses, the same as a user's own model, to try nbGFA on. Running it
    /// again replaces the layer's contents. Shipped in every build but hidden (see CLAUDE.md: demo commands).
    /// Dimensions are in metres and converted to the model's units, so it works in mm and m files alike.
    /// </summary>
    // Hidden: works when typed in full, but doesn't appear in autocomplete, so typing "nb" only offers nbGFA.
    [CommandStyle(Style.Hidden)]
    public class NumbatGfaDemoCommand : Command
    {
        private const string LayerName = "nbGFA demo";

        public override string EnglishName => "nbGFADemo";

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Result result = DemoSite.Add(doc, LayerName, GfaInfo.Name, out int count);
            if (result != Result.Success) return result;
            RhinoApp.WriteLine($"{GfaInfo.Name}: added {count} storey volumes on layer \"{LayerName}\". To try nbGFA, run nbGFA, " +
                               "select some volumes and click a use.");
            return Result.Success;
        }
    }
}
