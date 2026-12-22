using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMart.Shared.Responses;
using ProductService.DTOs;
using ProductService.Services;

namespace ProductService.Controllers;

[ApiController]
[Route("api/scan-sessions")]
[Authorize(Roles = "Admin,Cashier")]
public class ScanSessionsController : ControllerBase
{
    private readonly ScanSessionService _sessions;

    public ScanSessionsController(ScanSessionService sessions)
    {
        _sessions = sessions;
    }

    /// <summary>Tạo phiên quét mới cho POS và trả token để điện thoại gửi mã vạch.</summary>
    [HttpPost]
    public ActionResult<ApiResponse<ScanSessionCreatedDto>> CreateSession([FromBody] CreateScanSessionRequest? request)
    {
        var info = _sessions.CreateSession(request?.TtlMinutes);
        var dto = new ScanSessionCreatedDto
        {
            SessionId = info.SessionId,
            PhoneToken = info.PhoneToken,
            PhoneUrlPath = info.PhoneUrlPath,
            CreatedAtUtc = info.CreatedAtUtc,
            ExpiresAtUtc = info.ExpiresAtUtc,
            LanAddresses = info.LanAddresses.ToList()
        };
        return Ok(ApiResponse<ScanSessionCreatedDto>.Ok(dto, "Tạo phiên quét thành công."));
    }

    /// <summary>POS poll các mã vạch mới sau sequence đã nhận gần nhất.</summary>
    [HttpGet("{sessionId}/barcodes")]
    public ActionResult<ApiResponse<ScanSessionEventsDto>> GetBarcodes(
        string sessionId,
        [FromQuery] long after = 0)
    {
        var result = _sessions.GetEvents(sessionId, after, out var expired);
        if (result == null)
        {
            var message = expired
                ? "Phiên quét không tồn tại hoặc đã hết hạn."
                : "Không tìm thấy phiên quét.";
            return NotFound(ApiResponse<ScanSessionEventsDto>.Fail(message));
        }

        var dto = new ScanSessionEventsDto
        {
            SessionId = result.SessionId,
            ExpiresAtUtc = result.ExpiresAtUtc,
            Events = result.Events
                .Select(e => new ScanSessionEventDto
                {
                    Sequence = e.Sequence,
                    Barcode = e.Barcode,
                    ScannedAtUtc = e.ScannedAtUtc
                })
                .ToList()
        };
        return Ok(ApiResponse<ScanSessionEventsDto>.Ok(dto));
    }

    /// <summary>Đóng phiên quét khi POS ngắt kết nối.</summary>
    [HttpDelete("{sessionId}")]
    public ActionResult<ApiResponse<bool>> CloseSession(string sessionId)
    {
        var closed = _sessions.CloseSession(sessionId);
        return closed
            ? Ok(ApiResponse<bool>.Ok(true, "Đã đóng phiên quét."))
            : NotFound(ApiResponse<bool>.Fail("Phiên quét không tồn tại hoặc đã hết hạn."));
    }

    /// <summary>Điện thoại gửi mã vạch đã quét tới phiên (xác thực bằng token phiên, không cần đăng nhập).</summary>
    [HttpPost("phone/{phoneToken}/barcodes")]
    [AllowAnonymous]
    public ActionResult<ApiResponse<PushScanBarcodeResultDto>> PushBarcodeFromPhone(
        string phoneToken,
        [FromBody] PushScanBarcodeRequest? request)
    {
        var result = _sessions.PushBarcode(phoneToken, request?.Barcode);
        var dto = new PushScanBarcodeResultDto
        {
            Accepted = result.Accepted,
            Deduped = result.Deduped,
            Sequence = result.Sequence,
            Message = result.Message,
            ExpiresAtUtc = result.ExpiresAtUtc
        };

        if (result.Accepted)
        {
            return Ok(ApiResponse<PushScanBarcodeResultDto>.Ok(dto, result.Message));
        }

        return result.SessionActive
            ? BadRequest(ApiResponse<PushScanBarcodeResultDto>.Fail(result.Message))
            : NotFound(ApiResponse<PushScanBarcodeResultDto>.Fail(result.Message));
    }
}
