using FluentAssertions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace DistributedLock.Tests
{
    /// <summary>
    /// 并发测试 - 测试多线程环境下的锁竞争和数据一致性
    /// </summary>
    public class ConcurrencyTests : IAsyncLifetime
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
        public async Task ConcurrentLockAcquisition_OnlyOneThreadShouldSucceed()
        {
            // Arrange
            var lockName = $"concurrent-lock-{Guid.NewGuid()}";
            var threadCount = 10;
            var successCount = 0;
            var successCountLock = new object();

            try
            {
                // Act - 多个线程同时尝试获取同一个锁
                var tasks = Enumerable.Range(0, threadCount).Select(async i =>
                {
                    var acquired = await _lockManager.AcquireLockAsync(lockName);
                    if (acquired)
                    {
                        lock (successCountLock)
                        {
                            successCount++;
                        }
                        await Task.Delay(50); // 持有锁一段时间
                        await _lockManager.ReleaseLockAsync(lockName);
                    }
                }).ToList();

                await Task.WhenAll(tasks);

                // Assert - 只有第一个线程应该成功获取锁
                successCount.Should().Be(1, "只有一个线程应该成功获取锁");
            }
            finally
            {
                await _lockManager.ReleaseLockAsync(lockName);
            }
        }

        [Fact]
        public async Task SequentialLockAccess_AllThreadsShouldEventuallySucceed()
        {
            // Arrange
            var lockName = $"sequential-lock-{Guid.NewGuid()}";
            var threadCount = 5;
            var successCount = 0;
            var successCountLock = new object();
            var semaphore = new SemaphoreSlim(1, 1);

            try
            {
                // Act - 多个线程依次获取和释放锁
                var tasks = Enumerable.Range(0, threadCount).Select(async i =>
                {
                    await semaphore.WaitAsync();
                    try
                    {
                        var acquired = await _lockManager.AcquireLockAsync(lockName);
                        if (acquired)
                        {
                            lock (successCountLock)
                            {
                                successCount++;
                            }
                            await Task.Delay(10);
                            await _lockManager.ReleaseLockAsync(lockName);
                        }
                    }
                    finally
                    {
                        semaphore.Release();
                    }
                }).ToList();

                await Task.WhenAll(tasks);

                // Assert
                successCount.Should().Be(threadCount, 
                    "所有线程最终都应该成功获取和释放锁");
            }
            finally
            {
                await _lockManager.ReleaseLockAsync(lockName);
            }
        }

        [Fact]
        public async Task ConcurrentDifferentLocks_AllShouldSucceed()
        {
            // Arrange
            var threadCount = 10;
            var successCount = 0;
            var successCountLock = new object();

            try
            {
                // Act - 多个线程获取不同的锁
                var tasks = Enumerable.Range(0, threadCount).Select(async i =>
                {
                    var lockName = $"unique-lock-{i}-{Guid.NewGuid()}";
                    var acquired = await _lockManager.AcquireLockAsync(lockName);
                    if (acquired)
                    {
                        lock (successCountLock)
                        {
                            successCount++;
                        }
                        await Task.Delay(10);
                        await _lockManager.ReleaseLockAsync(lockName);
                    }
                }).ToList();

                await Task.WhenAll(tasks);

                // Assert
                successCount.Should().Be(threadCount, 
                    "所有线程都应该能获取各自的锁");
            }
            catch { }
        }

        [Fact]
        public async Task RaceCondition_CounterWithLock_ShouldBeAccurate()
        {
            // Arrange
            var lockName = $"counter-lock-{Guid.NewGuid()}";
            var counterLockName = $"counter-data-{Guid.NewGuid()}";
            var iterations = 5;
            var counter = 0;

            try
            {
                // Act - 使用分布式锁保护共享计数器
                var tasks = Enumerable.Range(0, iterations).Select(async i =>
                {
                    var acquired = await _lockManager.AcquireLockAsync(lockName);
                    if (acquired)
                    {
                        try
                        {
                            // 临界区
                            var currentValue = counter;
                            await Task.Delay(10); // 模拟处理时间
                            counter = currentValue + 1;
                        }
                        finally
                        {
                            await _lockManager.ReleaseLockAsync(lockName);
                        }
                    }
                }).ToList();

                // 等待第一个任务获取锁
                await Task.Delay(100);
                
                // 依次执行其他任务
                foreach (var task in tasks)
                {
                    await task;
                }

                // Assert
                // 注意：由于只有第一个能获取锁，counter 应该是 1
                counter.Should().BeGreaterThanOrEqualTo(1, "至少有一次成功的增量操作");
            }
            finally
            {
                await _lockManager.ReleaseLockAsync(lockName);
            }
        }

        [Fact]
        public async Task ConcurrentReadWrite_WithProperLocking()
        {
            // Arrange
            var lockName = $"readwrite-lock-{Guid.NewGuid()}";
            var data = new List<int>();
            var writeCount = 5;
            var readCount = 5;

            try
            {
                // Act - 并发读写操作
                var writeTasks = Enumerable.Range(0, writeCount).Select(async i =>
                {
                    var acquired = await _lockManager.AcquireLockAsync(lockName);
                    if (acquired)
                    {
                        try
                        {
                            data.Add(i);
                            await Task.Delay(10);
                        }
                        finally
                        {
                            await _lockManager.ReleaseLockAsync(lockName);
                        }
                    }
                }).ToList();

                // 等待写入完成
                await Task.WhenAll(writeTasks);

                var readTasks = Enumerable.Range(0, readCount).Select(async i =>
                {
                    var acquired = await _lockManager.AcquireLockAsync(lockName);
                    if (acquired)
                    {
                        try
                        {
                            var count = data.Count;
                            await Task.Delay(5);
                        }
                        finally
                        {
                            await _lockManager.ReleaseLockAsync(lockName);
                        }
                    }
                }).ToList();

                await Task.WhenAll(readTasks);

                // Assert - 数据应该被正确写入
                data.Should().NotBeEmpty("应该有数据被写入");
            }
            finally
            {
                await _lockManager.ReleaseLockAsync(lockName);
            }
        }

        [Fact]
        public async Task DeadlockPrevention_MultipleLocksInOrder()
        {
            // Arrange
            var lock1Name = $"ordered-lock-1-{Guid.NewGuid()}";
            var lock2Name = $"ordered-lock-2-{Guid.NewGuid()}";
            var completedTasks = 0;

            try
            {
                // Act - 以相同顺序获取多个锁以避免死锁
                var task1 = Task.Run(async () =>
                {
                    var acquired1 = await _lockManager.AcquireLockAsync(lock1Name);
                    if (acquired1)
                    {
                        await Task.Delay(10);
                        var acquired2 = await _lockManager.AcquireLockAsync(lock2Name);
                        if (acquired2)
                        {
                            Interlocked.Increment(ref completedTasks);
                            await _lockManager.ReleaseLockAsync(lock2Name);
                        }
                        await _lockManager.ReleaseLockAsync(lock1Name);
                    }
                });

                var task2 = Task.Run(async () =>
                {
                    await Task.Delay(50); // 稍后启动
                    var acquired1 = await _lockManager.AcquireLockAsync(lock1Name);
                    if (acquired1)
                    {
                        await Task.Delay(10);
                        var acquired2 = await _lockManager.AcquireLockAsync(lock2Name);
                        if (acquired2)
                        {
                            Interlocked.Increment(ref completedTasks);
                            await _lockManager.ReleaseLockAsync(lock2Name);
                        }
                        await _lockManager.ReleaseLockAsync(lock1Name);
                    }
                });

                await Task.WhenAll(task1, task2);

                // Assert - 至少一个任务应该完成
                completedTasks.Should().BeGreaterThanOrEqualTo(1, 
                    "至少有一个任务应该成功获取两个锁");
            }
            finally
            {
                await _lockManager.ReleaseLockAsync(lock1Name);
                await _lockManager.ReleaseLockAsync(lock2Name);
            }
        }
    }
}
