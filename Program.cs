using Microsoft.EntityFrameworkCore;
using ShopBilling.Components;
using ShopBilling.Data;
using ShopBilling.Services;

var b = WebApplication.CreateBuilder(args);
b.Services.AddRazorComponents().AddInteractiveServerComponents();
// SQLite keeps this runnable with no setup. For SQL Server: add the SqlServer package and use o.UseSqlServer(...).
b.Services.AddDbContextFactory<AppDb>(o => o.UseSqlite(b.Configuration.GetConnectionString("Default") ?? "Data Source=shop.db"));
b.Services.AddScoped<BillingService>();
b.Services.AddScoped<CartState>();

var app = b.Build();
using (var scope = app.Services.CreateScope())
{
    var f = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDb>>();
    using var db = f.CreateDbContext();
    db.Database.EnsureCreated();
    Seed.Run(db);
}
app.UseStaticFiles();
app.UseAntiforgery();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
