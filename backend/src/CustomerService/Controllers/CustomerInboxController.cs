/*
 * Controller cung cấp API hộp thư khách hàng dưới route /api/customers:
 * - Khách hàng (role Customer) xem danh sách, chi tiết, số chưa đọc, đánh dấu đã đọc.
 * - Admin hoặc service nội bộ (X-Internal-Key) gửi thư cho 1 khách, 1 hạng hoặc tất cả.
 */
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
public sealed class CustomerInboxController : ControllerBase
{
    private readonly ICustomerInboxService _inboxService;
    private readonly IValidator<SendInboxMessageRequestDto> _sendValidator;

    public CustomerInboxController(
        ICustomerInboxService inboxService,
        IValidator<SendInboxMessageRequestDto> sendValidator)
    {
        _inboxService = inboxService;
        _sendValidator = sendValidator;
    }

    [Authorize(Roles = RoleConstants.Customer)]
    [HttpGet("me/inbox")]
    public async Task<ActionResult<ApiResponse<PagedInboxResponseDto>>> GetMyInbox(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized(ApiResponse<PagedInboxResponseDto>.Fail("Không xác định được danh tính người dùng."));
        }

        var result = await _inboxService.GetInboxAsync(userId, page, pageSize, cancellationToken);
        if (result is null)
        {
            return NotFound(ApiResponse<PagedInboxResponseDto>.Fail("Không tìm thấy hồ sơ khách hàng."));
        }

        return Ok(ApiResponse<PagedInboxResponseDto>.Ok(result));
    }

    [Authorize(Roles = RoleConstants.Customer)]
    [HttpGet("me/inbox/unread-count")]
    public async Task<ActionResult<ApiResponse<int>>> GetUnreadCount(CancellationToken cancellationToken = default)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized(ApiResponse<int>.Fail("Không xác định được danh tính người dùng."));
        }

        var count = await _inboxService.GetUnreadCountAsync(userId, cancellationToken);
        if (count is null)
        {
            return NotFound(ApiResponse<int>.Fail("Không tìm thấy hồ sơ khách hàng."));
        }

        return Ok(ApiResponse<int>.Ok(count.Value));
    }

    [Authorize(Roles = RoleConstants.Customer)]
    [HttpGet("me/inbox/{id:int}")]
    public async Task<ActionResult<ApiResponse<CustomerInboxMessageDto>>> GetMyInboxMessage(
        int id,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized(ApiResponse<CustomerInboxMessageDto>.Fail("Không xác định được danh tính người dùng."));
        }

        var message = await _inboxService.GetMessageByIdAsync(userId, id, cancellationToken);
        if (message is null)
        {
            return NotFound(ApiResponse<CustomerInboxMessageDto>.Fail("Không tìm thấy thư."));
        }

        return Ok(ApiResponse<CustomerInboxMessageDto>.Ok(message));
    }

    [Authorize(Roles = RoleConstants.Customer)]
    [HttpPost("me/inbox/{id:int}/read")]
    public async Task<ActionResult<ApiResponse<bool>>> MarkAsRead(
        int id,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized(ApiResponse<bool>.Fail("Không xác định được danh tính người dùng."));
        }

        var updated = await _inboxService.MarkAsReadAsync(userId, id, cancellationToken);
        if (!updated)
        {
            return NotFound(ApiResponse<bool>.Fail("Không tìm thấy thư."));
        }

        return Ok(ApiResponse<bool>.Ok(true, "Đã đánh dấu đã đọc."));
    }

    [Authorize(Roles = RoleConstants.Customer)]
    [HttpPost("me/inbox/read-all")]
    public async Task<ActionResult<ApiResponse<int>>> MarkAllAsRead(CancellationToken cancellationToken = default)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized(ApiResponse<int>.Fail("Không xác định được danh tính người dùng."));
        }

        var count = await _inboxService.MarkAllAsReadAsync(userId, cancellationToken);
        if (count is null)
        {
            return NotFound(ApiResponse<int>.Fail("Không tìm thấy hồ sơ khách hàng."));
        }

        return Ok(ApiResponse<int>.Ok(count.Value, $"Đã đánh dấu {count.Value} thư là đã đọc."));
    }

    [InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier)]
    [HttpPost("inbox/send")]
    public async Task<ActionResult<ApiResponse<SendInboxMessageResponseDto>>> SendInboxMessage(
        [FromBody] SendInboxMessageRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var isCashierOnly = User.IsInRole(RoleConstants.Cashier) && !User.IsInRole(RoleConstants.Admin);
        if (isCashierOnly && !string.Equals(request.TargetType, "Customer", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<SendInboxMessageResponseDto>.Fail(
                "Thu ngân chỉ được gửi tin nhắn kèm mã cho từng khách hàng một."));
        }

        var validation = await _sendValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<SendInboxMessageResponseDto>.Fail(
                string.Join("; ", validation.Errors.Select(e => e.ErrorMessage))));
        }

        request.SenderUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        request.SenderName = User.FindFirstValue(ClaimTypes.Name) ?? User.FindFirstValue("unique_name") ?? User.Identity?.Name;
        request.SenderRole = User.IsInRole(RoleConstants.Admin)
            ? RoleConstants.Admin
            : (User.IsInRole(RoleConstants.Cashier) ? RoleConstants.Cashier : "Internal");

        try
        {
            var sentCount = await _inboxService.SendAsync(request, cancellationToken);
            return Ok(ApiResponse<SendInboxMessageResponseDto>.Ok(
                new SendInboxMessageResponseDto { SentCount = sentCount },
                $"Đã gửi thư tới {sentCount} khách hàng."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<SendInboxMessageResponseDto>.Fail(ex.Message));
        }
    }

    [Authorize(Roles = RoleConstants.Admin)]
    [HttpGet("inbox/history")]
    public async Task<ActionResult<ApiResponse<PagedInboxHistoryResponseDto>>> GetSendHistory(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var history = await _inboxService.GetSendHistoryAsync(page, pageSize, cancellationToken);
        return Ok(ApiResponse<PagedInboxHistoryResponseDto>.Ok(history));
    }

    private bool TryGetCurrentUserId(out Guid userId)
    {
        var rawUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(rawUserId, out userId);
    }
}
