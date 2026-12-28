using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace StickyNotesMcp.Infrastructure.Data;

internal sealed class TicksConverter()
    : ValueConverter<DateTimeOffset?, long?>(d => ToTicks(d), t => ToDateTimeOffset(t))
{
    private static DateTimeOffset? ToDateTimeOffset(long? ticks)
    {
        if (ticks is null or <= 0 || ticks > DateTimeOffset.MaxValue.Ticks)
        {
            return null;
        }

        return new DateTimeOffset(ticks.Value, TimeSpan.Zero);
    }

    private static long? ToTicks(DateTimeOffset? dateTimeOffset)
    {
        return dateTimeOffset?.UtcTicks;
    }
}