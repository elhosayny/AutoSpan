using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddAutoSpan();

builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("autospan-sample"))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddSource(typeof(IOrderService).Assembly.GetName().Name!)
        .AddOtlpExporter());
var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGet("/orders", (IOrderService orders) => Results.Ok(orders.GetOrderCount()));
app.MapGet("/orders/summary", async (IOrderService orders) =>
{
    string summary = orders.GetSummary(count => $"{count} orders");
    string asyncSummary = await orders.GetSummaryAsync(count => $"{count} orders (async)");
    return Results.Ok(new { summary, asyncSummary });
});
app.MapPost("/orders", async (IOrderService orders) =>
{
    await orders.PlaceOrderAsync("standard", "example-customer");
    return Results.Ok("Order placed.");
});
app.MapDelete("/orders", (IOrderService orders) =>
{
    try
    {
        orders.CancelOrder();
        return Results.NoContent();
    }
    catch (InvalidOperationException)
    {
        return Results.Problem("The order could not be cancelled.");
    }
});

app.Run();

