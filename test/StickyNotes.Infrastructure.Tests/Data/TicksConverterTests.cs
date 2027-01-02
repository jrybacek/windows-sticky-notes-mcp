using StickyNotes.Infrastructure.Data;

namespace StickyNotes.Infrastructure.Tests.Data;

public class TicksConverterTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(long.MaxValue)]
    public void ToDateTimeOffset_InvalidTicks_ReturnsNull(long? ticks)
    {
        Assert.Null(TicksConverter.ToDateTimeOffset(ticks));
    }

    [Fact]
    public void RoundTrip_ValidDateTimeOffset_PreservesUtcTicks()
    {
        var original = new DateTimeOffset(2026, 7, 28, 15, 45, 30, TimeSpan.FromHours(2));

        var ticks = TicksConverter.ToTicks(original);
        var restored = TicksConverter.ToDateTimeOffset(ticks);

        Assert.Equal(original.UtcTicks, ticks);
        Assert.Equal(original.ToUniversalTime(), restored);
        Assert.Equal(TimeSpan.Zero, restored?.Offset);
    }

    [Fact]
    public void ToTicks_Null_ReturnsNull()
    {
        Assert.Null(TicksConverter.ToTicks(null));
    }
}
