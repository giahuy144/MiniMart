namespace ProductService.DTOs;

public class CreateScanSessionRequest
{
    public int? TtlMinutes { get; set; }
}

public class ScanSessionCreatedDto
{
    public string SessionId { get; set; } = string.Empty;
    public string PhoneToken { get; set; } = string.Empty;
    public string PhoneUrlPath { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public List<string> LanAddresses { get; set; } = new();
}

public class ScanSessionEventDto
{
    public long Sequence { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public DateTime ScannedAtUtc { get; set; }
}

public class ScanSessionEventsDto
{
    public string SessionId { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public List<ScanSessionEventDto> Events { get; set; } = new();
}

public class PushScanBarcodeRequest
{
    public string Barcode { get; set; } = string.Empty;
}

public class PushScanBarcodeResultDto
{
    public bool Accepted { get; set; }
    public bool Deduped { get; set; }
    public long Sequence { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTime? ExpiresAtUtc { get; set; }
}
