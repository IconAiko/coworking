using Microsoft.AspNetCore.Mvc;

namespace GatewayService.Controllers;

[ApiExplorerSettings(IgnoreApi = true)]
[AutoValidateAntiforgeryToken]
public abstract class WebController : Controller;
