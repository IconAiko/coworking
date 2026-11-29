namespace GatewayService.Models;

public class Client : User
{
    public Client()
    {
        Role = "Client";
    }

    public string ContactPhone { get; set; }
        = string.Empty;
}
