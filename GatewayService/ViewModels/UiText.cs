namespace GatewayService.ViewModels;

public static class UiText
{
    public static readonly string[] Statuses = ["Confirmed", "InUse", "Completed", "Cancelled", "Rejected"];
    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(
        DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow"));
    public static bool CanChange(BookingInfo booking) => booking.Status == "Confirmed" && booking.StartTime > Now;
    public static string Status(string value) => value switch
    {
        "Confirmed" => "Подтверждено", "InUse" => "Используется", "Completed" => "Завершено",
        "Cancelled" => "Отменено", "Rejected" => "Отклонено", _ => value
    };
}
