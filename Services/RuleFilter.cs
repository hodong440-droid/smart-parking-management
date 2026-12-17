using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace SmartParking.Services;

public class RuleFilter : IExceptionFilter
{
    public void OnException(ExceptionContext ctx)
    {
        string? message=ctx.Exception switch
        {
            ParkingRule r=>r.Message,
            DbUpdateConcurrencyException => "Thông tin vừa thay đổi. Hãy tải lại trang và kiểm tra phiên đăng nhập.",
            DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } } => "Dữ liệu trùng. Hãy tải lại và kiểm tra.",
            SqlException { Number: 51000 or 1205 } => "Hệ thống đang xử lý. Vui lòng thử lại.",
            _ => null
        };
        if(message==null) return;
        if(ctx.HttpContext.Request.Headers.Accept.ToString()!="application/json" && ctx.RouteData.Values["controller"]?.ToString() is ("Staff" or "Owner" or "Admin"))
        {
            var data=ctx.HttpContext.RequestServices.GetRequiredService<Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataDictionaryFactory>();
            data.GetTempData(ctx.HttpContext)["Error"]=message;
            var controller = ctx.RouteData.Values["controller"]?.ToString();
            var action = controller == "Owner" && ctx.RouteData.Values["action"]?.ToString() == "RenewPlan"
                ? "Billing" : "Index";
            ctx.Result = new RedirectToActionResult(action, controller, null);
        }
        else ctx.Result=new ConflictObjectResult(new {message,openGate=false});
        ctx.ExceptionHandled=true;
    }
}
