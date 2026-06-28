using CommuteAlert;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddMemoryCache();

// Register SQLite Database context
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=commutealert.db";
builder.Services.AddDbContext<AlertDbContext>(options =>
    options.UseSqlite(connectionString));

// Register Web Push notification service
builder.Services.AddSingleton<IWebPushService, WebPushService>();

// Register MTCFetcher network service with custom handler (SSL bypass)
builder.Services.AddHttpClient<IMTCFetcher, MTCFetcher>()
    .ConfigurePrimaryHttpMessageHandler(() => MTCFetcher.GetHttpClientHandler());

// Register Central Alert Engine background worker
builder.Services.AddHostedService<CommuteAlertEngine>();

// Configure CORS for SaaS mobile client wrappers (like Capacitor or Cordova apps)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// Enable static web folder serving (enables hosting the PWA natively from the .NET server)
app.UseDefaultFiles();
app.UseStaticFiles();

// Apply CORS policy
app.UseCors("AllowAll");

app.UseAuthorization();

app.MapControllers();

app.Run();
