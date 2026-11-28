namespace BookingsService.Models;

public class Administrator : User
{
    public Administrator()
    {
        Role = "Administrator";
    }

    public string Position { get; set; }
        = string.Empty;
}
