using SalesCRM.API.Extensions;
using SalesCRM.Application;
using SalesCRM.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Register Clean Architecture layer dependencies
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Register API controllers and Swagger documentation
builder.Services.AddControllers();
builder.Services.AddSwaggerDocumentation();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "SalesCRM API v1");
    });
}

app.UseHttpsRedirection();

// Serve static frontend files from wwwroot
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapControllers();

app.Run();

public partial class Program;
