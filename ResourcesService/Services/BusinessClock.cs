namespace ResourcesService.Services;

public sealed class BusinessClock
{
    private readonly TimeZoneInfo _timeZone;

    public BusinessClock(string timeZoneId)
    {
        _timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
    }

    public DateTime Now => DateTime.SpecifyKind(
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _timeZone),
        DateTimeKind.Unspecified);

    // Интервалы передаются местным временем коворкинга, без Z и смещения.
    public string? ValidateInterval(DateTime start, DateTime end, bool requireFuture = true)
    {
        if (start == default || end == default || start >= end)
            return "Время начала должно быть раньше окончания";

        if (start.Kind != DateTimeKind.Unspecified || end.Kind != DateTimeKind.Unspecified)
            return "Укажите местное время коворкинга без Z и смещения часового пояса";

        if (start.Date != end.Date)
            return "Бронирование должно быть в пределах одного дня";

        if (requireFuture && start <= Now)
            return "Нельзя бронировать время в прошлом";

        return null;
    }
}
