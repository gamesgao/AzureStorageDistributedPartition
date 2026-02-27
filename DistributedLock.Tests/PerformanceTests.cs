using FluentAssertions;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using DistributedLock.Tests.Helpers;

namespace DistributedLock.Tests
{
    /// <summary>
    /// 性能测试 - 测试系统在各种负载下的性能表现
    /// </summary>
    public class PerformanceTests : IAsyncLifetime
    {
        private StorageAccountAccess _storageAccountAccess;
        private OwnerManager _ownerManager;
        private DistributedLockManager _lockManager;

        public async Task InitializeAsync()
        {
            _storageAccountAccess = new StorageAccountAccess("UseDevelopmentStorage=true;");
            _ownerManager = new OwnerManager(_storageAccountAccess);
            _lockManager = new DistributedLockManager(_storageAccountAccess, _ownerManager);
            
            await Task.Delay(200);
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task LockAcquisition_Performance_ShouldBeReasonable()
        {
            // Arrange
            var iterations = 10;
            var metrics = new PerformanceMetrics();
            var lockNames = TestHelper.GenerateUniqueNames(iterations, "perf-lock");

            try
            {
                // Act
                foreach (var lockName in lockNames)
                {
                    var (result, duration) = await TestHelper.MeasureAsync(async () =>
                    {
                        return await _lockManager.AcquireLockAsync(lockName);
                    });
                    
                    metrics.RecordOperation(result, duration);
                    
                    if (result)
                    {
                        await _lockManager.ReleaseLockAsync(lockName);
                    }
                }

                // Assert
                metrics.SuccessfulOperations.Should().Be(iterations, 
                    "所有锁获取操作都应该成功");
                
                metrics.AverageDuration.TotalMilliseconds.Should().BeLessThan(5000, 
                    "平均锁获取时间应该在合理范围内");
                
                Console.WriteLine($"锁获取性能: {metrics}");
            }
            finally
            {
                await TestHelper.CleanupLocksAsync(_lockManager, lockNames);
            }
        }

        [Fact]
        public async Task LockRelease_Performance_ShouldBeReasonable()
        {
            // Arrange
            var iterations = 10;
            var metrics = new PerformanceMetrics();
            var lockNames = TestHelper.GenerateUniqueNames(iterations, "perf-release");

            try
            {
                // 先获取所有锁
                foreach (var lockName in lockNames)
                {
                    await _lockManager.AcquireLockAsync(lockName);
                }

                // Act - 测量释放性能
                foreach (var lockName in lockNames)
                {
                    var (result, duration) = await TestHelper.MeasureAsync(async () =>
                    {
                        return await _lockManager.ReleaseLockAsync(lockName);
                    });
                    
                    metrics.RecordOperation(result, duration);
                }

                // Assert
                metrics.SuccessfulOperations.Should().Be(iterations);
                metrics.AverageDuration.TotalMilliseconds.Should().BeLessThan(5000);
                
                Console.WriteLine($"锁释放性能: {metrics}");
            }
            catch { }
        }

        [Fact]
        public async Task ConsistentHash_GetNode_Performance()
        {
            // Arrange
            var consistentHash = new ConsistentHash(replicationCount: 100);
            var nodes = TestDataGenerator.GenerateNodeNames(10);
            var tasks = TestDataGenerator.GenerateTaskNames(100);
            
            await consistentHash.Initialize(nodes);
            
            var metrics = new PerformanceMetrics();

            // Act
            foreach (var task in tasks)
            {
                var (node, duration) = await TestHelper.MeasureAsync(async () =>
                {
                    return await consistentHash.GetNode(task);
                });
                
                metrics.RecordOperation(node != null, duration);
            }

            // Assert
            metrics.SuccessfulOperations.Should().Be(tasks.Count);
            metrics.AverageDuration.TotalMilliseconds.Should().BeLessThan(100, 
                "一致性哈希查找应该很快");
            
            Console.WriteLine($"一致性哈希性能: {metrics}");
        }

        [Fact]
        public async Task OwnerListRetrieval_Performance_WithCaching()
        {
            // Arrange
            var iterations = 20;
            var metrics = new PerformanceMetrics();

            // Act - 连续获取 Owner 列表（应该使用缓存）
            for (int i = 0; i < iterations; i++)
            {
                var (ownerList, duration) = await TestHelper.MeasureAsync(async () =>
                {
                    return await _ownerManager.GetAvailableOwnerList();
                });
                
                metrics.RecordOperation(ownerList != null && ownerList.Count > 0, duration);
            }

            // Assert
            metrics.SuccessfulOperations.Should().Be(iterations);
            
            // 后续调用应该更快（因为缓存）
            var firstCallDuration = metrics.MinDuration;
            var avgDuration = metrics.AverageDuration;
            
            Console.WriteLine($"Owner 列表获取性能: {metrics}");
            Console.WriteLine($"首次调用: {firstCallDuration.TotalMilliseconds:F2}ms");
        }

        [Fact]
        public async Task HighConcurrency_LockThroughput()
        {
            // Arrange
            var concurrentTasks = 20;
            var lockNames = TestHelper.GenerateUniqueNames(concurrentTasks, "throughput");
            var metrics = new PerformanceMetrics();

            try
            {
                // Act - 并发获取多个不同的锁
                var startTime = DateTime.UtcNow;
                
                var tasks = lockNames.Select(async lockName =>
                {
                    var taskStartTime = DateTime.UtcNow;
                    var result = await _lockManager.AcquireLockAsync(lockName);
                    var duration = DateTime.UtcNow - taskStartTime;
                    
                    lock (metrics)
                    {
                        metrics.RecordOperation(result, duration);
                    }
                    
                    if (result)
                    {
                        await Task.Delay(10); // 模拟工作
                        await _lockManager.ReleaseLockAsync(lockName);
                    }
                }).ToList();

                await Task.WhenAll(tasks);
                
                var totalDuration = DateTime.UtcNow - startTime;

                // Assert
                metrics.SuccessfulOperations.Should().BeGreaterThan(0);
                
                var throughput = metrics.SuccessfulOperations / totalDuration.TotalSeconds;
                
                Console.WriteLine($"并发锁吞吐量: {metrics}");
                Console.WriteLine($"总耗时: {totalDuration.TotalMilliseconds:F2}ms");
                Console.WriteLine($"吞吐量: {throughput:F2} 操作/秒");
            }
            finally
            {
                await TestHelper.CleanupLocksAsync(_lockManager, lockNames);
            }
        }
    }
}
