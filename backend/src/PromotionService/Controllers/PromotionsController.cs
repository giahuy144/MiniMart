using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Constants;
using MiniMart.Shared.Extensions;
using MiniMart.Shared.Responses;
using MiniMart.Shared.Security;
using PromotionService.Data;
using PromotionService.DTOs;
using PromotionService.Models;

namespace PromotionService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PromotionsController : ControllerBase
{
    private readonly PromotionDbContext _context;

    public PromotionsController(PromotionDbContext context)
    {
        _context = context;
    }

    [Authorize(Roles = RoleConstants.Admin)]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<PromotionDto>>> CreatePromotion([FromBody] SavePromotionRequestDto request)
    {
        var error = ValidatePromotion(request);
        if (error != null) return BadRequest(ApiResponse<PromotionDto>.Fail(error));
        var code = request.Code.Trim().ToUpperInvariant();
        if (await _context.Promotions.AnyAsync(p => p.Code.ToUpper() == code)) return Conflict(ApiResponse<PromotionDto>.Fail("Mã khuyến mãi đã tồn tại."));
        var promotion = new Promotion(); Apply(promotion, request, code);
        _context.Promotions.Add(promotion); await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetPromotionByCode), new { code }, ApiResponse<PromotionDto>.Ok(ToDto(promotion)));
    }

    [Authorize(Roles = RoleConstants.Admin)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<ApiResponse<PromotionDto>>> UpdatePromotion(int id, [FromBody] SavePromotionRequestDto request)
    {
        var error = ValidatePromotion(request);
        if (error != null) return BadRequest(ApiResponse<PromotionDto>.Fail(error));
        var promotion = await _context.Promotions.FirstOrDefaultAsync(p => p.Id == id);
        if (promotion == null) return NotFound(ApiResponse<PromotionDto>.Fail("Không tìm thấy khuyến mãi."));
        var code = request.Code.Trim().ToUpperInvariant();
        if (await _context.Promotions.AnyAsync(p => p.Id != id && p.Code.ToUpper() == code)) return Conflict(ApiResponse<PromotionDto>.Fail("Mã khuyến mãi đã tồn tại."));
        Apply(promotion, request, code); await _context.SaveChangesAsync();
        return Ok(ApiResponse<PromotionDto>.Ok(ToDto(promotion)));
    }

    [Authorize(Roles = RoleConstants.Admin)]
    [HttpDelete("{id:int}")]
    public async Task<ActionResult<ApiResponse<bool>>> DeletePromotion(int id)
    {
        var promotion = await _context.Promotions.Include(p => p.Usages).FirstOrDefaultAsync(p => p.Id == id);
        if (promotion == null) return NotFound(ApiResponse<bool>.Fail("Không tìm thấy khuyến mãi."));
        if (promotion.Usages.Count > 0 || promotion.UsedCount > 0) promotion.IsActive = false;
        else _context.Promotions.Remove(promotion);
        await _context.SaveChangesAsync();
        return Ok(ApiResponse<bool>.Ok(true, "Đã ngừng áp dụng khuyến mãi."));
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<PromotionDto>>>> GetPromotions([FromQuery] bool? activeOnly, [FromQuery] bool? cashierSendableOnly)
    {
        var query = _context.Promotions.AsQueryable();
        if (activeOnly == true)
        {
            var now = DateTime.UtcNow;
            query = query.Where(p => p.IsActive && p.StartDate <= now && p.EndDate >= now && p.UsedCount < p.UsageLimit);
        }

        if (cashierSendableOnly == true)
        {
            query = query.Where(p => p.AllowCashierSend);
        }

        var list = await query
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new PromotionDto
            {
                Id = p.Id,
                Code = p.Code,
                Name = p.Name,
                Description = p.Description,
                DiscountType = p.DiscountType,
                DiscountValue = p.DiscountValue,
                MaxDiscountAmount = p.MaxDiscountAmount,
                MinOrderAmount = p.MinOrderAmount,
                StartDate = p.StartDate,
                EndDate = p.EndDate,
                UsageLimit = p.UsageLimit,
                UsedCount = p.UsedCount,
                IsActive = p.IsActive,
                AllowCashierSend = p.AllowCashierSend
            })
            .ToListAsync();

        return Ok(ApiResponse<List<PromotionDto>>.Ok(list));
    }

    [HttpGet("code/{code}")]
    public async Task<ActionResult<ApiResponse<PromotionDto>>> GetPromotionByCode(string code)
    {
        var promo = await _context.Promotions.FirstOrDefaultAsync(p => p.Code.ToLower() == code.Trim().ToLower());
        if (promo == null)
        {
            return NotFound(ApiResponse<PromotionDto>.Fail($"Không tìm thấy mã khuyến mãi '{code}'."));
        }

        var dto = new PromotionDto
        {
            Id = promo.Id,
            Code = promo.Code,
            Name = promo.Name,
            Description = promo.Description,
            DiscountType = promo.DiscountType,
            DiscountValue = promo.DiscountValue,
            MaxDiscountAmount = promo.MaxDiscountAmount,
            MinOrderAmount = promo.MinOrderAmount,
            StartDate = promo.StartDate,
            EndDate = promo.EndDate,
            UsageLimit = promo.UsageLimit,
            UsedCount = promo.UsedCount,
            IsActive = promo.IsActive,
            AllowCashierSend = promo.AllowCashierSend
        };

        return Ok(ApiResponse<PromotionDto>.Ok(dto));
    }

    [HttpPost("calculate")]
    public async Task<ActionResult<ApiResponse<CalculatePromotionResultDto>>> CalculateDiscount([FromBody] CalculatePromotionRequestDto request)
    {
        var promo = await _context.Promotions.FirstOrDefaultAsync(p => p.Code.ToLower() == request.PromoCode.Trim().ToLower());
        if (promo == null)
        {
            return BadRequest(ApiResponse<CalculatePromotionResultDto>.Fail($"Mã khuyến mãi '{request.PromoCode}' không tồn tại."));
        }

        var now = DateTime.UtcNow;
        if (!promo.IsActive || now < promo.StartDate || now > promo.EndDate)
        {
            return BadRequest(ApiResponse<CalculatePromotionResultDto>.Fail("Mã khuyến mãi đã hết hạn hoặc chưa kích hoạt."));
        }

        if (promo.UsedCount >= promo.UsageLimit)
        {
            return BadRequest(ApiResponse<CalculatePromotionResultDto>.Fail("Mã khuyến mãi đã hết lượt sử dụng."));
        }

        if (!string.IsNullOrWhiteSpace(request.CustomerId))
        {
            var normalizedCustomerId = request.CustomerId.Trim();
            var alreadyUsed = await _context.PromotionUsages.AnyAsync(
                u => u.PromotionId == promo.Id && u.CustomerId == normalizedCustomerId && u.Status == "Used");
            if (alreadyUsed)
            {
                return BadRequest(ApiResponse<CalculatePromotionResultDto>.Fail("Bạn đã sử dụng mã khuyến mãi này rồi."));
            }
        }

        if (request.OrderTotal < promo.MinOrderAmount)
        {
            return BadRequest(ApiResponse<CalculatePromotionResultDto>.Fail($"Đơn hàng cần đạt tối thiểu {promo.MinOrderAmount:N0}đ để áp dụng mã này."));
        }

        decimal discount = 0;
        if (promo.DiscountType == "Percentage")
        {
            discount = request.OrderTotal * (promo.DiscountValue / 100m);
            if (promo.MaxDiscountAmount.HasValue && discount > promo.MaxDiscountAmount.Value)
            {
                discount = promo.MaxDiscountAmount.Value;
            }
        }
        else // FixedAmount
        {
            discount = promo.DiscountValue;
            if (discount > request.OrderTotal)
            {
                discount = request.OrderTotal;
            }
        }

        var final = Math.Max(0, request.OrderTotal - discount);

        return Ok(ApiResponse<CalculatePromotionResultDto>.Ok(new CalculatePromotionResultDto
        {
            IsValid = true,
            PromotionId = promo.Id,
            PromoCode = promo.Code,
            DiscountAmount = discount,
            FinalTotal = final,
            Message = $"Áp dụng thành công, giảm {discount:N0}đ"
        }));
    }

    [HttpPost("record-usage")]
    public async Task<ActionResult<ApiResponse<bool>>> RecordUsage([FromBody] RecordUsageRequestDto request)
    {
        var promo = await _context.Promotions.FirstOrDefaultAsync(p => p.Code.ToLower() == request.PromoCode.Trim().ToLower());
        if (promo == null) return NotFound(ApiResponse<bool>.Fail("Promotion code was not found."));
        {
            if (!promo.IsActive || promo.StartDate > DateTime.UtcNow || promo.EndDate < DateTime.UtcNow || promo.UsedCount >= promo.UsageLimit)
                return BadRequest(ApiResponse<bool>.Fail("Promotion is inactive or exhausted."));
            if (await _context.PromotionUsages.AnyAsync(u => u.PromotionId == promo.Id && u.OrderId == request.OrderId && u.Status == "Used"))
                return Conflict(ApiResponse<bool>.Fail("Promotion already recorded for this order."));
            if (!string.IsNullOrWhiteSpace(request.CustomerId))
            {
                var normalizedCustomerId = request.CustomerId.Trim();
                if (await _context.PromotionUsages.AnyAsync(u => u.PromotionId == promo.Id && u.CustomerId == normalizedCustomerId && u.Status == "Used"))
                    return Conflict(ApiResponse<bool>.Fail("Khách hàng đã sử dụng mã khuyến mãi này rồi."));
            }
            promo.UsedCount += 1;
            _context.PromotionUsages.Add(new PromotionUsage
            {
                PromotionId = promo.Id,
                OrderId = request.OrderId,
                CustomerId = request.CustomerId,
                DiscountAmount = request.DiscountAmount,
                UsedAt = DateTime.UtcNow,
                Status = "Used"
            });
            await _context.SaveChangesAsync();
        }

        return Ok(ApiResponse<bool>.Ok(true, "Ghi nhận lượt khuyến mãi thành công."));
    }

    [HttpPost("rollback-usage")]
    public async Task<ActionResult<ApiResponse<bool>>> RollbackUsage([FromBody] RollbackUsageRequestDto request)
    {
        var promo = await _context.Promotions.FirstOrDefaultAsync(p => p.Code.ToLower() == request.PromoCode.Trim().ToLower());
        if (promo == null) return NotFound(ApiResponse<bool>.Fail("Promotion code was not found."));
        {
            var usage = await _context.PromotionUsages.FirstOrDefaultAsync(u => u.PromotionId == promo.Id && u.OrderId == request.OrderId && u.Status == "Used");
            if (usage == null) return NotFound(ApiResponse<bool>.Fail("Usage record for this order was not found."));
            promo.UsedCount = Math.Max(0, promo.UsedCount - 1);
            usage.Status = "Reverted";
            await _context.SaveChangesAsync();
        }

        return Ok(ApiResponse<bool>.Ok(true, "Hoàn lại lượt khuyến mãi thành công."));
    }

    // Thống kê lượt dùng và tổng tiền giảm theo từng chương trình khuyến mãi cho ReportService
    [InternalOrRoles(RoleConstants.Admin)]
    [HttpGet("usages/stats")]
    public async Task<ActionResult<ApiResponse<List<PromotionUsageStatDto>>>> GetUsageStats(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null)
    {
        if (!DateRangeHelper.TryNormalizeUtcRange(fromDate, toDate, out var fromUtc, out var toExclusiveUtc, out var dateError))
        {
            return BadRequest(ApiResponse<List<PromotionUsageStatDto>>.Fail(dateError!));
        }

        var usagesQuery = _context.PromotionUsages.AsNoTracking().AsQueryable();
        if (fromUtc.HasValue)
        {
            usagesQuery = usagesQuery.Where(u => u.UsedAt >= fromUtc.Value);
        }

        if (toExclusiveUtc.HasValue)
        {
            usagesQuery = usagesQuery.Where(u => u.UsedAt < toExclusiveUtc.Value);
        }

        var usages = await usagesQuery.ToListAsync();
        var promotions = await _context.Promotions.AsNoTracking().OrderBy(p => p.Id).ToListAsync();

        var stats = promotions.Select(p =>
        {
            var promoUsages = usages.Where(u => u.PromotionId == p.Id).ToList();
            var used = promoUsages.Where(u => u.Status == "Used").ToList();
            var reverted = promoUsages.Where(u => u.Status == "Reverted").ToList();

            return new PromotionUsageStatDto
            {
                PromotionId = p.Id,
                Code = p.Code,
                Name = p.Name,
                UsageCount = used.Count,
                RefundedCount = reverted.Count,
                TotalDiscount = used.Sum(u => u.DiscountAmount),
                OrderCount = used.Select(u => u.OrderId).Distinct().Count()
            };
        }).ToList();

        return Ok(ApiResponse<List<PromotionUsageStatDto>>.Ok(stats));
    }
    private static string? ValidatePromotion(SavePromotionRequestDto r)
    {
        if (r.DiscountType is not ("Percentage" or "FixedAmount")) return "DiscountType must be Percentage or FixedAmount.";
        if (r.EndDate <= r.StartDate) return "EndDate must be later than StartDate.";
        if (r.DiscountType == "Percentage" && r.DiscountValue > 100) return "Percentage discount cannot exceed 100.";
        return null;
    }
    private static void Apply(Promotion p, SavePromotionRequestDto r, string code)
    {
        p.Code=code; p.Name=r.Name.Trim(); p.Description=r.Description.Trim(); p.DiscountType=r.DiscountType;
        p.DiscountValue=r.DiscountValue; p.MaxDiscountAmount=r.MaxDiscountAmount; p.MinOrderAmount=r.MinOrderAmount;
        p.StartDate=r.StartDate.ToUniversalTime(); p.EndDate=r.EndDate.ToUniversalTime(); p.UsageLimit=r.UsageLimit; p.IsActive=r.IsActive; p.AllowCashierSend=r.AllowCashierSend;
    }
    private static PromotionDto ToDto(Promotion p) => new() { Id=p.Id, Code=p.Code, Name=p.Name, Description=p.Description, DiscountType=p.DiscountType, DiscountValue=p.DiscountValue, MaxDiscountAmount=p.MaxDiscountAmount, MinOrderAmount=p.MinOrderAmount, StartDate=p.StartDate, EndDate=p.EndDate, UsageLimit=p.UsageLimit, UsedCount=p.UsedCount, IsActive=p.IsActive, AllowCashierSend=p.AllowCashierSend };
}
