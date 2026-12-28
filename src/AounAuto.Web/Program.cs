using AounAuto.UI.Services;
using AounAuto.Web;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// L'appli est servie par l'API : même adresse, pas de CORS.
builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddMudServices();
builder.Services.AddAuthorizationCore();
builder.Services.AddScoped<EtatConnexion>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<EtatConnexion>());
builder.Services.AddScoped<ClientApi>();
builder.Services.AddScoped<DroitsConnexion>();
builder.Services.AddScoped<EtatGarage>();

await builder.Build().RunAsync();
