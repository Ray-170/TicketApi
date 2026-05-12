using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.SemanticKernel;
using StackExchange.Redis;
using TicketApi.Data;
using TicketApi.HealthChecks;
using TicketApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Aspire 服务默认配置（OpenTelemetry、健康检查端点等）
builder.AddServiceDefaults();

// 注册 SQLite 数据库
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite("Data Source=TicketDb.db"));

// 注册 Redis 客户端（Aspire 会从环境变量注入名为 "ticketCache" 的连接串）
builder.AddRedisClient("ticketCache");

// 注册 RabbitMQ 客户端（Aspire 会从环境变量注入名为 "rabbitmq" 的连接串）
builder.AddRabbitMQClient("rabbitmq");

// 注册健康检查：包含 Redis 和 RabbitMQ 的存活检测
builder.Services.AddHealthChecks()
    .AddCheck<RedisHealthCheck>("redis")
    .AddCheck<RabbitMqHealthCheck>("rabbitmq");

// 注册 Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// 读取 DeepSeek API Key
var apiKey = builder.Configuration["DeepSeek:ApiKey"];
if (string.IsNullOrWhiteSpace(apiKey))
    throw new InvalidOperationException("DeepSeek API Key 未配置。请在 appsettings.json 或环境变量中设置 'DeepSeek:ApiKey'。");

// 注册 Semantic Kernel + DeepSeek
builder.Services.AddKernel()
    .AddOpenAIChatCompletion(
        modelId: "deepseek-chat",
        apiKey: apiKey,
        endpoint: new Uri("https://api.deepseek.com/"));

var app = builder.Build();

// 暴露健康检查端点 /health 和 /alive（必须调用）
app.MapDefaultEndpoints();

// Swagger 仅在开发环境启用
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// 自动应用数据库迁移
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

// ========== 工单 CRUD ==========

app.MapGet("/api/tickets", async (AppDbContext db, string? status) =>
{
    var query = db.Tickets.AsQueryable();
    if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<TicketStatus>(status, true, out var statusEnum))
        query = query.Where(t => t.Status == statusEnum);
    var tickets = await query.OrderByDescending(t => t.CreatedAt).ToListAsync();
    return Results.Ok(tickets);
});

app.MapGet("/api/tickets/{id:int}", async (AppDbContext db, int id) =>
{
    var ticket = await db.Tickets.FindAsync(id);
    return ticket is null ? Results.NotFound(new { Message = "工单不存在" }) : Results.Ok(ticket);
});

app.MapPost("/api/tickets", async (AppDbContext db, CreateTicketRequest request) =>
{
    var ticket = new Ticket
    {
        Title = request.Title,
        Description = request.Description,
        CreatedAt = DateTime.UtcNow,
        Status = TicketStatus.Open
    };
    db.Tickets.Add(ticket);
    await db.SaveChangesAsync();
    return Results.Created($"/api/tickets/{ticket.Id}", ticket);
});

app.MapPut("/api/tickets/{id:int}", async (AppDbContext db, int id, UpdateTicketRequest request) =>
{
    var ticket = await db.Tickets.FindAsync(id);
    if (ticket is null) return Results.NotFound(new { Message = "工单不存在" });
    if (!string.IsNullOrWhiteSpace(request.Title)) ticket.Title = request.Title;
    if (!string.IsNullOrWhiteSpace(request.Description)) ticket.Description = request.Description;
    if (request.Status.HasValue) ticket.Status = request.Status.Value;
    await db.SaveChangesAsync();
    return Results.Ok(ticket);
});

app.MapDelete("/api/tickets/{id:int}", async (AppDbContext db, int id) =>
{
    var ticket = await db.Tickets.FindAsync(id);
    if (ticket is null) return Results.NotFound(new { Message = "工单不存在" });
    db.Tickets.Remove(ticket);
    await db.SaveChangesAsync();
    return Results.Ok(new { Message = "工单已删除" });
});

// ========== AI 自然语言查询（带 Redis 缓存） ==========

app.MapPost("/api/tickets/ai-query", async (
    AppDbContext db,
    [FromServices] Kernel kernel,
    string userMessage,
    [FromServices] IConnectionMultiplexer redis) =>
{
    var cacheKey = $"ai_query_{userMessage}";
    var db_redis = redis.GetDatabase();
    var cached = await db_redis.StringGetAsync(cacheKey);

    if (cached.HasValue)
    {
        var cachedResult = System.Text.Json.JsonSerializer.Deserialize<object>(cached.ToString());
        return Results.Ok(cachedResult);
    }

    var prompt = $$"""
        你是一个工单查询助手。根据用户输入，提取查询意图，只返回一个 JSON 对象，格式如下：
        {
            "statusFilter": "Open|InProgress|Resolved|Closed|All",
            "keyword": "提取的关键词，如果没有则为空字符串"
        }
        不要包含任何其他文字，只返回 JSON。
        用户输入：{{userMessage}}
        """;

    var response = await kernel.InvokePromptAsync(prompt);
    var aiOutput = response.ToString().Trim();

    string? keyword = null;
    TicketStatus? statusFilter = null;

    try
    {
        using var jsonDoc = System.Text.Json.JsonDocument.Parse(aiOutput);
        var root = jsonDoc.RootElement;
        if (root.TryGetProperty("statusFilter", out var statusElement))
        {
            var statusStr = statusElement.GetString();
            if (!string.IsNullOrEmpty(statusStr) && !statusStr.Equals("All", StringComparison.OrdinalIgnoreCase))
                if (Enum.TryParse<TicketStatus>(statusStr, true, out var parsedStatus))
                    statusFilter = parsedStatus;
        }
        if (root.TryGetProperty("keyword", out var keywordElement))
        {
            keyword = keywordElement.GetString();
            if (string.IsNullOrWhiteSpace(keyword)) keyword = null;
        }
    }
    catch { }

    var query = db.Tickets.AsQueryable();
    if (statusFilter.HasValue)
        query = query.Where(t => t.Status == statusFilter.Value);
    if (!string.IsNullOrWhiteSpace(keyword))
        query = query.Where(t => t.Title.Contains(keyword) || t.Description.Contains(keyword));

    var results = await query.OrderByDescending(t => t.CreatedAt).ToListAsync();

    var summaryPrompt = $"用户查询：{userMessage}，找到 {results.Count} 条结果。请用一句中文友好地总结，并简单列出工单标题。";
    var summaryResponse = await kernel.InvokePromptAsync(summaryPrompt);
    var summary = summaryResponse.ToString().Trim();

    var resultObj = new { Summary = summary, Tickets = results };
    var json = System.Text.Json.JsonSerializer.Serialize(resultObj);

    await db_redis.StringSetAsync(cacheKey, json, TimeSpan.FromMinutes(5));

    return Results.Ok(resultObj);
});

app.Run();

// DTO 请求类
public record CreateTicketRequest(string Title, string? Description);
public record UpdateTicketRequest(string? Title, string? Description, TicketStatus? Status);