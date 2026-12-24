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
builder.Services.AddScoped<ICustomerNotificationService, CustomerNotificationService>();
builder.Services.AddScoped<ICustomerInboxService, CustomerInboxService>();
builder.Services.AddScoped<IValidator<CustomerService.DTOs.SendInboxMessageRequestDto>, SendInboxMessageValidator>();
builder.Services.AddScoped<IValidator<CustomerService.DTOs.ExpiryOfferRequestDto>, ExpiryOfferRequestValidator>();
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

        // EnsureCreated creates all tables for new databases, but does not update existing MySQL schemas.
        // Add only this new table idempotently; existing customer and points tables remain untouched.
        if (context.Database.IsRelational())
        {
            context.Database.ExecuteSqlRaw("""
                CREATE TABLE IF NOT EXISTS `CustomerNotifications` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `CustomerId` int NOT NULL,
                    `BatchId` int NOT NULL,
                    `ProductId` int NOT NULL,
                    `BatchCode` varchar(80) NOT NULL,
                    `ExpiryDate` datetime(6) NOT NULL,
                    `DiscountPercent` decimal(5,2) NOT NULL,
                    `Title` varchar(200) NOT NULL,
                    `Message` varchar(1000) NOT NULL,
                    `IsRead` tinyint(1) NOT NULL DEFAULT 0,
                    `CreatedAt` datetime(6) NOT NULL,
                    PRIMARY KEY (`Id`),
                    UNIQUE KEY `IX_CustomerNotifications_CustomerId_BatchId` (`CustomerId`, `BatchId`),
                    KEY `IX_CustomerNotifications_CustomerId_CreatedAt` (`CustomerId`, `CreatedAt`)
                );
                """);

            context.Database.ExecuteSqlRaw("""
                CREATE TABLE IF NOT EXISTS `CustomerInboxMessages` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `CustomerId` int NOT NULL,
                    `Type` varchar(30) NOT NULL,
                    `Title` varchar(200) NOT NULL,
                    `Content` varchar(2000) NOT NULL,
                    `PromoCode` varchar(50) NULL,
                    `ReferenceId` varchar(100) NULL,
                    `IsRead` tinyint(1) NOT NULL DEFAULT 0,
                    `ReadAt` datetime(6) NULL,
                    `SenderUserId` varchar(100) NULL,
                    `SenderName` varchar(150) NULL,
                    `SenderRole` varchar(50) NULL,
                    `CreatedAt` datetime(6) NOT NULL,
                    PRIMARY KEY (`Id`),
                    KEY `IX_CustomerInboxMessages_CustomerId_CreatedAt` (`CustomerId`, `CreatedAt`),
                    KEY `IX_CustomerInboxMessages_CustomerId_IsRead` (`CustomerId`, `IsRead`),
                    CONSTRAINT `FK_CustomerInboxMessages_Customers_CustomerId` FOREIGN KEY (`CustomerId`) REFERENCES `Customers` (`Id`) ON DELETE CASCADE
                );
                """);

            foreach (var alterSql in new[]
            {
                "ALTER TABLE `CustomerInboxMessages` ADD COLUMN `SenderUserId` varchar(100) NULL;",
                "ALTER TABLE `CustomerInboxMessages` ADD COLUMN `SenderName` varchar(150) NULL;",
                "ALTER TABLE `CustomerInboxMessages` ADD COLUMN `SenderRole` varchar(50) NULL;"
            })
            {
                try
                {
                    await context.Database.ExecuteSqlRawAsync(alterSql);
                }
                catch
                {
                    // Cột đã tồn tại hoặc không cần bổ sung
                }
            }
        }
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
