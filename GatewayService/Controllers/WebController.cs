using Microsoft.AspNetCore.Mvc;

namespace GatewayService.Controllers;

// Эти контроллеры возвращают страницы. JSON API сохраняют свои маршруты /api/
[ApiExplorerSettings(IgnoreApi = true)]
[AutoValidateAntiforgeryToken]
public abstract class WebController : Controller;
