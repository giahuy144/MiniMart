using System.Net;
using System.Text.Json;
using MiniMart.Shared.Responses;

namespace ApiGateway.Middlewares;

/// <summary>
/// Global exception and Ocelot status-code formatting middleware.
/// Ensures 401, 403, 502/503/504, and unhandled 500 errors return a standardized ApiResponse without exposing stack traces.
/// </summary>
public class GatewayErrorHandlingMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly RequestDelegate _next;
    private readonly ILogger<GatewayErrorHandlingMiddleware> _logger;

    public GatewayErrorHandlingMiddleware(RequestDelegate next, ILogger<GatewayErrorHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);

            if (!context.Response.HasStarted && IsGatewayErrorStatus(context.Response.StatusCode))
            {
                await WriteErrorResponseAsync(context, context.Response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception in API Gateway for {Method} {Path}", context.Request.Method, context.Request.Path);

            if (!context.Response.HasStarted)
            {
                await WriteErrorResponseAsync(context, (int)HttpStatusCode.InternalServerError);
            }
        }
    }

    private static bool IsGatewayErrorStatus(int statusCode) => statusCode is
        (int)HttpStatusCode.Unauthorized or
        (int)HttpStatusCode.Forbidden or
        (int)HttpStatusCode.NotFound or
        (int)HttpStatusCode.BadGateway or
        (int)HttpStatusCode.ServiceUnavailable or
        (int)HttpStatusCode.GatewayTimeout;

    private static Task WriteErrorResponseAsync(HttpContext context, int statusCode)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";

        var (message, errorCode) = statusCode switch
        {
            (int)HttpStatusCode.Unauthorized => ("Bạn chưa đăng nhập hoặc token không hợp lệ.", "UNAUTHORIZED"),
            (int)HttpStatusCode.Forbidden => ("Bạn không có quyền truy cập tài nguyên này.", "FORBIDDEN"),
            (int)HttpStatusCode.NotFound => ("Không tìm thấy đường dẫn API yêu cầu.", "NOT_FOUND"),
            (int)HttpStatusCode.BadGateway => ("Dịch vụ đích hiện không khả dụng. Vui lòng thử lại sau.", "BAD_GATEWAY"),
            (int)HttpStatusCode.ServiceUnavailable => ("Dịch vụ đang bảo trì hoặc quá tải.", "SERVICE_UNAVAILABLE"),
            (int)HttpStatusCode.GatewayTimeout => ("Hết thời gian chờ phản hồi từ dịch vụ đích.", "GATEWAY_TIMEOUT"),
            _ => ("Đã xảy ra lỗi hệ thống tại API Gateway.", "INTERNAL_SERVER_ERROR")
        };

        var payload = ApiResponse<object>.Fail(message, errorCode);
        return context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOptions));
    }
}
