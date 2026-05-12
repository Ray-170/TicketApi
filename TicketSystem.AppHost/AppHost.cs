using Aspire.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = DistributedApplication.CreateBuilder(args);

var cache = builder.AddConnectionString("ticketCache");
var rabbit = builder.AddConnectionString("rabbitmq");

// 让 AppHost 注册一个健康检查：通过 HTTP 调用 api 的 /alive
builder.Services.AddHealthChecks()
    .AddUrlGroup(new Uri("http://localhost:5160/alive"), "api-health"); // 端口号改为你的 api 实际端口

builder.AddProject<Projects.TicketApi>("api")
    .WithReference(cache)
    .WithReference(rabbit)
    .WithHealthCheck("api-health");   // 使用刚注册的检查名称

builder.Build().Run();