using System.Reflection;
[assembly: AssemblyTitle(Spire.Product.Title)]
[assembly: AssemblyProduct(Spire.Product.Name)]
[assembly: AssemblyDescription("管理本地和 Steam 创意工坊模组，支持预设切换、依赖检查和操作回滚。")]
[assembly: AssemblyVersion(Spire.Product.Version+".0")]
[assembly: AssemblyFileVersion(Spire.Product.Version+".0")]

namespace Spire {
internal static class Product {
    public const string Name="尖塔万象";
    public const string Title=Name+" · 杀戮尖塔 2 模组管理器";
    public const string Version="7.2.0";
}
}
