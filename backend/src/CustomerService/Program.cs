using CustomerService.Data;
using CustomerService.Options;
using CustomerService.Repositories;
using CustomerService.Services;
using CustomerService.Validators;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Extensions;
using MiniMart.Shared.Middlewares;
using MiniMart.Shared.Security;
using Polly;
using Polly.Extensions.Http;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddCustomSwagger("MiniMart Customer Service");

var databaseProvider = builder.Configuration["Database:Provider"] ?? "MySql";
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<CustomerDbContext>(options =>
{
    if (databaseProvider.Equals("InMemory", StringComparison.OrdinalIgnoreCase))
    {
        options.UseInMemoryDatabase("MiniMart_CustomerDb");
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

builder.Services.Configure<LoyaltySettings>(builder.Configuration.GetSection(LoyaltySettings.SectionName));
builder.Services.AddHttpClient(OrderHistoryClient.ClientName, client =>
{
    var orderServiceUrl = builder.Configuration["Services:OrderServiceUrl"] ?? "http://localhost:5005";
    client.BaseAddress = new Uri(orderServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(5);

    var internalKey = builder.Configuration["InternalApi:Key"];
    if (!string.IsNullOrWhiteSpace(internalKey))
    {
        client.DefaultRequestHeaders.Add(InternalOrRolesAttribute.HeaderName, internalKey);
    }
})
.AddPolicyHandler(HttpPolicyExtensions
    .HandleTransientHttpError()
    .WaitAndRetryAsync(2, retryAttempt => TimeSpan.FromMilliseconds(200 * retryAttempt)));

builder.Services.AddScoped<IOrderHistoryClient, OrderHistoryClient>();
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<ICustomerManagementService, CustomerManagementService>();
builder.Services.AddScoped<IValidator<CustomerService.DTOs.CreateCustomerDto>, CreateCustomerDtoValidator>();
builder.Services.AddScoped<IValidator<CustomerService.DTOs.UpdateCustomerDto>, UpdateCustomerDtoValidator>();
builder.Services.AddScoped<IValidator<CustomerService.DTOs.UpdateCustomerStatusDto>, UpdateCustomerStatusDtoValidator>();
builder.Services.AddScoped<IValidator<CustomerService.DTOs.AddPointsRequestDto>, AddPointsRequestDtoValidator>();
builder.Services.AddScoped<IValidator<CustomerService.DTOs.RedeemPointsRequestDto>, RedeemPointsRequestDtoValidator>();
builder.Services.AddScoped<IValidator<CustomerService.DTOs.RollbackPointsRequestDto>, RollbackPointsRequestDtoValidator>();

builder.Services.AddCustomJwtAuthentication(builder.Configuration);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<CustomerDbContext>();
    try
    {
        context.Database.EnsureCreated();
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Could not initialize CustomerService database using {DatabaseProvider}.", databaseProvider);
        throw;
    }
}

app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "CustomerService v1"));
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
