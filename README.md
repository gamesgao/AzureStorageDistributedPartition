# DistributedLock - .NET 8

使用 Azure Storage 实现的分布式锁和任务调度器。

## 升级说明

此项目已从 .NET Framework 4.7.2 升级到 .NET 8，现在支持跨平台开发。

### 主要变更
- ✅ 升级到 .NET 8（LTS）
- ✅ 更新所有 Azure SDK 包到最新版本
- ✅ 转换为 SDK 风格的项目格式
- ✅ 添加 DevContainer 支持，可在 Linux 容器中开发
- ✅ 集成 Azurite 本地存储模拟器

## 使用 DevContainer 开发

### 前置要求
- Visual Studio Code
- Docker Desktop
- Dev Containers 扩展

### 启动步骤
1. 在 VS Code 中打开项目文件夹
2. 按 `F1` 并选择 `Dev Containers: Reopen in Container`
3. 等待容器构建完成
4. Azurite 存储模拟器会自动启动

### Azurite 连接字符串
```
DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;BlobEndpoint=http://127.0.0.1:10000/devstoreaccount1;QueueEndpoint=http://127.0.0.1:10001/devstoreaccount1;TableEndpoint=http://127.0.0.1:10002/devstoreaccount1;
```

或简化版本（仅限 DevContainer 内）：
```
UseDevelopmentStorage=true;
```

## 本地开发（不使用 DevContainer）

### 前置要求
- .NET 8 SDK
- Azurite 或 Azure Storage Account

### 构建
```bash
dotnet restore
dotnet build
```

### 运行
```bash
dotnet run
```

## 功能特性

- 分布式锁管理（基于 Azure Blob Storage）
- 分布式任务调度
- 一致性哈希算法
- Owner 管理机制

## Azure SDK 包

- Azure.Data.Tables 12.9.1
- Azure.Storage.Blobs 12.23.0
- Newtonsoft.Json 13.0.3

## 测试

本项目包含完整的测试套件，覆盖所有核心功能。

### 测试类型

- **单元测试**: 测试各个组件的独立功能
- **集成测试**: 测试组件之间的协同工作
- **并发测试**: 测试多线程环境下的正确性
- **性能测试**: 测试系统性能和吞吐量

### 运行测试

```bash
# 运行所有测试
./run-tests.sh

# 运行特定类型的测试
./run-tests.sh unit         # 单元测试
./run-tests.sh integration  # 集成测试
./run-tests.sh concurrency  # 并发测试
./run-tests.sh performance  # 性能测试

# 详细输出
./run-tests.sh verbose

# 生成代码覆盖率
./run-tests.sh coverage

# 监视模式（文件更改时自动运行）
./run-tests.sh watch
```

或直接使用 dotnet CLI：

```bash
cd DistributedLock.Tests
dotnet test
```

详细的测试文档请参阅 [DistributedLock.Tests/README.md](DistributedLock.Tests/README.md)

## 注意事项

- 确保 Azurite 正在运行（DevContainer 中自动启动）
- 默认连接字符串指向本地开发存储
- 生产环境需要更新连接字符串
- 运行测试前确保 Azurite 存储模拟器可用
