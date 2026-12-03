using ActualLab.Fusion;
using ActualLab.Fusion.Blazor;
using Microsoft.AspNetCore.Components;

namespace BlazorInventory.Components;

public sealed partial class Routes
{
    [Parameter] public string SessionId { get; set; } = "";
    [Parameter] public string RenderModeKey { get; set; } = "";

    [Inject] private ILogger<Routes> Logger { get; set; } = null!;

    protected override void OnInitialized()
    {
        CircuitHub.SessionResolver.Session = new Session(SessionId);

        if (CircuitHub.IsInteractive)
            CircuitHub.Initialize(this.GetDispatcher(), RenderModeDef.GetOrDefault(RenderModeKey));
    }
}
