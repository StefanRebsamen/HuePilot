using HuePilot.Simulator.Components;
using HuePilot.Simulator.Simulation;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(SimulatorState.CreateDefault());
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

var app = builder.Build();
app.UseHttpsRedirection();
app.UseAntiforgery();
app.MapHueV2Endpoints();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();

namespace HuePilot.Simulator
{
    public partial class Program;
}
