using System;
using System.Linq;
using AtlasPlot.Automation;
using AtlasPlot.Interactivity;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace AtlasPlot.Blazor
{
    /// <summary>
    /// The figure for a screen reader, in the page but not seen: what its axes show, which describes the figure as the keyboard
    /// comes to it, and a line read aloud as the keyboard moves among its elements, a value changes or a message appears.
    /// </summary>
    internal sealed class FigureReader : ComponentBase, IDisposable
    {
        private FigureHost of;
        private string said = "", summary = "";

        [Parameter] public FigureHost Host { get; set; }

        /// <summary>The id of the element that describes the figure.</summary>
        [Parameter] public string Id { get; set; }

        protected override void OnParametersSet()
        {
            if (of == Host) return;
            Dispose();
            of = Host;
            of.Automation.FocusChanged += Read;
            of.Automation.ValueChanged += Read;
            of.Automation.Announced += Say;
        }

        private void Read(AutomationPeer peer)
        {
            summary = Summary();
            Say(of.Automation.Ask(() => AutomationTree.Read(peer)));
        }

        /// <summary>Describes the figure as it is now.</summary>
        public void Update()
        {
            string now = Summary();
            if (now == summary) return;
            summary = now;
            StateHasChanged();
        }

        private string Summary()
        {
            return of.Automation.Ask(() => string.Join(" ", of.Automation.Peers()
                .Where(p => p.GetAutomationControlType() == AutomationControlType.Image).Select(AutomationTree.Read)));
        }

        private void Say(string text)
        {
            said = text;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder b)
        {
            const string hidden = "position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%);white-space:nowrap";
            b.OpenElement(0, "div");
            b.AddAttribute(1, "id", Id);
            b.AddAttribute(2, "style", hidden);
            b.AddContent(3, summary);
            b.CloseElement();
            b.OpenElement(4, "div");
            b.AddAttribute(5, "aria-live", "polite");
            b.AddAttribute(6, "style", hidden);
            b.AddContent(7, said);
            b.CloseElement();
        }

        public void Dispose()
        {
            if (of == null) return;
            of.Automation.FocusChanged -= Read;
            of.Automation.ValueChanged -= Read;
            of.Automation.Announced -= Say;
            of = null;
        }
    }
}
