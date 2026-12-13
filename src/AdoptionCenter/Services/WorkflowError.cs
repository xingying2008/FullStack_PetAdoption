using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace AdoptionCenter.Services;

public class WorkflowError(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

public class WorkflowErrorFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var (code, message) = context.Exception switch
        {
            WorkflowError e => (e.Status, e.Message),
            Microsoft.Data.SqlClient.SqlException { Number: 1205 } => (409, "Another change completed at the same time. Reopen the record and try again."),
            Microsoft.Data.Sqlite.SqliteException { SqliteErrorCode: 5 or 6 } => (409, "The database is completing another change. Please retry."),
            DbUpdateConcurrencyException => (409, "This record changed. Reopen it to see the latest version."),
            DbUpdateException => (409, "The change conflicts with a linked or existing record. Refresh and try again."),
            _ => (0, "")
        };
        if (code == 0)
            return;
        if (context.HttpContext.Request.Path.StartsWithSegments("/api"))
            context.Result = new ObjectResult(new ProblemDetails { Status = code, Title = message }) { StatusCode = code };
        else
        {
            var view = new ViewResult { ViewName = "~/Views/Shared/Problem.cshtml", StatusCode = code };
            view.ViewData = new(new Microsoft.AspNetCore.Mvc.ModelBinding.EmptyModelMetadataProvider(), context.ModelState);
            view.ViewData["Message"] = message;
            context.Result = view;
        }
        context.ExceptionHandled = true;
    }
}
