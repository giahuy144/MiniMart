using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Extensions;
using MiniMart.Shared.Middlewares;
using MiniMart.Shared.Security;
using Polly;
using Polly.Extensions.Http;
using ReportService.Data;
using ReportService.DTOs;
using ReportService.Repositories;
using ReportService.Services;
using ReportService.Validators;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddMemoryCache();

var databaseProvider = builder.Configuration["Database:Provider"] ?? "MySql";
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<ReportDbContext>(options =>
{
    if (databaseProvider.Equals("InMemory", StringComparison.OrdinalIgnoreCase))
    {
        options.UseInMemoryDatabase("MiniMart_ReportDb");
    }
    else if (databaseProvider.Equals("MySql", StringComparison.OrdinalIgnoreCase))
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required for MySQL.");
        options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString));
    }
    else
    {
        throw new InvalidOperationException($"Unsupported Database:Provider '{databaseProvider}'. Use MySql or InMemory.");
    }
});

// Đăng ký 5 named HttpClient gọi các service nguồn (timeout 5s, retry 2 lần, gắn X-Internal-Key)
AddInternalServiceClient(builder.Services, builder.Configuration, ReportAnalyticsService.OrderClientName, "Services:OrderServiceUrl", "http://localhost:5005");
AddInternalServiceClient(builder.Services, builder.Configuration, ReportAnalyticsService.InventoryClientName, "Services:InventoryServiceUrl", "http://localhost:5003");
AddInternalServiceClient(builder.Services, builder.Configuration, ReportAnalyticsService.ProductClientName, "Services:ProductServiceUrl", "http://localhost:5002");
AddInternalServiceClient(builder.Services, builder.Configuration, ReportAnalyticsService.PromotionClientName, "Services:PromotionServiceUrl", "http://localhost:5004");
AddInternalServiceClient(builder.Services, builder.Configuration, ReportAnalyticsService.CustomerClientName, "Services:CustomerServiceUrl", "http://localhost:5006");

builder.Services.AddScoped<IReportHistoryRepository, ReportHistoryRepository>();
builder.Services.AddScoped<IReportHistoryService, ReportHistoryService>();
builder.Services.AddScoped<IReportAnalyticsService, ReportAnalyticsService>();
builder.Services.AddScoped<IReportExcelExportService, ReportExcelExportService>();
builder.Services.AddScoped<IValidator<ReportQueryDto>, ReportQueryDtoValidator>();
builder.Services.AddCustomSwagger("MiniMart Report & Analytics Service");
builder.Services.AddCustomJwtAuthentication(builder.Configuration);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ReportDbContext>();
    try
    {
        context.Database.EnsureCreated();
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Could not initialize ReportService database using {DatabaseProvider}.", databaseProvider);
        throw;
    }
}

app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "ReportService v1"));
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

static void AddInternalServiceClient(
    IServiceCollection services,
    IConfiguration configuration,
    string clientName,
    string configKey,
    string defaultUrl)
{
    services.AddHttpClient(clientName, client =>
    {
        var baseUrl = configuration[configKey] ?? defaultUrl;
        client.BaseAddress = new Uri(baseUrl);
        client.Timeout = TimeSpan.FromSeconds(5);

        var internalKey = configuration["InternalApi:Key"];
        if (!string.IsNullOrWhiteSpace(internalKey))
        {
            client.DefaultRequestHeaders.Add(InternalOrRolesAttribute.HeaderName, internalKey);
        }
    })
    .AddPolicyHandler(HttpPolicyExtensions
        .HandleTransientHttpError()
        .WaitAndRetryAsync(2, retryAttempt => TimeSpan.FromMilliseconds(200 * retryAttempt)));
}
