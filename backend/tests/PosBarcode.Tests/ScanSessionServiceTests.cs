using ProductService.Services;
using Xunit;

namespace PosBarcode.Tests;

public sealed class ScanSessionServiceTests
{
    private sealed class FakeTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 6, 1, 8, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    [Fact]
    public void CreateSession_ReturnsUnguessableIdentifiersAndPhonePath()
    {
        var service = new ScanSessionService();

        var first = service.CreateSession(10);
        var second = service.CreateSession(10);

        Assert.NotEqual(first.SessionId, second.SessionId);
        Assert.NotEqual(first.PhoneToken, second.PhoneToken);
        Assert.True(first.PhoneToken.Length >= 32);
        Assert.Equal($"/phone-scan?token={Uri.EscapeDataString(first.PhoneToken)}", first.PhoneUrlPath);
        Assert.Equal(TimeSpan.FromMinutes(10), first.ExpiresAtUtc - first.CreatedAtUtc);
    }

    [Fact]
    public void PushBarcode_ThenPoll_ReturnsEventsAfterSequenceOnly()
    {
        var service = new ScanSessionService();
        var session = service.CreateSession();

        var first = service.PushBarcode(session.PhoneToken, "8934673123456");
        Assert.True(first.Accepted);
        Assert.False(first.Deduped);
        Assert.Equal(1, first.Sequence);

        var second = service.PushBarcode(session.PhoneToken, "8934567890123");
        Assert.True(second.Accepted);
        Assert.Equal(2, second.Sequence);

        var all = service.GetEvents(session.SessionId, 0, out var expired);
        Assert.NotNull(all);
        Assert.False(expired);
        Assert.Equal(new[] { "8934673123456", "8934567890123" }, all!.Events.Select(e => e.Barcode));

        var afterFirst = service.GetEvents(session.SessionId, 1, out _);
        Assert.NotNull(afterFirst);
        Assert.Single(afterFirst!.Events);
        Assert.Equal("8934567890123", afterFirst.Events[0].Barcode);
        Assert.Equal(2, afterFirst.Events[0].Sequence);
    }

    [Fact]
    public void PushBarcode_DedupesSameBarcodeWithinWindow_ButAcceptsAfterWindow()
    {
        var clock = new FakeTimeProvider();
        var service = new ScanSessionService(clock);
        var session = service.CreateSession();

        var first = service.PushBarcode(session.PhoneToken, "8934673123456");
        var duplicate = service.PushBarcode(session.PhoneToken, "8934673123456");
        Assert.True(duplicate.Accepted);
        Assert.True(duplicate.Deduped);
        Assert.Equal(first.Sequence, duplicate.Sequence);

        clock.Advance(TimeSpan.FromSeconds(2));
        var later = service.PushBarcode(session.PhoneToken, "8934673123456");
        Assert.True(later.Accepted);
        Assert.False(later.Deduped);
        Assert.Equal(2, later.Sequence);
    }

    [Fact]
    public void PushBarcode_RejectsUnknownTokenAndInvalidBarcode()
    {
        var service = new ScanSessionService();
        var unknown = service.PushBarcode("not-a-real-token", "8934673123456");
        Assert.False(unknown.Accepted);
        Assert.False(unknown.SessionActive);

        var session = service.CreateSession();
        var empty = service.PushBarcode(session.PhoneToken, "   ");
        Assert.False(empty.Accepted);
        Assert.True(empty.SessionActive);

        var tooLong = service.PushBarcode(session.PhoneToken, new string('9', 101));
        Assert.False(tooLong.Accepted);
        Assert.True(tooLong.SessionActive);
    }

    [Fact]
    public void ExpiredSession_IsRejectedAndRemoved()
    {
        var clock = new FakeTimeProvider();
        var service = new ScanSessionService(clock);
        var session = service.CreateSession(1);

        clock.Advance(TimeSpan.FromSeconds(61));

        var push = service.PushBarcode(session.PhoneToken, "8934673123456");
        Assert.False(push.Accepted);
        Assert.False(push.SessionActive);

        var poll = service.GetEvents(session.SessionId, 0, out var expired);
        Assert.Null(poll);
        Assert.True(expired);
    }

    [Fact]
    public void CloseSession_InvalidatesPollingAndPushing()
    {
        var service = new ScanSessionService();
        var session = service.CreateSession();

        Assert.True(service.CloseSession(session.SessionId));
        Assert.False(service.CloseSession(session.SessionId));

        Assert.Null(service.GetEvents(session.SessionId, 0, out var expired));
        Assert.True(expired);
        Assert.False(service.PushBarcode(session.PhoneToken, "8934673123456").Accepted);
    }
}
