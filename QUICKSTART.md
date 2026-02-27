# 快速开始指南

本指南将帮助你快速上手 DistributedLock 分布式锁系统。

## 📦 安装和设置

### 使用 DevContainer（推荐）

1. 克隆仓库
2. 在 VS Code 中打开项目
3. 按 `F1` → 选择 `Dev Containers: Reopen in Container`
4. 等待容器构建完成（Azurite 会自动启动）

### 本地开发

1. 安装 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
2. 安装 [Azurite](https://learn.microsoft.com/en-us/azure/storage/common/storage-use-azurite)
3. 启动 Azurite: `azurite --silent`
4. 克隆仓库并构建: `dotnet build`

## 🚀 基本使用

### 1. 初始化组件

```csharp
using DistributedLock;

// 创建存储账户访问对象
var storageAccountAccess = new StorageAccountAccess("UseDevelopmentStorage=true;");

// 创建 Owner 管理器
var ownerManager = new OwnerManager(storageAccountAccess);

// 创建分布式锁管理器
var lockManager = new DistributedLockManager(storageAccountAccess, ownerManager);

// 创建任务调度器
var taskScheduler = new DistributedTaskScheduler(ownerManager);
```

### 2. 获取和释放锁

```csharp
var lockName = "my-resource";

// 获取锁
bool acquired = await lockManager.AcquireLockAsync(lockName);

if (acquired)
{
    try
    {
        // 执行需要互斥访问的操作
        Console.WriteLine("锁已获取，执行关键操作...");
        await DoSomethingCritical();
    }
    finally
    {
        // 始终释放锁
        await lockManager.ReleaseLockAsync(lockName);
    }
}
else
{
    Console.WriteLine("无法获取锁，资源正被其他节点使用");
}
```

### 3. 使用任务调度器

```csharp
var taskName = "my-task";

// 检查当前节点是否是该任务的 Owner
if (await taskScheduler.IsOwner(taskName))
{
    // 获取锁并执行任务
    bool lockAcquired = await lockManager.AcquireLockAsync(taskName);
    
    if (lockAcquired)
    {
        try
        {
            // 执行任务
            Console.WriteLine($"节点 {Program.PartitionId} 正在处理任务 {taskName}");
            await ProcessTask(taskName);
        }
        finally
        {
            await lockManager.ReleaseLockAsync(taskName);
        }
    }
}
else
{
    Console.WriteLine("当前节点不是此任务的 Owner");
}
```

### 4. 完整的工作流示例

```csharp
public static async Task WorkerProc(
    DistributedTaskScheduler taskManager,
    DistributedLockManager lockManager,
    string taskName,
    CancellationToken cancellationToken)
{
    try
    {
        // 1. 检查是否是 Owner
        if (!await taskManager.IsOwner(taskName))
        {
            Console.WriteLine($"任务 {taskName} 不由当前节点负责");
            return;
        }

        // 2. 获取锁
        bool lockAcquired = await lockManager.AcquireLockAsync(taskName);
        if (!lockAcquired)
        {
            Console.WriteLine($"任务 {taskName} 无法获取锁");
            return;
        }

        try
        {
            // 3. 执行任务
            while (!cancellationToken.IsCancellationRequested)
            {
                // 定期检查是否仍是 Owner
                if (!await taskManager.IsOwner(taskName))
                {
                    Console.WriteLine($"任务 {taskName} 的 Owner 已变更");
                    break;
                }

                // 执行实际工作
                Console.WriteLine($"处理任务 {taskName}...");
                await Task.Delay(1000, cancellationToken);
            }
        }
        finally
        {
            // 4. 释放锁
            await lockManager.ReleaseLockAsync(taskName);
        }
    }
    catch (Exception e)
    {
        Console.WriteLine($"任务 {taskName} 发生异常: {e.Message}");
    }
}
```

## 🔧 高级用法

### 自定义一致性哈希

```csharp
// 创建自定义复制因子的一致性哈希
var customHash = new ConsistentHash(replicationCount: 200);

var nodes = new List<string> { "node1", "node2", "node3" };
await customHash.Initialize(nodes);

var assignedNode = await customHash.GetNode("my-task");
Console.WriteLine($"任务被分配到节点: {assignedNode}");
```

### 获取 Owner 列表

```csharp
// 获取所有活跃的 Owner
var ownerList = await ownerManager.GetAvailableOwnerList();

foreach (var ownerId in ownerList)
{
    Console.WriteLine($"活跃的 Owner: {ownerId}");
}
```

### 检查 Owner 状态

```csharp
var ownerId = "some-guid";
bool isExpired = await ownerManager.IsOwnerExpired(ownerId);

if (isExpired)
{
    Console.WriteLine($"Owner {ownerId} 已过期");
}
```

## 🧪 运行测试

```bash
# 运行所有测试
./run-tests.sh

# 运行单元测试
./run-tests.sh unit

# 查看详细输出
./run-tests.sh verbose
```

## 📚 核心概念

### 分布式锁
- 基于 Azure Blob Storage 的乐观并发控制
- 使用 ETag 防止并发冲突
- 支持锁的自动过期（通过 Owner 过期机制）

### Owner 管理
- 每个节点定期发送心跳保持活跃状态
- 心跳间隔: 5 秒
- 过期时间: 15 秒（3 倍心跳间隔）
- 使用缓存减少存储访问

### 一致性哈希
- 用于任务在多节点间的分配
- 节点增删时最小化任务重新分配
- 支持自定义虚拟节点数量

### 任务调度
- 基于一致性哈希分配任务
- 每个任务总是分配到同一个节点（在节点列表不变的情况下）
- 支持动态节点增删

## ⚠️ 注意事项

1. **锁的释放**: 始终在 `finally` 块中释放锁
2. **Owner 检查**: 长时间运行的任务应定期检查 Owner 状态
3. **异常处理**: 捕获并处理所有可能的异常
4. **资源清理**: 测试和开发时注意清理存储中的锁资源
5. **生产环境**: 使用真实的 Azure Storage 而非 Azurite

## 🐛 常见问题

### 锁无法获取
- 检查 Azurite 是否运行
- 验证连接字符串是否正确
- 确认锁是否已被其他节点持有

### Owner 过期
- 检查网络连接
- 验证节点是否正常运行
- 查看心跳是否正常发送

### 任务分配不均
- 增加一致性哈希的复制因子
- 检查节点列表是否正确
- 验证哈希算法实现

## 📖 更多资源

- [完整测试文档](DistributedLock.Tests/README.md)
- [主 README](README.md)
- [Azure Storage 文档](https://learn.microsoft.com/en-us/azure/storage/)

## 💡 最佳实践

1. **锁粒度**: 使用细粒度的锁以提高并发性
2. **超时处理**: 为长时间操作设置超时
3. **重试机制**: 实现适当的重试逻辑
4. **监控**: 监控锁的获取/释放和 Owner 心跳
5. **日志**: 记录关键操作以便调试
