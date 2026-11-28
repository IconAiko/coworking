namespace BookingsService.Models;

public class Client : User
{
    public Client()
    {
        Role = "Client";
    }

    public string ContactPhone { get; set; }
        = string.Empty;

    public ICollection<Booking> Bookings { get; set; }
        = new List<Booking>();
}
