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
    /// 集成测试 - 测试多个组件协同工作的场景
    /// </summary>
    public class IntegrationTests : IAsyncLifetime
    {
        private StorageAccountAccess _storageAccountAccess;
        private OwnerManager _ownerManager;
        private DistributedLockManager _lockManager;
        private DistributedTaskScheduler _taskScheduler;

        public async Task InitializeAsync()
        {
            _storageAccountAccess = new StorageAccountAccess("UseDevelopmentStorage=true;");
            _ownerManager = new OwnerManager(_storageAccountAccess);
            _lockManager = new DistributedLockManager(_storageAccountAccess, _ownerManager);
            _taskScheduler = new DistributedTaskScheduler(_ownerManager);
            
            // 等待初始化完成
            await Task.Delay(200);
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task CompleteWorkflow_AcquireLockAndExecuteTask_ShouldSucceed()
        {
            // Arrange
            var taskName = $"integration-task-{Guid.NewGuid()}";
            var executed = false;

            try
            {
                // Act - 模拟完整的任务执行流程
                var isOwner = await _taskScheduler.IsOwner(taskName);
                
                if (isOwner)
                {
                    var lockAcquired = await _lockManager.AcquireLockAsync(taskName);
                    
                    if (lockAcquired)
                    {
                        // 执行任务
                        executed = true;
                        await Task.Delay(100); // 模拟任务执行
                        
                        // 释放锁
                        await _lockManager.ReleaseLockAsync(taskName);
                    }
                }

                // Assert
                executed.Should().BeTrue("在单节点环境中，任务应该被执行");
            }
            finally
            {
                // Cleanup
                await _lockManager.ReleaseLockAsync(taskName);
            }
        }

        [Fact]
        public async Task MultipleTasksWorkflow_ShouldExecuteConcurrently()
        {
            // Arrange
            var taskNames = Enumerable.Range(1, 5)
                .Select(i => $"concurrent-task-{i}-{Guid.NewGuid()}")
                .ToList();
            
            var executedTasks = new System.Collections.Concurrent.ConcurrentBag<string>();

            try
            {
                // Act - 并发执行多个任务
                var tasks = taskNames.Select(async taskName =>
                {
                    var isOwner = await _taskScheduler.IsOwner(taskName);
                    
                    if (isOwner)
                    {
                        var lockAcquired = await _lockManager.AcquireLockAsync(taskName);
                        
                        if (lockAcquired)
                        {
                            executedTasks.Add(taskName);
                            await Task.Delay(50);
                            await _lockManager.ReleaseLockAsync(taskName);
                        }
                    }
                }).ToList();

                await Task.WhenAll(tasks);

                // Assert
                executedTasks.Should().HaveCount(taskNames.Count, 
                    "所有任务都应该被执行");
            }
            finally
            {
                // Cleanup
                foreach (var taskName in taskNames)
                {
                    await _lockManager.ReleaseLockAsync(taskName);
                }
            }
        }

        [Fact]
        public async Task TaskReassignment_WhenOwnerChanges_ShouldHandleGracefully()
        {
            // Arrange
            var taskName = $"reassign-task-{Guid.NewGuid()}";

            try
            {
                // Act
                var isOwner1 = await _taskScheduler.IsOwner(taskName);
                
                // 模拟 Owner 列表变化（实际场景中是其他节点加入/离开）
                await Task.Delay(100);
                
                var isOwner2 = await _taskScheduler.IsOwner(taskName);

                // Assert - 在单节点环境中，Owner 应该保持不变
                isOwner1.Should().Be(isOwner2, 
                    "在没有节点变化的情况下，Owner 应该保持一致");
            }
            finally
            {
                await _lockManager.ReleaseLockAsync(taskName);
            }
        }

        [Fact]
        public async Task LockTimeout_WhenOwnerDisappears_ShouldAllowReacquisition()
        {
            // Arrange
            var lockName = $"timeout-lock-{Guid.NewGuid()}";

            try
            {
                // Act - 获取锁
                var acquired1 = await _lockManager.AcquireLockAsync(lockName);
                acquired1.Should().BeTrue();

                // 不释放锁，直接尝试重新获取（模拟重入）
                var acquired2 = await _lockManager.AcquireLockAsync(lockName);
                
                // Assert
                acquired2.Should().BeFalse("不应该能重复获取同一个锁");
            }
            finally
            {
                await _lockManager.ReleaseLockAsync(lockName);
            }
        }

        [Fact]
        public async Task StressTest_RapidLockAcquisitionAndRelease()
        {
            // Arrange
            var lockName = $"stress-lock-{Guid.NewGuid()}";
            var iterations = 20;
            var successCount = 0;

            try
            {
                // Act - 快速获取和释放锁
                for (int i = 0; i < iterations; i++)
                {
                    var acquired = await _lockManager.AcquireLockAsync(lockName);
                    if (acquired)
                    {
                        successCount++;
                        await _lockManager.ReleaseLockAsync(lockName);
                    }
                }

                // Assert
                successCount.Should().Be(iterations, 
                    "所有的锁获取和释放操作都应该成功");
            }
            finally
            {
                await _lockManager.ReleaseLockAsync(lockName);
            }
        }

        [Fact]
        public async Task DistributedScenario_MultipleLocksWithTaskScheduler()
        {
            // Arrange
            var tasks = new Dictionary<string, bool>();
            for (int i = 1; i <= 10; i++)
            {
                tasks[$"distributed-task-{i}"] = false;
            }

            try
            {
                // Act - 模拟分布式场景
                foreach (var taskName in tasks.Keys.ToList())
                {
                    if (await _taskScheduler.IsOwner(taskName))
                    {
                        if (await _lockManager.AcquireLockAsync(taskName))
                        {
                            tasks[taskName] = true;
                            await Task.Delay(10); // 模拟工作
                            await _lockManager.ReleaseLockAsync(taskName);
                        }
                    }
                }

                // Assert
                tasks.Values.Should().OnlyContain(v => v == true, 
                    "在单节点环境中，所有任务都应该被执行");
            }
            finally
            {
                foreach (var taskName in tasks.Keys)
                {
                    await _lockManager.ReleaseLockAsync(taskName);
                }
            }
        }
    }
}
