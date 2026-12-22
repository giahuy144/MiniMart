using System.Data;
using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Extensions;
using MiniMart.Shared.Middlewares;
using MiniMart.Shared.Security;
using ProductService.Data;
using ProductService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddCustomSwagger("MiniMart Product Service");

var databaseProvider = builder.Configuration["Database:Provider"] ?? "MySql";
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});
builder.Services.AddDbContext<ProductDbContext>(options =>
{
    if (databaseProvider.Equals("InMemory", StringComparison.OrdinalIgnoreCase))
    {
        options.UseInMemoryDatabase("MiniMart_ProductDb");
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
builder.Services.AddScoped<IProductService, ProductBusinessService>();
builder.Services.AddSingleton<ScanSessionService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<ISupplierService, SupplierService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ProductDbContext>();
    try
    {
        context.Database.EnsureCreated();

        // EnsureCreated() không thêm cột mới vào database MySQL đã tồn tại trước đó.
        // Bổ sung cột ExpiryDate (nếu còn thiếu) để nâng cấp schema cũ mà không mất dữ liệu.
        if (context.Database.IsRelational())
        {
            var connection = context.Database.GetDbConnection();
            var shouldClose = connection.State != ConnectionState.Open;
            if (shouldClose) connection.Open();
            try
            {
                using var check = connection.CreateCommand();
                check.CommandText =
                    "SELECT COUNT(*) FROM information_schema.COLUMNS " +
                    "WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'Products' AND COLUMN_NAME = 'ExpiryDate'";
                var columnExists = Convert.ToInt64(check.ExecuteScalar()) > 0;
                if (!columnExists)
                {
                    using var alter = connection.CreateCommand();
                    alter.CommandText = "ALTER TABLE `Products` ADD COLUMN `ExpiryDate` datetime(6) NULL";
                    alter.ExecuteNonQuery();
                    app.Logger.LogInformation("Added missing column Products.ExpiryDate.");
                }

                // Đồng bộ hạn sử dụng cho 5 sản phẩm seed (chỉ điền khi đang NULL) giống ProductDbContext/minimart_dev.sql.
                using var backfill = connection.CreateCommand();
                backfill.CommandText = """
                    UPDATE `Products` SET `ExpiryDate` = '2027-06-30 00:00:00' WHERE `Id` = 1 AND `Barcode` = '8934673123456' AND `ExpiryDate` IS NULL;
                    UPDATE `Products` SET `ExpiryDate` = '2027-03-31 00:00:00' WHERE `Id` = 2 AND `Barcode` = '8934567890123' AND `ExpiryDate` IS NULL;
                    UPDATE `Products` SET `ExpiryDate` = '2027-01-31 00:00:00' WHERE `Id` = 3 AND `Barcode` = '8935001700012' AND `ExpiryDate` IS NULL;
                    UPDATE `Products` SET `ExpiryDate` = '2027-08-31 00:00:00' WHERE `Id` = 4 AND `Barcode` = '8934822010101' AND `ExpiryDate` IS NULL;
                    UPDATE `Products` SET `ExpiryDate` = '2025-12-31 00:00:00' WHERE `Id` = 5 AND `Barcode` = '8935049500010' AND `ExpiryDate` IS NULL;
                    """;
                backfill.ExecuteNonQuery();
            }
            finally
            {
                if (shouldClose) connection.Close();
            }
        }
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Could not initialize ProductService database using {DatabaseProvider}.", databaseProvider);
        throw;
    }
}

app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "ProductService v1"));
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
