using SalesCRM.API.Extensions;
using SalesCRM.API.Middleware;
using SalesCRM.API.Services;
using SalesCRM.Application;
using SalesCRM.Application.Interfaces;
using SalesCRM.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
});

// Register Clean Architecture layer dependencies
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Register authentication, authorization policies, rate limiting, HSTS, CORS, controllers, and Swagger
builder.Services.AddJwtAuthentication();
builder.Services.AddAuthorizationPolicies();
builder.Services.AddAuthRateLimiting(builder.Configuration);
builder.Services.AddHsts(options =>
{
    options.Preload = false;
    options.IncludeSubDomains = true;
    options.MaxAge = TimeSpan.FromDays(365);
});
builder.Services.AddRestrictiveCors(builder.Configuration, builder.Environment);
builder.Services.AddControllers();
builder.Services.AddSwaggerDocumentation();

var app = builder.Build();

// Seed roles and configured initial admin accounts on startup unless bypassed by test host setup.
if (!app.Configuration.GetValue<bool>("SkipStartupSeed"))
{
    using var scope = app.Services.CreateScope();
    var seeder = scope.ServiceProvider.GetRequiredService<IRoleAndAdminSeeder>();
    await seeder.SeedAsync(requireAdminsWhenMissing: app.Environment.IsProduction());

    if (app.Environment.IsDevelopment())
    {
        var devAgentSeeder = scope.ServiceProvider.GetRequiredService<IDevTestAgentSeeder>();
        await devAgentSeeder.SeedAsync(app.Environment.IsDevelopment());
    }
}

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "SalesCRM API v1");
    });
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();

// Serve static frontend files from wwwroot
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();
app.UseCors(CorsExtensions.PolicyName);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program;
