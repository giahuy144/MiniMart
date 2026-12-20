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
[Route("api/[controller]")]
public class CustomersController : ControllerBase
{
    private readonly ICustomerManagementService _customerService;
    private readonly IValidator<CreateCustomerDto> _createValidator;
    private readonly IValidator<UpdateCustomerDto> _updateValidator;
    private readonly IValidator<UpdateCustomerStatusDto> _statusValidator;
    private readonly IValidator<AddPointsRequestDto> _addPointsValidator;
    private readonly IValidator<RedeemPointsRequestDto> _redeemPointsValidator;
    private readonly IValidator<RollbackPointsRequestDto> _rollbackValidator;

    public CustomersController(
        ICustomerManagementService customerService,
        IValidator<CreateCustomerDto> createValidator,
        IValidator<UpdateCustomerDto> updateValidator,
        IValidator<UpdateCustomerStatusDto> statusValidator,
        IValidator<AddPointsRequestDto> addPointsValidator,
        IValidator<RedeemPointsRequestDto> redeemPointsValidator,
        IValidator<RollbackPointsRequestDto> rollbackValidator)
    {
        _customerService = customerService;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _statusValidator = statusValidator;
        _addPointsValidator = addPointsValidator;
        _redeemPointsValidator = redeemPointsValidator;
        _rollbackValidator = rollbackValidator;
    }

    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Cashier}")]
    [HttpGet]
    public async Task<ActionResult<PagedResponse<CustomerDto>>> GetCustomers(
        [FromQuery] string? search,
        [FromQuery] string? tier,
        [FromQuery] bool? isActive,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var includeInactive = User.IsInRole(RoleConstants.Admin);
        var result = await _customerService.GetCustomersAsync(search, tier, isActive, page, pageSize, includeInactive, ct);
        return Ok(result);
    }

    [Authorize(Roles = RoleConstants.Customer)]
    [HttpGet("me")]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> GetMe(CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized(ApiResponse<CustomerDto>.Fail("Không xác định được danh tính người dùng."));
        }

        var fullName = User.FindFirstValue(ClaimTypes.Name);
        var email = User.FindFirstValue(ClaimTypes.Email);
        var result = await _customerService.GetOrCreateMeAsync(userId, fullName, email, ct);
        return ToActionResult(result);
    }

    [Authorize(Roles = RoleConstants.Customer)]
    [HttpPut("me")]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> UpdateMe([FromBody] UpdateCustomerDto dto, CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized(ApiResponse<CustomerDto>.Fail("Không xác định được danh tính người dùng."));
        }

        var validation = await _updateValidator.ValidateAsync(dto, ct);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<CustomerDto>.Fail(
                "Dữ liệu cập nhật hồ sơ không hợp lệ.",
                validation.Errors.Select(e => e.ErrorMessage).ToList()));
        }

        var result = await _customerService.UpdateMeAsync(userId, dto, ct);
        return ToActionResult(result);
    }

    [Authorize(Roles = RoleConstants.Customer)]
    [HttpGet("me/points/history")]
    public async Task<ActionResult<PagedResponse<PointHistoryDto>>> GetMyPointsHistory(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Không xác định được danh tính người dùng."));
        }

        var result = await _customerService.GetMyPointsHistoryAsync(userId, page, pageSize, ct);
        if (result.StatusCode != 200)
        {
            return StatusCode(result.StatusCode, result.Body);
        }

        return Ok(result.Body.Data);
    }

    [Authorize(Roles = RoleConstants.Customer)]
    [HttpGet("me/orders")]
    public async Task<ActionResult<PagedResponse<CustomerOrderDto>>> GetMyOrders(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Không xác định được danh tính người dùng."));
        }

        var result = await _customerService.GetMyOrdersAsync(userId, page, pageSize, ct);
        if (result.StatusCode != 200)
        {
            return StatusCode(result.StatusCode, result.Body);
        }

        return Ok(result.Body.Data);
    }

    // Cho phép dịch vụ nội bộ (Order/Promotion) hoặc Admin/Thu ngân tra cứu theo Id
    [InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier)]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> GetCustomerById(int id, CancellationToken ct)
    {
        var result = await _customerService.GetCustomerByIdAsync(id, IsAdminOrInternal(), ct);
        return ToActionResult(result);
    }

    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Cashier}")]
    [HttpGet("by-phone/{phone}")]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> GetByPhone(string phone, CancellationToken ct)
    {
        var includeInactive = User.IsInRole(RoleConstants.Admin);
        var result = await _customerService.GetByPhoneAsync(phone, includeInactive, ct);
        return ToActionResult(result);
    }

    [InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier)]
    [HttpGet("by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> GetByUserId(Guid userId, CancellationToken ct)
    {
        var result = await _customerService.GetByUserIdAsync(userId, IsAdminOrInternal(), ct);
        return ToActionResult(result);
    }

    // Cho phép AuthService gọi nội bộ bằng X-Internal-Key khi đăng ký Customer mới
    [InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier)]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> CreateCustomer([FromBody] CreateCustomerDto dto, CancellationToken ct)
    {
        var validation = await _createValidator.ValidateAsync(dto, ct);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<CustomerDto>.Fail(
                "Dữ liệu khách hàng không hợp lệ.",
                validation.Errors.Select(e => e.ErrorMessage).ToList()));
        }

        var result = await _customerService.CreateCustomerAsync(dto, ct);
        if (result.StatusCode == 201 && result.Body.Data != null)
        {
            return CreatedAtAction(nameof(GetCustomerById), new { id = result.Body.Data.Id }, result.Body);
        }

        return ToActionResult(result);
    }

    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Cashier}")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> UpdateCustomer(int id, [FromBody] UpdateCustomerDto dto, CancellationToken ct)
    {
        var validation = await _updateValidator.ValidateAsync(dto, ct);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<CustomerDto>.Fail(
                "Dữ liệu cập nhật khách hàng không hợp lệ.",
                validation.Errors.Select(e => e.ErrorMessage).ToList()));
        }

        var result = await _customerService.UpdateCustomerAsync(id, dto, ct);
        return ToActionResult(result);
    }

    [Authorize(Roles = RoleConstants.Admin)]
    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> UpdateStatus(
        int id,
        [FromBody] UpdateCustomerStatusDto dto,
        CancellationToken ct)
    {
        var validation = await _statusValidator.ValidateAsync(dto, ct);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<CustomerDto>.Fail(
                "Dữ liệu trạng thái không hợp lệ.",
                validation.Errors.Select(e => e.ErrorMessage).ToList()));
        }

        var result = await _customerService.UpdateStatusAsync(id, dto.IsActive!.Value, ct);
        return ToActionResult(result);
    }

    /// <summary>
    /// Cộng điểm tích lũy cho khách hàng khi đơn hàng đã thanh toán thành công.
    /// Quy ước: OrderTotal phải là số tiền khách thực trả (sau khuyến mãi và sau đổi điểm).
    /// </summary>
    [EndpointDescription("Cộng điểm khi đơn đã Confirmed & Paid. OrderTotal là số tiền thực trả (sau khuyến mãi và sau đổi điểm). CustomPoints chỉ dành cho Admin hoặc InternalKey.")]
    [InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier)]
    [HttpPost("{id:int}/points/add")]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> AddPoints(int id, [FromBody] AddPointsRequestDto request, CancellationToken ct)
    {
        var validation = await _addPointsValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<CustomerDto>.Fail(
                "Dữ liệu cộng điểm không hợp lệ.",
                validation.Errors.Select(e => e.ErrorMessage).ToList()));
        }

        var result = await _customerService.AddPointsAsync(id, request, allowCustomPoints: IsAdminOrInternal(), ct);
        return ToActionResult(result);
    }

    // Endpoint nội bộ: đổi điểm giảm giá đơn hàng
    [InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier)]
    [HttpPost("{id:int}/points/redeem")]
    public async Task<ActionResult<ApiResponse<RedeemPointsResponseDto>>> RedeemPoints(
        int id,
        [FromBody] RedeemPointsRequestDto request,
        CancellationToken ct)
    {
        var validation = await _redeemPointsValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<RedeemPointsResponseDto>.Fail(
                "Dữ liệu đổi điểm không hợp lệ.",
                validation.Errors.Select(e => e.ErrorMessage).ToList()));
        }

        var result = await _customerService.RedeemPointsAsync(id, request, ct);
        return ToActionResult(result);
    }

    // Endpoint nội bộ: hoàn điểm khi hủy đơn hàng
    [InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier)]
    [HttpPost("{id:int}/points/rollback")]
    public async Task<ActionResult<ApiResponse<bool>>> RollbackPoints(int id, [FromBody] RollbackPointsRequestDto request, CancellationToken ct)
    {
        var validation = await _rollbackValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<bool>.Fail(
                "Dữ liệu hoàn điểm không hợp lệ.",
                validation.Errors.Select(e => e.ErrorMessage).ToList()));
        }

        var result = await _customerService.RollbackPointsAsync(id, request, ct);
        return ToActionResult(result);
    }

    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Cashier}")]
    [HttpGet("{id:int}/points/history")]
    public async Task<ActionResult<PagedResponse<PointHistoryDto>>> GetPointsHistory(
        int id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _customerService.GetPointsHistoryAsync(id, page, pageSize, ct);
        if (result.StatusCode != 200)
        {
            return StatusCode(result.StatusCode, result.Body);
        }

        return Ok(result.Body.Data);
    }

    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Cashier}")]
    [HttpGet("{id:int}/orders")]
    public async Task<ActionResult<PagedResponse<CustomerOrderDto>>> GetCustomerOrders(
        int id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var includeInactive = User.IsInRole(RoleConstants.Admin);
        var result = await _customerService.GetCustomerOrdersAsync(id, includeInactive, page, pageSize, ct);
        if (result.StatusCode != 200)
        {
            return StatusCode(result.StatusCode, result.Body);
        }

        return Ok(result.Body.Data);
    }

    [InternalOrRoles(RoleConstants.Admin)]
    [HttpGet("stats/tiers")]
    public async Task<ActionResult<ApiResponse<CustomerTierStatsDto>>> GetTierStats(CancellationToken ct)
    {
        var result = await _customerService.GetTierStatsAsync(ct);
        return ToActionResult(result);
    }

    [InternalOrRoles(RoleConstants.Admin)]
    [HttpPost("lookup")]
    public async Task<ActionResult<ApiResponse<List<CustomerLookupItemDto>>>> LookupCustomers(
        [FromBody] CustomerLookupRequestDto request,
        CancellationToken ct)
    {
        var result = await _customerService.LookupCustomersAsync(request.CustomerIds ?? new List<int>(), ct);
        return ToActionResult(result);
    }

    private bool TryGetCurrentUserId(out Guid userId)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(userIdValue, out userId);
    }

    // Người dùng vượt qua InternalOrRolesAttribute mà chưa đăng nhập JWT nghĩa là đã xác thực bằng X-Internal-Key
    private bool IsAdminOrInternal() =>
        User.IsInRole(RoleConstants.Admin) || User.Identity?.IsAuthenticated != true;

    private ActionResult<ApiResponse<T>> ToActionResult<T>(ServiceResult<T> result) => result.StatusCode switch
    {
        200 => Ok(result.Body),
        400 => BadRequest(result.Body),
        403 => StatusCode(403, result.Body),
        404 => NotFound(result.Body),
        409 => Conflict(result.Body),
        _ => StatusCode(result.StatusCode, result.Body)
    };
}
