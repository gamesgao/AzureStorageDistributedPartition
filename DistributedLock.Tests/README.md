# DistributedLock 测试项目

这是 DistributedLock 分布式锁系统的完整测试套件。

## 📋 测试覆盖范围

### 1. 单元测试

#### DistributedLockManagerTests
- ✅ 锁的获取和释放
- ✅ 锁冲突处理
- ✅ 重入锁检测
- ✅ 多锁并发管理
- ✅ 错误处理

#### ConsistentHashTests
- ✅ 节点初始化和分配
- ✅ 一致性保证（相同任务总是分配到同一节点）
- ✅ 负载均衡验证
- ✅ 节点增删时的最小重新分配
- ✅ 不同复制因子的影响

#### DistributedTaskSchedulerTests
- ✅ Owner 判断
- ✅ 任务分配一致性
- ✅ 与 OwnerManager 集成

#### OwnerManagerTests
- ✅ Owner 注册和心跳
- ✅ Owner 过期检测
- ✅ Owner 列表获取
- ✅ 缓存机制验证

#### MurmurHash2Tests
- ✅ 哈希一致性
- ✅ 哈希分布均匀性
- ✅ 特殊字符处理
- ✅ 冲突率测试

### 2. 集成测试

#### IntegrationTests
- ✅ 完整工作流（Owner 判断 → 锁获取 → 任务执行 → 锁释放）
- ✅ 多任务并发执行
- ✅ 任务重新分配处理
- ✅ 压力测试
- ✅ 端到端场景测试

### 3. 并发测试

#### ConcurrencyTests
- ✅ 多线程锁竞争
- ✅ 锁的互斥性验证
- ✅ 并发读写保护
- ✅ 死锁预防
- ✅ 竞态条件测试

### 4. 性能测试

#### PerformanceTests
- ✅ 锁获取性能
- ✅ 锁释放性能
- ✅ 一致性哈希查找性能
- ✅ Owner 列表获取（缓存效果）
- ✅ 高并发吞吐量测试

## 🚀 运行测试

### 前置条件

确保 Azurite 存储模拟器正在运行：

```bash
# 如果在 DevContainer 中，Azurite 会自动启动
# 如果在本地，需要手动启动 Azurite
azurite --silent --location /tmp/azurite --debug /tmp/azurite/debug.log
```

### 运行所有测试

```bash
# 进入测试项目目录
cd DistributedLock.Tests

# 运行所有测试
dotnet test

# 运行测试并显示详细输出
dotnet test --verbosity normal

# 运行测试并生成代码覆盖率报告
dotnet test --collect:"XPlat Code Coverage"
```

### 运行特定测试类

```bash
# 只运行 DistributedLockManagerTests
dotnet test --filter "FullyQualifiedName~DistributedLockManagerTests"

# 只运行 ConsistentHashTests
dotnet test --filter "FullyQualifiedName~ConsistentHashTests"

# 只运行并发测试
dotnet test --filter "FullyQualifiedName~ConcurrencyTests"
```

### 运行特定测试方法

```bash
# 运行特定的测试方法
dotnet test --filter "FullyQualifiedName~DistributedLockManagerTests.AcquireLock_ShouldSucceed_WhenLockIsAvailable"
```

## 📊 测试报告

测试结果会显示：
- ✅ 通过的测试数量
- ❌ 失败的测试数量
- ⏱️ 执行时间
- 📈 性能指标（在性能测试中）

示例输出：
```
Test run for DistributedLock.Tests.dll (.NET 8.0)
Microsoft (R) Test Execution Command Line Tool Version 18.0.1

Starting test execution, please wait...
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:    50, Skipped:     0, Total:    50, Duration: 15 s
```

## 🛠️ 测试工具和辅助类

### TestHelper
提供常用的测试辅助方法：
- `GenerateUniqueName()` - 生成唯一的测试资源名称
- `RetryAsync()` - 重试机制
- `WaitForConditionAsync()` - 等待条件满足
- `MeasureAsync()` - 测量操作执行时间
- `CleanupLocksAsync()` - 清理测试资源

### TestDataGenerator
生成测试数据：
- `GenerateRandomString()` - 随机字符串
- `GenerateTaskNames()` - 任务名称列表
- `GenerateNodeNames()` - 节点名称列表

### PerformanceMetrics
性能指标收集：
- 总操作数
- 成功/失败次数
- 平均/最小/最大执行时间

## 🔧 配置

测试使用本地 Azurite 存储模拟器：
```csharp
var storageAccountAccess = new StorageAccountAccess("UseDevelopmentStorage=true;");
```

如需使用实际的 Azure Storage：
```csharp
var storageAccountAccess = new StorageAccountAccess("YOUR_AZURE_STORAGE_CONNECTION_STRING");
```

## 📝 添加新测试

1. 在相应的测试类中添加新的测试方法
2. 使用 `[Fact]` 属性标记测试方法
3. 遵循 AAA 模式（Arrange-Act-Assert）
4. 使用 FluentAssertions 进行断言
5. 确保清理测试资源（使用 try-finally 或 IAsyncLifetime）

示例：
```csharp
[Fact]
public async Task MyNewTest_ShouldWork()
{
    // Arrange
    var lockName = TestHelper.GenerateUniqueName("my-test");

    try
    {
        // Act
        var result = await _lockManager.AcquireLockAsync(lockName);

        // Assert
        result.Should().BeTrue("锁应该被成功获取");
    }
    finally
    {
        // Cleanup
        await _lockManager.ReleaseLockAsync(lockName);
    }
}
```

## 🐛 调试测试

### VS Code
1. 在测试方法上设置断点
2. 右键点击测试方法
3. 选择 "Debug Test"

### 命令行
```bash
# 使用 --logger 参数获取更详细的输出
dotnet test --logger "console;verbosity=detailed"
```

## 📈 持续集成

测试可以集成到 CI/CD 流程中：

```yaml
# .github/workflows/test.yml 示例
- name: Run tests
  run: dotnet test --no-build --verbosity normal --logger "trx;LogFileName=test-results.trx"

- name: Publish test results
  uses: actions/upload-artifact@v3
  with:
    name: test-results
    path: '**/test-results.trx'
```

## 🎯 测试最佳实践

1. **独立性**: 每个测试应该独立运行，不依赖其他测试
2. **可重复性**: 测试结果应该稳定可重复
3. **清晰性**: 测试名称应该清楚描述测试内容
4. **快速性**: 单元测试应该快速执行
5. **清理**: 始终清理测试创建的资源

## 📚 相关文档

- [xUnit 文档](https://xunit.net/)
- [FluentAssertions 文档](https://fluentassertions.com/)
- [Azure Storage Emulator (Azurite)](https://learn.microsoft.com/en-us/azure/storage/common/storage-use-azurite)

## 🤝 贡献

添加新测试时，请确保：
- 测试覆盖新功能
- 测试遵循现有的命名和结构约定
- 添加适当的注释说明测试目的
- 更新此 README 文档
