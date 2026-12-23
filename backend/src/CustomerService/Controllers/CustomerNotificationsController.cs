using System.Security.Claims;
using CustomerService.DTOs;
using CustomerService.Services;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMart.Shared.Constants;
using MiniMart.Shared.Responses;
using MiniMart.Shared.Security;

namespace CustomerService.Controllers;

[ApiController]
[Route("api/customers")]
public sealed class CustomerNotificationsController : ControllerBase
{
    private readonly ICustomerNotificationService _notificationService;
    private readonly IValidator<ExpiryOfferRequestDto> _expiryOfferValidator;

    public CustomerNotificationsController(
        ICustomerNotificationService notificationService,
        IValidator<ExpiryOfferRequestDto> expiryOfferValidator)
    {
        _notificationService = notificationService;
        _expiryOfferValidator = expiryOfferValidator;
    }

    [Authorize(Roles = RoleConstants.Customer)]
    [HttpGet("me/notifications")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<CustomerNotificationDto>>>> GetMyNotifications(
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized(ApiResponse<IReadOnlyList<CustomerNotificationDto>>.Fail(
                "Không xác định được danh tính người dùng."));
        }

        var notifications = await _notificationService.GetForUserAsync(userId, cancellationToken);
        if (notifications is null)
        {
            return NotFound(ApiResponse<IReadOnlyList<CustomerNotificationDto>>.Fail(
                "Không tìm thấy hồ sơ khách hàng."));
        }

        return Ok(ApiResponse<IReadOnlyList<CustomerNotificationDto>>.Ok(notifications));
    }

    [Authorize(Roles = RoleConstants.Customer)]
    [HttpPost("me/notifications/{id:int}/read")]
    public async Task<ActionResult<ApiResponse<bool>>> MarkMyNotificationAsRead(
        int id,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized(ApiResponse<bool>.Fail("Không xác định được danh tính người dùng."));
        }

        var markedAsRead = await _notificationService.MarkAsReadAsync(userId, id, cancellationToken);
        if (!markedAsRead)
        {
            return NotFound(ApiResponse<bool>.Fail("Không tìm thấy thông báo."));
        }

        return Ok(ApiResponse<bool>.Ok(true));
    }

    [InternalOrRoles(RoleConstants.Admin)]
    [HttpPost("notifications/expiry-offers")]
    public async Task<ActionResult<ApiResponse<ExpiryOfferResultDto>>> CreateExpiryOffer(
        [FromBody] ExpiryOfferRequestDto request,
        CancellationToken cancellationToken)
    {
        var validation = await _expiryOfferValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<ExpiryOfferResultDto>.Fail(
                "Dữ liệu ưu đãi sắp hết hạn không hợp lệ.",
                validation.Errors.Select(error => error.ErrorMessage).ToList()));
        }

        var result = await _notificationService.CreateExpiryOfferAsync(request, cancellationToken);
        return Ok(ApiResponse<ExpiryOfferResultDto>.Ok(result));
    }

    private bool TryGetCurrentUserId(out Guid userId)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(userIdValue, out userId);
    }
}
