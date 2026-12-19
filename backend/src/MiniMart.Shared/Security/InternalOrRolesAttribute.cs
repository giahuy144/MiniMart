using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MiniMart.Shared.Responses;

namespace MiniMart.Shared.Security;

/// <summary>
/// Cho phép truy cập nếu request có header X-Internal-Key hợp lệ (service-to-service)
/// HOẶC người dùng đã đăng nhập với một trong các vai trò được chỉ định.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class InternalOrRolesAttribute : Attribute, IAsyncAuthorizationFilter
{
    public const string HeaderName = "X-Internal-Key";
    private readonly string[] _roles;

    public InternalOrRolesAttribute(params string[] roles)
    {
        _roles = roles;
    }

    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var httpContext = context.HttpContext;
        var config = httpContext.RequestServices.GetRequiredService<IConfiguration>();
        var configuredKey = config["InternalApi:Key"];

        // 1. Kiểm tra X-Internal-Key cho giao tiếp nội bộ giữa các service (fail-closed khi Key rỗng)
        if (!string.IsNullOrWhiteSpace(configuredKey) &&
            httpContext.Request.Headers.TryGetValue(HeaderName, out var providedKey) &&
            !string.IsNullOrWhiteSpace(providedKey))
        {
            var providedBytes = Encoding.UTF8.GetBytes(providedKey.ToString());
            var configuredBytes = Encoding.UTF8.GetBytes(configuredKey);

            if (providedBytes.Length == configuredBytes.Length &&
                CryptographicOperations.FixedTimeEquals(providedBytes, configuredBytes))
            {
                return Task.CompletedTask;
            }
        }

        // 2. Nếu không có Internal Key hợp lệ, kiểm tra xác thực JWT và vai trò
        var user = httpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new UnauthorizedObjectResult(
                ApiResponse<object>.Fail("Bạn cần đăng nhập hoặc cung cấp khóa nội bộ hợp lệ."));
            return Task.CompletedTask;
        }

        if (_roles.Length > 0 && !_roles.Any(user.IsInRole))
        {
            context.Result = new ObjectResult(
                ApiResponse<object>.Fail("Bạn không có quyền thực hiện thao tác này."))
            {
                StatusCode = 403
            };
        }

        return Task.CompletedTask;
    }
}
