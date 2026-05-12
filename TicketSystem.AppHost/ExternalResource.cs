using Aspire.Hosting.ApplicationModel;

namespace TicketSystem.AppHost;

/// <summary>
/// 代表一个已存在于外部的资源（如本地 Docker 容器），仅注入连接串，Aspire 不管理生命周期。
/// </summary>
public class ExternalResource(string name) : Resource(name), IResourceWithConnectionString
{
    // 关键：属性名必须是 ConnectionStringExpression，不能是 ConnectionStringReference
    public ReferenceExpression ConnectionStringExpression =>
        ReferenceExpression.Create($"{Name}_connectionString");
}