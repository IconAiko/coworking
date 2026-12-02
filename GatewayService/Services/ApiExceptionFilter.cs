using GatewayService.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace GatewayService.Services;

// Ошибки API при открытии страницы показываем как обычную страницу с сообщением
public class ApiExceptionFilter : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not ApiException error)
            return;
        context.Result = new ViewResult
        {
            ViewName = "Error",
            StatusCode = error.StatusCode,
            ViewData = new ViewDataDictionary<ErrorViewModel>(
                new EmptyModelMetadataProvider(), context.ModelState)
            {
                Model = new ErrorViewModel(error.StatusCode, error.Message)
            }
        };
        context.ExceptionHandled = true;
    }
}
