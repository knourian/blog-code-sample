using Core;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
app.MapPost("/toc", async (HttpRequest request) =>
{
    using var reader = new StreamReader(request.Body);
    var markdown = await reader.ReadToEndAsync(request.HttpContext.RequestAborted).ConfigureAwait(false);
    return Results.Text(Toc.Generate(markdown), "text/markdown; charset=utf-8");
});
await app.RunAsync().ConfigureAwait(false);
