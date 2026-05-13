# 🧠 AI-Driven Ticket Management System

基于 **.NET 10** + **Semantic Kernel** + **.NET Aspire** 的智能工单管理系统。  
支持**自然语言查询**，**Redis 缓存加速**，**RabbitMQ 消息队列预留**，并配备了完整的**健康检查与云原生仪表板监控**。
---

## ✨ 技术栈

| 层次 | 技术 |
|------|------|
| 运行框架 | .NET 10 Minimal API |
| 数据库 | SQLite + Entity Framework Core |
| AI 集成 | Microsoft Semantic Kernel + DeepSeek |
| 缓存 | Redis (手动操作 `IConnectionMultiplexer`) |
| 消息队列 | RabbitMQ (已连接，预留事件驱动) |
| 云原生编排 | .NET Aspire (AppHost + ServiceDefaults) |
| 可观测性 | OpenTelemetry (追踪、指标、健康检查) |
| API 文档 | Swagger / OpenAPI |
---

## 🛠️ 功能清单

- [x] 工单 CRUD（创建、查询、更新、删除）
- [x] AI 自然语言意图提取与数据库查询（例如：“帮我查所有跟登录相关的未解决工单”）
- [x] AI 生成查询结果的友好总结
- [x] Redis 缓存高频 AI 查询，相同问题瞬间响应，降低大模型调用成本
- [x] RabbitMQ 连接预留，随时可接入事件驱动（如工单创建通知）
- [x] Aspire 仪表板实时显示服务状态、全链路追踪、性能指标
- [x] 自定义健康检查：Redis / RabbitMQ 存活探针，仪表板自动告警
---

## 📦 快速启动

### 环境要求
- .NET 10 SDK
- Docker Desktop
- DeepSeek API Key（或兼容大模型接口的服务）
---

### 配置
1. 进入 `TicketApi` 目录，复制 `appsettings.Example.json` 为 `appsettings.json`
2. 填入你的 DeepSeek API Key（JSON 格式如下，请手动补全代码块）：
	```json
   {
     "DeepSeek": {
       "ApiKey": "你的DeepSeek-API-Key"
     }
   }
   ```
3. （可选）进入 `TicketSystem.AppHost` 目录，复制 `appsettings.Example.json` 为 `appsettings.json`，修改 Redis / RabbitMQ 连接串。
---

### 启动系统
在解决方案根目录执行：
```bash
dotnet run --project TicketSystem.AppHost
```
控制台会打印仪表板地址和登录令牌，浏览器打开即可监控所有服务。  
API Swagger 页面可从仪表板 `api` 资源行的链接直接打开。
---

### 测试 AI 查询
1. 在 Swagger 中找到 `POST /api/tickets/ai-query`
2. 输入自然语言，如“帮我查一下登录相关的问题”
3. 点击 Execute，将看到 AI 提取的关键词、匹配的工单列表及一段中文总结
4. 再次执行相同查询，响应速度将明显提升（命中 Redis 缓存）
---

## 🩺 健康监控验证

系统已集成对 Redis 和 RabbitMQ 的实时健康检查，并反映在 Aspire 仪表板上。

1. 启动系统后，仪表板显示 `api` 状态为绿色 `Running`
2. 在 Docker Desktop 中**停止** Redis 容器
3. 等待约 30 秒，仪表板 `api` 资源变为红色 `Unhealthy`
4. 重新启动 Redis，等待 30 秒后自动恢复绿色
5. RabbitMQ 同理，停止后 `api` 也会变红
---

## 🧱 项目结构概要

```plaintext
TicketApi.sln
├── TicketApi                   # 主 API 项目
│   ├── Program.cs              # 全部路由与启动配置
│   ├── Models/Ticket.cs        # 工单数据模型
│   ├── Data/AppDbContext.cs    # EF Core 上下文
│   ├── HealthChecks/           # 自定义健康检查
│   └── Migrations/             # 数据库迁移
├── TicketSystem.AppHost        # Aspire 编排器
│   ├── AppHost.cs              # 资源定义与依赖注入
│   └── appsettings.Example.json
└── TicketSystem.ServiceDefaults # 共享服务配置
    └── Extensions.cs            # OpenTelemetry、健康检查端点等
```
---

## 📌 注意事项

- **安全**：所有敏感信息（API Key、连接串）均通过 `appsettings.json` 管理，该文件已加入 `.gitignore`，不会提交到 Git。
- **版本**：项目基于 .NET 10.0 LTS 构建，依赖的 Aspire 包版本可能随预览版更新，如遇编译问题请检查 NuGet 包兼容性。
- **贡献**：欢迎提 Issue 和 PR！