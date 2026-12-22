using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace ProductService.Services;

public sealed record ScannedBarcodeEvent(long Sequence, string Barcode, DateTime ScannedAtUtc);

public sealed record ScanSessionInfo(
    string SessionId,
    string PhoneToken,
    string PhoneUrlPath,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc,
    IReadOnlyList<string> LanAddresses);

public sealed record ScanPushResult(
    bool Accepted,
    bool Deduped,
    long Sequence,
    string Message,
    bool SessionActive,
    DateTime? ExpiresAtUtc = null);

public sealed record ScanPollResult(
    string SessionId,
    DateTime ExpiresAtUtc,
    IReadOnlyList<ScannedBarcodeEvent> Events);

/// <summary>
/// Quản lý phiên quét mã vạch từ xa: POS trên máy tính tạo phiên, điện thoại gửi barcode
/// qua token phiên, POS poll để nhận. Lưu trong bộ nhớ tiến trình (phù hợp môi trường dev/demo).
/// </summary>
public sealed class ScanSessionService
{
    private const int DefaultTtlMinutes = 10;
    private const int MinTtlMinutes = 1;
    private const int MaxTtlMinutes = 30;
    private const int MaxEventsPerSession = 100;
    private const int MaxBarcodeLength = 100;
    private const int DedupeWindowMs = 1500;
    private const int MaxActiveSessions = 200;

    private sealed class ScanSession
    {
        public required string Id { get; init; }
        public required string Token { get; init; }
        public DateTime CreatedAtUtc { get; init; }
        public DateTime ExpiresAtUtc { get; init; }
        public List<ScannedBarcodeEvent> Events { get; } = new();
        public long LastSequence { get; set; }
    }

    private readonly ConcurrentDictionary<string, ScanSession> _byId = new();
    private readonly ConcurrentDictionary<string, ScanSession> _byToken = new();
    private readonly TimeProvider _timeProvider;

    public ScanSessionService() : this(TimeProvider.System)
    {
    }

    public ScanSessionService(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    public ScanSessionInfo CreateSession(int? ttlMinutes = null)
    {
        CleanupExpired();

        var minutes = Math.Clamp(ttlMinutes ?? DefaultTtlMinutes, MinTtlMinutes, MaxTtlMinutes);
        var now = UtcNow;

        // Giới hạn số phiên đang mở để tránh phình bộ nhớ nếu POS mở nhiều phiên bỏ quên.
        if (_byId.Count >= MaxActiveSessions)
        {
            foreach (var stale in _byId.Values.OrderBy(s => s.CreatedAtUtc).Take(_byId.Count - MaxActiveSessions + 1))
            {
                Remove(stale);
            }
        }

        var session = new ScanSession
        {
            Id = Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant(),
            Token = Base64Url(RandomNumberGenerator.GetBytes(24)),
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddMinutes(minutes)
        };
        _byId[session.Id] = session;
        _byToken[session.Token] = session;

        return new ScanSessionInfo(
            session.Id,
            session.Token,
            $"/phone-scan?token={Uri.EscapeDataString(session.Token)}",
            session.CreatedAtUtc,
            session.ExpiresAtUtc,
            GetLanAddresses());
    }

    public ScanPollResult? GetEvents(string sessionId, long afterSequence, out bool expired)
    {
        expired = false;
        if (!_byId.TryGetValue(sessionId, out var session))
        {
            expired = true;
            return null;
        }

        if (IsExpired(session, UtcNow))
        {
            expired = true;
            Remove(session);
            return null;
        }

        lock (session)
        {
            var events = session.Events.Where(e => e.Sequence > afterSequence).ToList();
            return new ScanPollResult(session.Id, session.ExpiresAtUtc, events);
        }
    }

    public ScanPushResult PushBarcode(string phoneToken, string? rawBarcode)
    {
        if (string.IsNullOrWhiteSpace(phoneToken) || !_byToken.TryGetValue(phoneToken, out var session))
        {
            return new ScanPushResult(false, false, 0, "Phiên quét không tồn tại hoặc đã hết hạn.", false);
        }

        var now = UtcNow;
        if (IsExpired(session, now))
        {
            Remove(session);
            return new ScanPushResult(false, false, 0, "Phiên quét đã hết hạn. Vui lòng tạo phiên mới trên POS.", false);
        }

        var barcode = (rawBarcode ?? string.Empty).Trim();
        if (barcode.Length == 0 || barcode.Length > MaxBarcodeLength)
        {
            return new ScanPushResult(false, false, 0, "Mã vạch không hợp lệ (độ dài 1-100 ký tự).", true, session.ExpiresAtUtc);
        }

        lock (session)
        {
            // Điện thoại có thể báo cùng một mã ở nhiều khung hình liên tiếp → bỏ qua bản trùng gần nhau.
            var last = session.Events.Count > 0 ? session.Events[^1] : null;
            if (last != null &&
                last.Barcode == barcode &&
                (now - last.ScannedAtUtc).TotalMilliseconds < DedupeWindowMs)
            {
                return new ScanPushResult(true, true, last.Sequence, "Đã nhận mã (trùng, bỏ qua).", true, session.ExpiresAtUtc);
            }

            var created = new ScannedBarcodeEvent(++session.LastSequence, barcode, now);
            session.Events.Add(created);
            if (session.Events.Count > MaxEventsPerSession)
            {
                session.Events.RemoveRange(0, session.Events.Count - MaxEventsPerSession);
            }

            return new ScanPushResult(true, false, created.Sequence, "Đã gửi mã vạch tới POS.", true, session.ExpiresAtUtc);
        }
    }

    public bool CloseSession(string sessionId)
    {
        if (!_byId.TryGetValue(sessionId, out var session))
        {
            return false;
        }
        Remove(session);
        return true;
    }

    public static IReadOnlyList<string> GetLanAddresses()
    {
        var addresses = new List<IPAddress>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                foreach (var info in nic.GetIPProperties().UnicastAddresses)
                {
                    if (info.Address.AddressFamily != AddressFamily.InterNetwork)
                    {
                        continue;
                    }
                    var bytes = info.Address.GetAddressBytes();
                    if (bytes[0] == 169 && bytes[1] == 254) continue; // APIPA
                    if (IsPrivate(bytes)) addresses.Add(info.Address);
                }
            }
        }
        catch
        {
            // Không lấy được danh sách interface → trả mảng rỗng, frontend sẽ dùng window.location.
        }

        return addresses
            .Distinct()
            .OrderBy(a => Priority(a.GetAddressBytes()))
            .Select(a => a.ToString())
            .ToList();
    }

    private static int Priority(byte[] bytes)
    {
        if (bytes[0] == 192 && bytes[1] == 168) return 0;
        if (bytes[0] == 10) return 1;
        if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) return 2;
        return 3;
    }

    private static bool IsPrivate(byte[] bytes) =>
        (bytes[0] == 10) ||
        (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
        (bytes[0] == 192 && bytes[1] == 168);

    private void CleanupExpired()
    {
        var now = UtcNow;
        foreach (var session in _byId.Values)
        {
            if (IsExpired(session, now))
            {
                Remove(session);
            }
        }
    }

    private static bool IsExpired(ScanSession session, DateTime now) => now >= session.ExpiresAtUtc;

    private void Remove(ScanSession session)
    {
        _byId.TryRemove(session.Id, out _);
        _byToken.TryRemove(session.Token, out _);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
