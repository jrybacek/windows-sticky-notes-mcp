namespace StickyNotes.Infrastructure.Data;

internal static class TicksConverter
{
    public static DateTimeOffset? ToDateTimeOffset(long? ticks)
    {
        if (ticks is null or <= 0 || ticks > DateTimeOffset.MaxValue.Ticks)
        {
            return null;
        }

        return new DateTimeOffset(ticks.Value, TimeSpan.Zero);
    }

    public static long? ToTicks(DateTimeOffset? dateTimeOffset)
    {
        return dateTimeOffset?.UtcTicks;
    }
}
