using Microsoft.AspNetCore.Http;
using MiniMart.Shared.Responses;

namespace AuthService.Services;

public class ServiceResult<T>
{
    public int StatusCode { get; init; }
    public ApiResponse<T> Response { get; init; } = null!;

    public static ServiceResult<T> Ok(T data, string message = "Thành công", int statusCode = StatusCodes.Status200OK) =>
        new()
        {
            StatusCode = statusCode,
            Response = ApiResponse<T>.Ok(data, message)
        };

    public static ServiceResult<T> Fail(int statusCode, string message, List<string>? errors = null) =>
        new()
        {
            StatusCode = statusCode,
            Response = ApiResponse<T>.Fail(message, errors)
        };

    public static ServiceResult<T> Fail(int statusCode, string message, string error) =>
        new()
        {
            StatusCode = statusCode,
            Response = ApiResponse<T>.Fail(message, error)
        };
}
