using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-044: what a visitor sees when something fails on our side. A plain-language message and a short reference
/// (the request id) to quote to support — never the exception, its message or a stack trace. API calls get JSON
/// (ProblemDetails); a page request gets a small HTML page. Development keeps ASP.NET Core's developer error page.
/// </summary>
public static class ErrorResponses
{
    public const string Title = "Something went wrong";
    public const string Message =
        "Sorry, something went wrong on our side. Please try again in a minute. If it keeps happening, contact us and tell us this reference:";

    /// <summary>The page's only styling. Allowed by its exact hash (no 'unsafe-inline'); the page has no script.</summary>
    private const string PageStyle =
        "body{font-family:system-ui,sans-serif;font-size:20px;line-height:1.5;margin:0;padding:2rem 1.25rem;color:#1a1a1a;background:#fff}" +
        "main{max-width:36rem;margin:0 auto}h1{font-size:1.6rem;color:#0c4a45}code{font-size:1.1rem;background:#eef4f3;padding:.1rem .4rem}" +
        "a{display:inline-block;min-height:48px;line-height:48px;padding:0 1.25rem;margin-top:1rem;background:#0c4a45;color:#fff;" +
        "border-radius:8px;text-decoration:none;font-weight:600}";

    private static readonly string PagePolicy =
        $"default-src 'none'; style-src 'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(PageStyle)))}'; " +
        "base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

    /// <summary>The reference shown to the visitor and written in the log line, so support can find the failure.</summary>
    public static string RequestId(HttpContext ctx) => ctx.TraceIdentifier;

    /// <summary>Every ProblemDetails response (validation errors, 401/403 problems, 500s) carries the request id.</summary>
    public static void AddRequestId(ProblemDetailsContext ctx) =>
        ctx.ProblemDetails.Extensions["requestId"] = RequestId(ctx.HttpContext);

    /// <summary>The exception handler (UseExceptionHandler). The failure itself is logged by ASP.NET Core.</summary>
    public static async Task Handle(HttpContext ctx)
    {
        var id = RequestId(ctx);
        var feature = ctx.Features.Get<IExceptionHandlerPathFeature>();
        // Only the type of the error and the reference: the exception message may hold data from the request.
        ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("ErrorResponses")
            .LogError("Request {RequestId} failed with {ErrorType}", id, feature?.Error.GetType().Name ?? "unknown error");

        ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
        var path = feature?.Path ?? ctx.Request.Path.Value ?? "";
        var wantsPage = !path.StartsWith("/api", StringComparison.OrdinalIgnoreCase)
                        && ctx.Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);
        if (wantsPage)
        {
            ctx.Response.ContentType = "text/html; charset=utf-8";
            ctx.Response.Headers.ContentSecurityPolicy = PagePolicy; // the general CSP is only added when none is set
            await ctx.Response.WriteAsync(Page(id));
            return;
        }
        var problem = new ProblemDetails { Status = StatusCodes.Status500InternalServerError, Title = Title, Detail = $"{Message} {id}" };
        problem.Extensions["requestId"] = id;
        await Results.Problem(problem).ExecuteAsync(ctx);
    }

    private static string Page(string id) =>
        $"""
        <!doctype html>
        <html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{Title} — RahatCare</title><style>{PageStyle}</style></head>
        <body><main><h1>{Title}</h1><p>{Message}</p><p><code>{WebUtility.HtmlEncode(id)}</code></p>
        <a href="/">Go to the home page</a></main></body></html>
        """;
}
