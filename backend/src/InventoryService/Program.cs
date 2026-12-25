using InventoryService.Data;
using InventoryService.Services;
using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;
using MiniMart.Shared.Extensions;
using MiniMart.Shared.Middlewares;
using MiniMart.Shared.Security;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddCustomSwagger("MiniMart Inventory Service");

var databaseProvider = builder.Configuration["Database:Provider"] ?? "MySql";
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<InventoryDbContext>(options =>
{
    if (databaseProvider.Equals("InMemory", StringComparison.OrdinalIgnoreCase))
    {
        options.UseInMemoryDatabase("MiniMart_InventoryDb");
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

builder.Services.AddCustomJwtAuthentication(builder.Configuration);
builder.Services.AddHttpClient("CustomerService", client =>
{
    client.BaseAddress = new Uri(
        builder.Configuration["Services:CustomerServiceUrl"] ?? "http://localhost:5006");
    client.Timeout = TimeSpan.FromSeconds(5);

    var internalKey = builder.Configuration["InternalApi:Key"];
    if (!string.IsNullOrWhiteSpace(internalKey))
        client.DefaultRequestHeaders.Add(InternalOrRolesAttribute.HeaderName, internalKey);
});
builder.Services.AddScoped<IInventoryService, InventoryService.Services.InventoryService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
    try
    {
        if (databaseProvider.Equals("InMemory", StringComparison.OrdinalIgnoreCase))
            context.Database.EnsureCreated();
        else
        {
            // Một số MySQL/WAMP mặc định default_storage_engine=MyISAM, khiến bảng do migration
            // tạo ra không nhận được khóa ngoại (InnoDB mới hỗ trợ FK). Giữ connection mở và đặt
            // session dùng InnoDB trước khi Migrate để mọi bảng mới đều là InnoDB.
            context.Database.OpenConnection();
            try
            {
                context.Database.ExecuteSqlRaw("SET SESSION default_storage_engine = InnoDB;");
                context.Database.Migrate();
            }
            finally
            {
                context.Database.CloseConnection();
            }
            try
            {
                await context.Database.ExecuteSqlRawAsync(
                    "ALTER TABLE StockTransactions ADD COLUMN AppliedDiscountPercent INT NOT NULL DEFAULT 0;");
            }
            catch
            {
                // Cột đã tồn tại hoặc không cần bổ sung
            }
            try
            {
                await context.Database.ExecuteSqlRawAsync(
                    "ALTER TABLE StockTransactions ADD COLUMN BatchId INT NULL;");
            }
            catch
            {
                // Cột đã tồn tại hoặc không cần bổ sung
            }
            foreach (var alterSql in new[]
            {
                "ALTER TABLE StockTransactions ADD COLUMN Type INT NOT NULL DEFAULT 0;",
                "ALTER TABLE StockTransactions ADD COLUMN ReferenceCode VARCHAR(100) NOT NULL DEFAULT '';",
                "ALTER TABLE StockTransactions ADD COLUMN UnitCost DECIMAL(18,2) NOT NULL DEFAULT 0;",
                "ALTER TABLE StockTransactions ADD COLUMN CreatedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6);"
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
            try
            {
                await context.Database.ExecuteSqlRawAsync(
                    """
                    INSERT INTO `Stocks` (`ProductId`, `ProductName`, `Barcode`, `Quantity`, `MinStockLevel`, `LastUpdated`)
                    SELECT p.`Id`, p.`Name`, p.`Barcode`, 50, 10, UTC_TIMESTAMP()
                    FROM `minimart_dev_product`.`products` p
                    WHERE NOT EXISTS (
                        SELECT 1 FROM `Stocks` s WHERE s.`ProductId` = p.`Id`
                    );
                    """);
            }
            catch (Exception syncEx)
            {
                app.Logger.LogWarning(syncEx, "Không thể đồng bộ bảng Stocks từ minimart_dev_product.products.");
            }
        }

        await scope.ServiceProvider.GetRequiredService<IInventoryService>()
            .InitializeLegacyBalancesAsync(CancellationToken.None);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Could not initialize InventoryService database using {DatabaseProvider}.", databaseProvider);
        throw;
    }
}

app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "InventoryService v1"));
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
